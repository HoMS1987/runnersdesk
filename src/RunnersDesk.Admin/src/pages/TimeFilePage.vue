<script setup lang="ts">
/**
 * Takes over times from a file (A-54). Somebody has to say whether they are running times or times of day, because the file does not. The fastest and
 * the slowest time of each race then show whether that can be right. Nothing is stored before the last button.
 */
import { computed, nextTick, ref, shallowRef, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import DataTable from '../DataTable.vue'
import { useEditable, useEvent } from '../events'
import FileButton from '../FileButton.vue'
import FileOptions from '../FileOptions.vue'
import { useFileRequest } from '../fileRequest'
import { readFile } from '../registrationFile'
import { useSession } from '../session'
import TimeProblems from '../TimeProblems.vue'
import {
  keepLeftOutTimes,
  keepTimeFile,
  keptTimeFile,
  nameOfRunner,
  oddTimes,
  timeText,
  type SeveralTimes,
  type TimeCheck,
  type TimeChoices,
  type TimeField,
  type TimeFileView,
  type TimeKind,
  type TimeOfRunner,
} from '../timeFile'

/** So many numbers with several times mean laps or a wrong column. Then nobody wants to go through them one by one. */
const mostSeveral = 20
/** More than a day between two clocks is a typing mistake; the server refuses it. */
const mostSecondsAhead = 86_400

const { t, n, locale } = useI18n()
const router = useRouter()
const { can, notice, session } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const editable = useEditable(event, () => can('ManageTimes'))
const user = computed(() => session.value?.user ?? null)
const races = computed(() => event.value?.races ?? [])
const overview = computed(() => `/events/${event.value?.id}`)
const { busy, problem, problemFile, ask } = useFileRequest(
  () => `/api/events/${event.value?.id}/times`,
  () => void reloadEvent(),
)

/** The file in memory; not deep, because the browser refuses to read a file through a proxy. */
const file = shallowRef<File | null>(null)
const nothingChosen: TimeChoices = {
  letters: 'Western',
  sheet: 0,
  firstRow: 0,
  columns: null,
  kind: null,
  starts: [],
  clockAheadSeconds: 0,
  picks: [],
  replace: false,
}
/** Always replaced as a whole, so that {@link checkedFor} can tell whether something has changed. */
const choices = shallowRef<TimeChoices>({ ...nothingChosen })
/** What the server says about the columns; null before a file is chosen. */
const view = ref<TimeFileView | null>(null)
/** What the server says about the times; null as long as something is missing for that. */
const check = shallowRef<TimeCheck | null>(null)
/** The choices {@link check} belongs to. */
const checkedFor = shallowRef<TimeChoices | null>(null)
/** The field for the seconds as somebody types it. */
const ahead = ref('0')

const heading = useTemplateRef('heading')

/** Remembers the state for the case that the computer is locked. */
function keep(): void {
  if (!file.value || !event.value) return
  keepTimeFile({ eventId: event.value.id, user: user.value, file: file.value, choices: choices.value })
}

/**
 * Shows how the server reads the columns, with a suggestion if nothing is chosen yet.
 * @returns Whether it worked.
 */
async function look(sent: File, chosen: TimeChoices): Promise<boolean> {
  const answer = await ask<TimeFileView>('/columns', sent, chosen)
  if (!answer) return false
  // The answer leaves out empty columns, but the server wants one meaning for each column from the left.
  const width = Math.max(0, ...answer.columns.map((column) => column.index + 1))
  const columns: (TimeField | null)[] = Array.from({ length: width }, () => null)
  for (const column of answer.columns) columns[column.index] = column.field
  file.value = sent
  view.value = answer
  choices.value = { ...chosen, firstRow: answer.firstRow, columns }
  await recheck()
  return true
}

/** Opens the file somebody has chosen. */
async function choose(changed: Event): Promise<void> {
  const input = changed.target as HTMLInputElement
  const chosen = input.files?.[0]
  // So that the same file can be chosen again after somebody has changed it.
  input.value = ''
  if (!chosen) return
  const read = await readFile(chosen)
  if (typeof read === 'string') {
    problem.value = read
    problemFile.value = chosen.name
    return
  }
  // The starts belong to the races and not to the file. What the times mean has to be said again.
  const { starts, clockAheadSeconds } = choices.value
  if (!(await look(read, { ...nothingChosen, starts, clockAheadSeconds }))) return
  await nextTick()
  heading.value?.focus()
}
/** Another sheet or other letters: everything about the columns is new. The lines of picked times are other ones then. */
const reread = (change: Partial<TimeChoices>) => look(file.value!, { ...choices.value, columns: null, firstRow: 0, picks: [], ...change })
/** Whether the first row has headings; the data then begin in the second one. */
const setHeadings = (first: boolean) => look(file.value!, { ...choices.value, firstRow: first ? 1 : 0 })

/** Index of the column with a meaning; empty if none has it. */
function columnOf(field: TimeField): number | '' {
  const index = choices.value.columns?.indexOf(field) ?? -1
  return index < 0 ? '' : index
}
/** Gives a column a meaning. The column that had it before loses it, and so does the chosen one with its former meaning. */
function setColumn(field: TimeField, index: string): Promise<void> {
  const columns = choices.value.columns!.map((known) => (known === field ? null : known))
  if (index !== '') columns[Number(index)] = field
  return change({ columns, picks: [] })
}
/** A column as the choice shows it: its heading, or its number with an example. */
function titleOf(column: TimeFileView['columns'][number]): string {
  if (column.heading) return column.heading
  const number = t('import.columnNumber', { number: column.index + 1 })
  return column.samples[0] ? t('times.columnSample', { column: number, sample: column.samples[0] }) : number
}

/** When a race started, as `10:00:00`; empty if nobody has said it. */
const startOf = (raceId: string) => choices.value.starts.find((start) => start.raceId === raceId)?.time ?? ''
/** Sets the start of a race. A field of the browser leaves the seconds out if they are 0, and is empty while the time is not complete. */
function setStart(raceId: string, time: string): Promise<void> {
  const others = choices.value.starts.filter((start) => start.raceId !== raceId)
  const complete = time.length === 5 ? `${time}:00` : time
  return change({ starts: time ? [...others, { raceId, time: complete }] : others })
}
const aheadValid = computed(() => /^-?\d{1,5}$/.test(ahead.value.trim()) && Math.abs(Number(ahead.value)) <= mostSecondsAhead)
/** Takes over what is typed for the clock, unless it makes no sense. */
async function setAhead(): Promise<void> {
  if (aheadValid.value) await change({ clockAheadSeconds: Number(ahead.value) })
  else {
    check.value = null
    checkedFor.value = null
  }
}
/** Picks a line for a start number with several times, or none. */
function pick(number: number, line: string): Promise<void> {
  const others = choices.value.picks.filter((known) => known.number !== number)
  return change({ picks: line ? [...others, { number, line: Number(line) }] : others })
}

/** What is still missing before the times can be shown, as the key of its text; empty if nothing is. */
const needed = computed(() => {
  if (columnOf('Number') === '' || columnOf('Time') === '') return 'columns'
  if (!choices.value.kind) return 'kind'
  if (choices.value.kind === 'RaceTime') return ''
  if (!aheadValid.value) return 'ahead'
  return choices.value.starts.length > 0 ? '' : 'starts'
})
/** Takes over a choice and shows what it leads to. */
async function change(changed: Partial<TimeChoices>): Promise<void> {
  choices.value = { ...choices.value, ...changed }
  await recheck()
}
/** Says what the times mean. For times of day each race has a field, so races somebody has added elsewhere meanwhile have to be known. */
async function setKind(kind: TimeKind): Promise<void> {
  if (kind === 'TimeOfDay') void reloadEvent()
  await change({ kind })
}
/** Asks the server what taking over the file would do now. */
async function recheck(): Promise<void> {
  keep()
  const asked = choices.value
  const answer = needed.value ? null : await ask<TimeCheck>('/check', file.value!, asked)
  // Somebody has gone on choosing, and the answer to that is on its way or here already.
  if (asked !== choices.value) return
  check.value = answer
  checkedFor.value = asked
}
/** Asks once more after the answer got lost. The button goes with the click, so the focus needs another place. */
async function checkAgain(): Promise<void> {
  await recheck()
  heading.value?.focus()
}
/** What is shown belongs to what is chosen now. Only then may it be stored. */
const isCurrent = computed(() => !busy.value && checkedFor.value === choices.value)

/** How many times the button would store. */
const count = computed(() => (check.value ? check.value.added + check.value.replaced : 0))
/** Stores the times and shows where the event stands then, with what was not taken over. */
async function takeOver(): Promise<void> {
  if (!isCurrent.value) return
  const done = await ask<TimeCheck>('', file.value!, choices.value)
  if (!done) return
  keepTimeFile(null)
  const { rows, moreRows, fileId } = done
  const several = done.several.filter((one) => one.picked === null)
  const isLeft = rows.length > 0 || several.length > 0
  keepLeftOutTimes(
    isLeft
      ? {
          eventId: event.value!.id,
          user: user.value,
          fileName: file.value!.name,
          fileId,
          kind: choices.value.kind,
          rows,
          moreRows,
          several,
        }
      : null,
  )
  const stored = done.added + done.replaced
  await router.push(overview.value)
  notice.value = t('times.done', { count: n(stored) }, stored)
}
/** Forgets the file when somebody cancels. */
function giveUp(): void {
  keepTimeFile(null)
}

const time = (ms: number) => timeText(ms, locale.value)
/** The name of somebody; for a deleted person a text that says so. */
const nameOf = (runner: Parameters<typeof nameOfRunner>[0]) => nameOfRunner(runner) || t('registrations.deletedPerson')
/** Somebody's time with number and name, for example "34:12 (Nr. 5, Jonas Beispiel)". */
const timeOf = (runner: TimeOfRunner) =>
  t('times.timeOf', { time: time(runner.timeMs), number: runner.number, name: nameOf(runner) })
/** The races with a time from the file, in the order of the event. */
const raceRows = computed(() =>
  races.value.flatMap((race) => {
    const found = check.value?.races.find((one) => one.raceId === race.id)
    return found ? [{ ...found, id: race.id, name: race.name }] : []
  }),
)
/** What cannot be right, in one sentence for each race. A wrong answer above is the usual reason, so it says which one to look at. */
const doubts = computed(() =>
  raceRows.value.flatMap((row) => {
    const odd = oddTimes(races.value.find((race) => race.id === row.id)!, row.fastest.timeMs)
    return odd ? [t(`times.odd.${choices.value.kind}.${odd}`, { race: row.name, time: time(row.fastest.timeMs) })] : []
  }),
)
/** Start numbers that would stay without a time, because nobody has picked one of several. */
const undecided = computed(() => check.value?.several.filter((one) => one.picked === null && one.storedMs === null).length ?? 0)
const severalLabel = (one: SeveralTimes) => t('times.severalOf', { name: nameOf(one), number: one.number })

// Back after the computer was locked, or from another page: go on where it was.
watch(
  () => (editable.value ? event.value?.id : undefined),
  async (id) => {
    if (!id || file.value) return
    const kept = keptTimeFile(id, user.value)
    if (!kept) return
    ahead.value = String(kept.choices.clockAheadSeconds)
    await look(kept.file, kept.choices)
  },
  { immediate: true },
)
</script>

<template>
  <div class="heading">
    <div>
      <h1 ref="heading" tabindex="-1">{{ t('pages.timeFile.title') }}</h1>
      <p v-if="view && editable" class="muted lead">{{ t('times.nothingStored') }}</p>
      <!-- Beside the button, because the question itself is far below. -->
      <p v-if="undecided && editable" class="lead">{{ t('times.undecided', { count: n(undecided) }, undecided) }}</p>
    </div>
    <div v-if="event" class="buttons">
      <RouterLink :to="overview" class="button" @click="giveUp">{{ t(editable ? 'frame.cancel' : 'times.toOverview') }}</RouterLink>
      <button v-if="editable && count" type="button" class="primary" :disabled="!isCurrent" @click="takeOver">
        {{ t('times.takeOver', { count: n(count) }, count) }}
      </button>
    </div>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <p v-if="event?.state === 'Closed'" class="note">{{ t('prepare.closed') }}</p>
  <template v-else-if="editable">
    <p v-if="problem" role="alert">{{ t(`import.refused.${problem}`, { file: problemFile }) }}</p>

    <div v-if="!view" class="choose">
      <h2>{{ t('times.fileTitle') }}</h2>
      <p>{{ t('times.fileHint') }}</p>
      <FileButton class="primary" :disabled="busy" @change="choose">{{ t('import.choose') }}</FileButton>
    </div>

    <template v-else>
      <FileOptions
        :name="file?.name ?? ''"
        :view="view"
        :letters="choices.letters"
        :busy="busy"
        @choose="choose"
        @reread="reread"
        @headings="setHeadings"
      />
      <div class="fields">
        <div v-for="field in ['Number', 'Time'] as const" :key="field">
          <label :for="`column-${field}`">{{ t(`times.columns.${field}`) }}</label>
          <select
            :id="`column-${field}`"
            :value="columnOf(field)"
            @change="setColumn(field, ($event.target as HTMLSelectElement).value)"
          >
            <option value="">{{ t('times.chooseColumn') }}</option>
            <option v-for="column in view.columns" :key="column.index" :value="column.index">{{ titleOf(column) }}</option>
          </select>
        </div>
      </div>
      <fieldset>
        <legend>{{ t('times.question') }}</legend>
        <label v-for="kind in ['RaceTime', 'TimeOfDay'] as const" :key="kind">
          <input type="radio" name="kind" :value="kind" :checked="choices.kind === kind" @change="setKind(kind)" />
          {{ t(`times.kinds.${kind}`) }}
        </label>
      </fieldset>
      <div v-if="choices.kind === 'TimeOfDay'" class="starts">
        <p>{{ t('times.startsHint') }}</p>
        <div class="fields">
          <div v-for="race in races" :key="race.id">
            <label :for="`start-${race.id}`">{{ t('times.startOf', { race: race.name }) }}</label>
            <input
              :id="`start-${race.id}`"
              type="time"
              step="1"
              :value="startOf(race.id)"
              @change="setStart(race.id, ($event.target as HTMLInputElement).value)"
            />
          </div>
          <div>
            <label for="ahead">{{ t('times.ahead') }}</label>
            <input
              id="ahead"
              v-model="ahead"
              type="text"
              inputmode="numeric"
              autocomplete="off"
              :aria-invalid="!aheadValid"
              aria-describedby="ahead-hint"
              @change="setAhead"
            />
            <p id="ahead-hint" class="hint">{{ t('times.aheadHint') }}</p>
          </div>
        </div>
      </div>

      <!-- Always there, so that a screen reader reads out what appears in it. -->
      <div role="status">
        <p v-if="needed" class="muted">{{ t(`times.needed.${needed}`) }}</p>
        <p v-for="doubt in doubts" :key="doubt" class="note"><strong>{{ doubt }}</strong></p>
        <ul v-if="!needed && check" class="counts">
          <li><strong>{{ n(count) }}</strong> {{ t('times.counts.taken', count) }}</li>
          <li v-if="check.present"><strong>{{ n(check.present) }}</strong> {{ t('times.counts.present', check.present) }}</li>
          <li v-if="check.skipped"><strong>{{ n(check.skipped) }}</strong> {{ t('times.counts.skipped', check.skipped) }}</li>
          <li><strong>{{ n(check.withoutTime) }}</strong> {{ t('times.counts.withoutTime', check.withoutTime) }}</li>
        </ul>
      </div>
      <button v-if="problem && !needed && !check" type="button" @click="checkAgain">{{ t('import.checkAgain') }}</button>
      <template v-if="check">
        <p v-if="!count">{{ t('times.nothing') }}</p>
        <label v-if="check.different || choices.replace" class="note replace">
          <input
            type="checkbox"
            :checked="choices.replace"
            @change="change({ replace: ($event.target as HTMLInputElement).checked })"
          />
          <span v-if="choices.replace">{{ t('times.replaced', { count: n(check.replaced) }, check.replaced) }}</span>
          <span v-else>{{ t('times.replace', { count: n(check.different) }, check.different) }}</span>
        </label>
        <template v-if="raceRows.length">
          <h2>{{ t('times.plausible') }}</h2>
          <DataTable
            :label="t('times.plausible')"
            :rows="raceRows"
            :columns="[
              { key: 'name', label: t('registrations.race') },
              { key: 'times', label: t('times.times'), right: true },
              { key: 'fastest', label: t('times.fastest') },
              { key: 'slowest', label: t('times.slowest') },
            ]"
          >
            <template #name="{ row }"><strong>{{ row.name }}</strong></template>
            <template #times="{ row }">{{ n(row.times) }}</template>
            <template #fastest="{ row }">{{ timeOf(row.fastest) }}</template>
            <template #slowest="{ row }">{{ timeOf(row.slowest) }}</template>
          </DataTable>
        </template>
        <template v-if="check.several.length">
          <h2>{{ t('times.several') }}</h2>
          <p>{{ t('times.severalHint') }}</p>
          <div class="fields several">
            <div v-for="one in check.several.slice(0, mostSeveral)" :key="one.number">
              <label :for="`several-${one.number}`">{{ severalLabel(one) }}</label>
              <select
                :id="`several-${one.number}`"
                :value="one.picked ?? ''"
                @change="pick(one.number, ($event.target as HTMLSelectElement).value)"
              >
                <option value="">
                  {{ one.storedMs === null ? t('times.takeNone') : t('times.keepStored', { time: time(one.storedMs) }) }}
                </option>
                <option v-for="possible in one.times" :key="possible.line" :value="possible.line">
                  {{ t('times.inLine', { time: time(possible.timeMs), line: possible.line }) }}
                </option>
              </select>
            </div>
          </div>
          <p v-if="check.several.length > mostSeveral" class="note">
            {{ t('times.moreSeveral', { count: n(check.several.length - mostSeveral) }) }}
          </p>
        </template>
        <template v-if="check.rows.length">
          <h2>{{ t('times.left') }}</h2>
          <TimeProblems :rows="check.rows" :more-rows="check.moreRows" :kind="choices.kind" :label="t('times.left')" />
        </template>
      </template>
    </template>
  </template>
</template>

<style scoped>
/* Only the script gives it the focus, after a file was chosen. */
h1:focus {
  outline: none;
}
.buttons,
.fields {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 1rem;
}
.choose {
  padding: 1.5rem;
  border: 2px dashed var(--muted);
  border-radius: 12px;
}
.choose h2 {
  margin-top: 0;
}
.fields {
  gap: 0.75rem 1.5rem;
  margin-top: 0.75rem;
}
.fields > div {
  flex: 0 1 15rem;
}
.fields.several > div {
  flex-basis: 20rem;
}
.fields label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
  overflow-wrap: anywhere;
}
.fields :is(select, input) {
  width: 100%;
}
.starts {
  margin-bottom: 1rem;
  padding: 0.75rem 0.875rem;
  border-radius: 8px;
  background: var(--surface);
}
.starts > p {
  margin-top: 0;
}
.starts .fields {
  margin-bottom: 0;
}
fieldset {
  min-width: 0;
  margin: 0 0 1rem;
  padding: 0;
  border: 0;
}
legend {
  padding: 0;
  font-weight: 650;
}
fieldset label,
.replace {
  display: flex;
  gap: 0.625rem;
  align-items: center;
  min-height: 44px;
}
fieldset input,
.replace input {
  flex: none;
  width: 1.25rem;
  min-height: 1.25rem;
  margin: 0;
}
.counts {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin: 0 0 1rem;
  padding: 0;
  list-style: none;
}
.counts li {
  flex: 1 1 11rem;
  max-width: 18rem;
  padding: 0.75rem 1rem;
  border-radius: 8px;
  background: var(--surface);
}
.counts strong {
  display: block;
  font-size: 1.5rem;
  line-height: 1.2;
}
</style>
