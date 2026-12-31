<script setup lang="ts">
/**
 * Takes over registrations from a file in two steps (A-30): first somebody looks whether the columns were understood, then at the rows with a problem.
 * Nothing is stored before the last button.
 */
import { computed, nextTick, onUnmounted, ref, shallowRef, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import DataTable from '../DataTable.vue'
import { useEditable, useEvent } from '../events'
import FileButton from '../FileButton.vue'
import {
  fields,
  keepLeftOut,
  keepOpenFile,
  keptOpenFile,
  letterSets,
  readFile,
  sendFile,
  type CheckView,
  type Choices,
  type Field,
  type FileProblem,
  type FileView,
} from '../registrationFile'
import RowProblems from '../RowProblems.vue'
import { useSession } from '../session'

/** More unknown races than this mean that another column has the race, so the choice stops there. */
const mostRaces = 10

const { t, n, locale } = useI18n()
const router = useRouter()
const { can, notice, session } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const editable = useEditable(event, () => can('ManageRegistrations'))
const user = computed(() => session.value?.user ?? null)
const races = computed(() => event.value?.races ?? [])
const list = computed(() => `/events/${event.value?.id}/registrations`)
const address = computed(() => `/api/events/${event.value?.id}/imports`)

/** The file in memory; not deep, because the browser refuses to read a file through a proxy. */
const file = shallowRef<File | null>(null)
const nothingChosen: Choices = { letters: 'Western', sheet: 0, firstRow: 0, columns: null, races: [] }
const choices = ref<Choices>({ ...nothingChosen })
/** What the server says about the columns; null before a file is chosen. */
const view = ref<FileView | null>(null)
/** What the server says about the rows; null as long as somebody looks at the columns. */
const check = ref<CheckView | null>(null)
/** What went wrong last, as the key of its text; empty if nothing did. */
const problem = ref<FileProblem | 'NoName' | ''>('')
/** Name of the file the problem is about, which is not always the open one. */
const problemFile = ref('')
/** Says that a meaning has moved from one column to another. */
const moved = ref('')
const busy = ref(false)

const heading = useTemplateRef('heading')
/** Each step replaces the one before with its buttons, and the focus would go with them. */
async function toTop(): Promise<void> {
  await nextTick()
  heading.value?.focus()
}

/** Counts requests so a slow, older answer cannot overwrite a newer one. */
let generation = 0
onUnmounted(() => generation++)
/**
 * Sends the file with what is chosen. If it did not work, the page says why.
 * @param step What the server should do: `/columns`, `/check`, or empty for taking over the file.
 * @returns The answer; null if it did not work or something newer was sent.
 */
async function ask<Answer extends object>(step: string, sent: File, chosen: Choices): Promise<Answer | null> {
  const mine = ++generation
  busy.value = true
  const answer = await sendFile<Answer>(address.value + step, sent, chosen)
  if (mine !== generation) return null
  busy.value = false
  // A string is a problem, everything else the answer.
  if (typeof answer !== 'string') {
    problem.value = ''
    return answer
  }
  problem.value = answer
  problemFile.value = sent.name
  // The event was closed or is gone; the page then says so by itself.
  if (answer === 'Closed' || answer === 'Unknown') void reloadEvent()
  return null
}

/** Remembers the state for the case that the computer is locked. */
function keep(): void {
  if (!file.value || !event.value) return
  keepOpenFile({
    eventId: event.value.id,
    user: user.value,
    file: file.value,
    choices: choices.value,
    checking: check.value !== null,
  })
}

/**
 * Shows how the server reads the columns, with a suggestion if nothing is chosen yet.
 * @returns Whether it worked.
 */
async function look(sent: File, chosen: Choices): Promise<boolean> {
  const answer = await ask<FileView>('/columns', sent, chosen)
  if (!answer) return false
  // The answer leaves out empty columns, but the server wants one meaning for each column from the left.
  const width = Math.max(0, ...answer.columns.map((column) => column.index + 1))
  const columns: (Field | null)[] = Array.from({ length: width }, () => null)
  for (const column of answer.columns) columns[column.index] = column.field
  file.value = sent
  view.value = answer
  choices.value = { ...chosen, firstRow: answer.firstRow, columns }
  keep()
  return true
}

/** Opens the file somebody has chosen. */
async function choose(changed: Event): Promise<void> {
  const input = changed.target as HTMLInputElement
  const chosen = input.files?.[0]
  // So that the same file can be chosen again after somebody has changed it.
  input.value = ''
  if (!chosen) return
  moved.value = ''
  const read = await readFile(chosen)
  if (typeof read === 'string') {
    problem.value = read
    problemFile.value = chosen.name
    return
  }
  if (await look(read, { ...nothingChosen })) await toTop()
}

/** Gives a column another meaning. Each meaning belongs to one column only, so another one with the same loses it. */
async function setField(index: number, field: Field | null): Promise<void> {
  const columns = [...choices.value.columns!]
  moved.value = ''
  const before = field === null ? -1 : columns.indexOf(field)
  if (before >= 0) {
    const loser = view.value!.columns.find((column) => column.index === before)!
    moved.value = t('import.moved', { field: t(`import.fields.${field}`), column: titleOf(loser) })
    columns[before] = null
  }
  columns[index] = field
  // At once, because the answer takes a moment and until then the choice would jump back.
  choices.value.columns = columns
  await look(file.value!, choices.value)
}
/** Another sheet or other letters: everything about the columns is new. */
const reread = (change: Partial<Choices>) => look(file.value!, { ...nothingChosen, letters: choices.value.letters, ...change })
/** Whether the first row has headings; the data then begin in the second one. */
const setHeadings = (first: boolean) => look(file.value!, { ...choices.value, firstRow: first ? 1 : 0 })

/** Whether some column has this meaning. */
const has = (field: Field) => choices.value.columns?.includes(field) ?? false
/** Whether the names are known. Without them nobody can be taken over. */
const hasName = computed(() => has('FullName') || has('FullNameLastFirst') || (has('FirstName') && has('LastName')))
/** The heading of a column, or "Spalte 3" if it has none. */
const titleOf = (column: FileView['columns'][number]) => column.heading ?? t('import.columnNumber', { number: column.index + 1 })
/** The rows of the table with the columns: each column of the file is one row. */
const columnRows = computed(() =>
  (view.value?.columns ?? []).map((column) => ({
    ...column,
    id: String(column.index),
    title: titleOf(column),
    // As chosen, which is ahead of the answer of the server for a moment.
    field: choices.value.columns?.[column.index] ?? null,
  })),
)
/** Values as people write them here: dates arrive from Excel as 1987-10-03. */
function sampleOf(sample: string): string {
  const isDate = /^\d{4}-\d\d-\d\d$/.test(sample)
  return isDate && locale.value === 'de' ? sample.split('-').reverse().join('.') : sample
}

/** Goes on to the rows. */
async function toCheck(): Promise<void> {
  if (!hasName.value) {
    problem.value = 'NoName'
    return
  }
  moved.value = ''
  const answer = await ask<CheckView>('/check', file.value!, choices.value)
  if (!answer) return
  check.value = answer
  keep()
  await toTop()
}
/** Goes back to the columns. */
async function toColumns(): Promise<void> {
  problem.value = ''
  check.value = null
  keep()
  await toTop()
}

/** The race that is chosen for a name of the file; empty if none is. */
const raceOf = (text: string) => choices.value.races.find((race) => race.text === text)?.raceId ?? ''
/** Chooses a race for a name of the file, or none with an empty id, and checks the rows again. */
async function setRace(text: string, raceId: string): Promise<void> {
  const others = choices.value.races.filter((race) => race.text !== text)
  choices.value.races = raceId ? [...others, { text, raceId }] : others
  keep()
  const answer = await ask<CheckView>('/check', file.value!, choices.value)
  if (answer) check.value = answer
}

/** What the button does; empty if there is nothing to take over. */
const action = computed(() => {
  if (!check.value) return ''
  const { added, numbers } = check.value
  if (added > 0) return t('import.takeOver', { count: n(added) }, added)
  // Everybody is there already, but the file has start numbers for some of them.
  return numbers > 0 ? t('import.addNumbers', { count: n(numbers) }, numbers) : ''
})

/** Stores the registrations and returns to the list. */
async function takeOver(): Promise<void> {
  if (busy.value) return
  const done = await ask<CheckView>('', file.value!, choices.value)
  if (!done) return
  keepOpenFile(null)
  const { importId } = done
  const rows = done.rows.filter((row) => row.outcome === 'Skipped')
  keepLeftOut(importId ? { eventId: event.value!.id, importId, fileName: file.value!.name, user: user.value, rows } : null)
  notice.value = t('import.done', { added: n(done.added), skipped: n(done.skipped) })
  // The page for preparing the event says how many registrations there are.
  void reloadEvent()
  await router.push(list.value)
}
/** Forgets the file when somebody cancels. */
function giveUp(): void {
  keepOpenFile(null)
}

// Back after the computer was locked, or from another page: go on where it was.
watch(
  () => (editable.value ? event.value?.id : undefined),
  async (id) => {
    if (!id || file.value) return
    const kept = keptOpenFile(id, user.value)
    if (!kept) return
    const worked = await look(kept.file, kept.choices)
    if (worked && kept.checking) await toCheck()
  },
  { immediate: true },
)
</script>

<template>
  <div class="heading">
    <div>
      <h1 ref="heading" tabindex="-1">{{ t('pages.registrationFile.title') }}</h1>
      <p v-if="editable && races.length" class="muted lead">
        {{ t(check ? 'import.steps.check' : view ? 'import.steps.columns' : 'import.steps.file') }}
      </p>
    </div>
    <div v-if="event" class="buttons">
      <button v-if="check" type="button" @click="toColumns">{{ t('import.back') }}</button>
      <RouterLink :to="list" class="button" @click="giveUp">{{ t('frame.cancel') }}</RouterLink>
      <button v-if="check && action && editable" type="button" class="primary" :disabled="busy" @click="takeOver">
        {{ action }}
      </button>
      <button v-else-if="view && !check && editable" type="button" class="primary" :disabled="busy" @click="toCheck">
        {{ t('import.toCheck') }}
      </button>
    </div>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <p v-if="event?.state === 'Closed'" class="note">{{ t('prepare.closed') }}</p>
  <template v-else-if="event && !races.length">
    <p class="muted">{{ t('registrations.noRaces') }}</p>
    <RouterLink :to="`/events/${event.id}/prepare`" class="button">{{ t('registrations.toPrepare') }}</RouterLink>
  </template>
  <template v-else-if="editable">
    <p v-if="problem" role="alert">{{ t(`import.refused.${problem}`, { file: problemFile }) }}</p>

    <div v-if="!view" class="choose">
      <h2>{{ t('import.fileTitle') }}</h2>
      <p>{{ t('import.fileHint') }}</p>
      <FileButton class="primary" :disabled="busy" @change="choose">{{ t('import.choose') }}</FileButton>
    </div>

    <template v-else-if="!check">
      <div class="file">
        <span class="name">
          <strong>{{ file?.name }}</strong> <span class="muted">{{ t('import.rows', { count: n(view.rows) }, view.rows) }}</span>
        </span>
        <FileButton :disabled="busy" @change="choose">{{ t('import.chooseOther') }}</FileButton>
      </div>
      <div class="options">
        <div v-if="view.sheets.length > 1">
          <label for="sheet">{{ t('import.sheet') }}</label>
          <select id="sheet" :value="view.sheet" @change="reread({ sheet: Number(($event.target as HTMLSelectElement).value) })">
            <option v-for="(sheet, index) in view.sheets" :key="index" :value="index">{{ sheet }}</option>
          </select>
        </div>
        <div v-if="view.letters">
          <label for="letters">{{ t('import.letters') }}</label>
          <select
            id="letters"
            :value="choices.letters"
            aria-describedby="letters-hint"
            @change="reread({ letters: ($event.target as HTMLSelectElement).value as Choices['letters'] })"
          >
            <option v-for="set in letterSets" :key="set" :value="set">{{ t(`import.letterSets.${set}`) }}</option>
          </select>
          <p id="letters-hint" class="hint">{{ t('import.lettersHint') }}</p>
        </div>
        <label v-if="!view.headingsKnown" class="check">
          <input type="checkbox" :checked="view.firstRow > 0" @change="setHeadings(($event.target as HTMLInputElement).checked)" />
          {{ t('import.hasHeadings') }}
        </label>
      </div>
      <p>
        {{ t(view.headingsKnown ? 'import.columnsKnown' : 'import.columnsUnknown') }}
        {{ has('Number') ? '' : t('import.withoutNumbers') }}
        {{ has('Birth') && has('Gender') ? '' : t('import.withoutClass') }}
      </p>
      <!-- Always there, so that a screen reader reads out what appears in it. -->
      <div role="status"><p v-if="moved" class="moved">{{ moved }}</p></div>
      <DataTable
        :label="t('import.columnsTable')"
        :rows="columnRows"
        :columns="[
          { key: 'title', label: t('import.column') },
          { key: 'field', label: t('import.meaning') },
          { key: 'samples', label: t('import.samples') },
        ]"
      >
        <template #title="{ row }"><strong>{{ row.title }}</strong></template>
        <template #field="{ row }">
          <select
            :value="row.field ?? ''"
            :aria-label="t('import.meaningOf', { column: row.title })"
            @change="setField(row.index, (($event.target as HTMLSelectElement).value || null) as Field | null)"
          >
            <option value="">{{ t('import.ignore') }}</option>
            <option v-for="field in fields" :key="field" :value="field">{{ t(`import.fields.${field}`) }}</option>
          </select>
        </template>
        <!-- For a column with the whole name the names taken apart, so that somebody sees whether first and last name were told apart rightly. -->
        <template #samples="{ row }">
          <template v-if="(row.field === 'FullName' || row.field === 'FullNameLastFirst') && view!.names.length">
            <span v-for="(name, index) in view!.names" :key="index" class="split">
              {{ t('import.split', { first: name.firstName, last: name.lastName }) }}
            </span>
          </template>
          <template v-else>{{ row.samples.map(sampleOf).join(' · ') }}</template>
        </template>
      </DataTable>
    </template>

    <template v-else>
      <div role="status">
        <ul class="counts">
          <li><strong>{{ n(check.added) }}</strong> {{ t('import.counts.added', check.added) }}</li>
          <li v-if="check.numbers"><strong>{{ n(check.numbers) }}</strong> {{ t('import.counts.numbers', check.numbers) }}</li>
          <li v-if="check.present"><strong>{{ n(check.present) }}</strong> {{ t('import.counts.present', check.present) }}</li>
          <li v-if="check.skipped"><strong>{{ n(check.skipped) }}</strong> {{ t('import.counts.skipped', check.skipped) }}</li>
          <li v-if="check.notable"><strong>{{ n(check.notable) }}</strong> {{ t('import.counts.notable', check.notable) }}</li>
        </ul>
      </div>
      <p v-if="!action">{{ t('import.nothing') }}</p>
      <div v-if="check.unknownRaces.length" class="races">
        <h2>{{ t('import.racesTitle') }}</h2>
        <div v-for="(race, index) in check.unknownRaces.slice(0, mostRaces)" :key="race.text">
          <label :for="`race-${index}`">{{ race.text ? t('import.raceMeans', { text: race.text }) : t('import.withoutRace') }}</label>
          <select
            :id="`race-${index}`"
            :value="raceOf(race.text)"
            @change="setRace(race.text, ($event.target as HTMLSelectElement).value)"
          >
            <option value="">{{ t('import.ignore') }}</option>
            <option v-for="known in races" :key="known.id" :value="known.id">{{ known.name }}</option>
          </select>
          <span class="muted">{{ t('import.rows', { count: n(race.rows) }, race.rows) }}</span>
        </div>
        <p v-if="check.unknownRaces.length > mostRaces" class="note">
          {{ t('import.moreRaces', { count: n(check.unknownRaces.length - mostRaces) }) }}
        </p>
      </div>
      <template v-if="check.rows.length">
        <h2>{{ t('import.look') }}</h2>
        <p v-if="check.rows.length < check.skipped + check.notable" class="muted">
          {{ t('import.firstOnly', { count: n(check.rows.length) }) }}
        </p>
        <RowProblems :rows="check.rows" :label="t('import.look')" outcomes />
      </template>
    </template>
  </template>
</template>

<style scoped>
/* Only the script gives it the focus, after a step has replaced the one before. */
h1:focus {
  outline: none;
}
.buttons {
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
.file {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 1rem;
}
.name {
  min-width: 0;
  overflow-wrap: anywhere;
}
.options {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem 1.5rem;
}
.options > * {
  margin-top: 0.75rem;
}
label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
.file label,
.choose label {
  display: inline-flex;
  margin: 0;
}
.check {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  min-height: 44px;
  margin-bottom: 0;
}
.check input {
  width: 1.25rem;
  min-height: 1.25rem;
  margin: 0;
}
.moved {
  margin: 0 0 1rem;
  padding: 0.625rem 0.875rem;
  border-radius: 8px;
  background: var(--surface);
}
td select {
  margin: 3px 0;
}
.split {
  display: block;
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
.races > div {
  display: grid;
  grid-template-columns: minmax(0, 18rem) minmax(0, 14rem) auto;
  gap: 0.25rem 1rem;
  align-items: center;
  margin-bottom: 0.5rem;
}
.races label {
  margin: 0;
  overflow-wrap: anywhere;
}
@media (max-width: 720px) {
  .races > div {
    grid-template-columns: minmax(0, 1fr);
    margin-bottom: 1rem;
  }
}
</style>
