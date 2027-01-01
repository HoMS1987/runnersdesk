<script setup lang="ts">
/** Asks what only the club can know after a race: why somebody has no time, and who was first at the same time. Every answer is stored at once. */
import { computed, onUnmounted, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import DataTable from '../DataTable.vue'
import EnterTimeDialog from '../EnterTimeDialog.vue'
import { useEditable, useEvent } from '../events'
import { longestReason, statuses, type Case, type Cases, type SameTime } from '../openCases'
import type { RunnerStatus } from '../registrations'
import { send, useSession } from '../session'
import { nameOfRunner, timeText } from '../timeFile'

const { t, n, locale } = useI18n()
const { can, notice } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const editable = useEditable(event, () => can('ManageTimes'))
const heading = useTemplateRef('heading')
const timeDialog = useTemplateRef('timeDialog')

/** What there is to decide; null before the first answer. */
const found = ref<Cases | null>(null)
const failed = ref(false)
/** Key of the text for a change that was not stored. */
const problem = ref('')
/** Positions somebody has chosen for a group with the same time that is not complete yet, by registration. */
const chosen = ref<Record<string, number | null>>({})

/** Counts loads so a slow, older answer cannot overwrite a newer one. */
let generation = 0
/** Loads what there is to decide. */
async function load(): Promise<void> {
  const mine = ++generation
  const id = event.value?.id
  if (!id) return
  try {
    const response = await fetch(`/api/events/${id}/cases`)
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const body = (await response.json()) as Cases
    if (mine !== generation) return
    found.value = body
    failed.value = false
  } catch {
    if (mine === generation) failed.value = true
  }
}
watch(
  () => event.value?.id,
  () => {
    found.value = null
    chosen.value = {}
    void load()
  },
  { immediate: true },
)
onUnmounted(() => generation++)

const raceName = (id: string) => event.value?.races.find((race) => race.id === id)?.name ?? ''
/** The order of the races in the event. */
const raceIndex = (id: string) => event.value?.races.findIndex((race) => race.id === id) ?? 0
const nameOf = (runner: Pick<Case, 'firstName' | 'lastName'>) => nameOfRunner(runner) || t('registrations.deletedPerson')
const time = (ms: number) => timeText(ms, locale.value)

/** In the order of the races and the start numbers. Decided ones stay in their place, so that nothing jumps away under the mouse. */
const cases = computed(() =>
  [...(found.value?.cases ?? [])].sort(
    (a, b) =>
      raceIndex(a.raceId) - raceIndex(b.raceId) ||
      (a.number ?? Infinity) - (b.number ?? Infinity) ||
      nameOf(a).localeCompare(nameOf(b), locale.value),
  ),
)
const sameTimes = computed(() =>
  [...(found.value?.sameTimes ?? [])].sort((a, b) => raceIndex(a.raceId) - raceIndex(b.raceId) || a.timeMs - b.timeMs),
)
const openCount = computed(() => [...cases.value, ...sameTimes.value].filter((one) => one.isOpen).length)

/** Why somebody is in the list. */
function why(one: Case): string {
  if (one.timeMs === null) return t('openCases.noTime')
  const shown = { time: time(one.timeMs) }
  if (one.isOpen) return t('openCases.startedAnyway', shown)
  return t(one.status === 'Regular' ? 'openCases.typedTime' : 'openCases.timeDoesNotCount', shown)
}

/** Stores an answer and shows what is open then. Tells whether it was stored. */
async function store(path: string, body: object): Promise<boolean> {
  problem.value = ''
  let done = false
  try {
    const response = await send('PUT', `/api/events/${event.value!.id}/cases/${path}`, body)
    if (response.status === 409) {
      const { reason } = (await response.json()) as { reason: string }
      problem.value = reason === 'Closed' ? 'openCases.closed' : 'openCases.changedMeanwhile'
      if (reason === 'Closed') void reloadEvent()
    } else if (response.status === 404) problem.value = 'openCases.changedMeanwhile'
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else done = true
  } catch {
    problem.value = 'openCases.saveFailed'
  }
  // After a refusal as well: the choice has to show again what is stored.
  await load()
  return done
}
/** Reasons as typed, by registration, until they are stored. Loading the list again must not wipe out what somebody is typing. */
const typedReasons = ref<Record<string, string>>({})
/** The reason sent last for a registration. Enter stores a reason, and leaving the field afterwards would send it again. */
const sentReasons = new Map<string, string>()
/** Stores the reason of a disqualification once somebody leaves its field or presses Enter. */
async function saveReason(one: Case): Promise<void> {
  const reason = typedReasons.value[one.id]?.trim()
  if (reason === undefined || reason === (sentReasons.get(one.id) ?? one.reason ?? '')) return
  sentReasons.set(one.id, reason)
  const done = await store(`${one.id}/status`, { status: one.status, reason: reason || null })
  // Somebody may have typed on or sent another one in the meantime.
  if (sentReasons.get(one.id) === reason) sentReasons.delete(one.id)
  if (done && typedReasons.value[one.id]?.trim() === reason) delete typedReasons.value[one.id]
}

/** Stores what became of somebody. A reason belongs to the former decision and goes with it. */
async function setStatus(one: Case, field: HTMLSelectElement): Promise<void> {
  delete typedReasons.value[one.id]
  await store(`${one.id}/status`, { status: field.value as RunnerStatus })
  const stored = found.value?.cases.find((known) => known.id === one.id)
  // After a refusal the browser would keep the new choice.
  if (stored) field.value = stored.status
  // A time that counts again is no case any more. Its row is gone, so the focus needs another place.
  else heading.value?.focus()
}

/** The position of a runner among those with the same time: chosen just now, or stored. */
const positionOf = (runner: SameTime['runners'][number]) => (runner.id in chosen.value ? chosen.value[runner.id]! : runner.position)
/** Takes the position of one runner. It is stored once everybody of the group has one, and also when somebody takes one back. */
async function setPosition(group: SameTime, id: string, position: number | null): Promise<void> {
  chosen.value = { ...chosen.value, [id]: position }
  const positions = group.runners.map((runner) => ({ id: runner.id, position: positionOf(runner) }))
  const complete = positions.every((one) => one.position !== null)
  if (!complete && group.isOpen) return
  const done = await store('same-time', { positions: complete ? positions : positions.map((one) => ({ ...one, position: null })) })
  const rest = { ...chosen.value }
  // Taking back one position leaves the others as chosen, so that only this one is missing.
  for (const runner of group.runners) {
    if (complete || !done) delete rest[runner.id]
    else rest[runner.id] = positions.find((one) => one.id === runner.id)!.position
  }
  chosen.value = rest
}
/** What the choice for two runners shows: the id of the first one, that they share the place, or nothing yet. */
function firstOf({ runners }: SameTime): string {
  const [a, b] = runners
  if (a!.position === null || b!.position === null) return ''
  if (a!.position === b!.position) return 'shared'
  return a!.position < b!.position ? a!.id : b!.id
}
/** Stores who of two was first. */
async function setFirst(group: SameTime, value: string): Promise<void> {
  const place = (id: string) => (value === '' ? null : value === 'shared' || value === id ? 1 : 2)
  await store('same-time', { positions: group.runners.map(({ id }) => ({ id, position: place(id) })) })
}

/** Whether somebody can type a time here: where there is none yet, or to put a typed one right. */
const canType = (one: Case) => one.isTimeTyped || (one.timeMs === null && one.status === 'Regular')
/** Says that a typed time is stored or taken away, and shows what is open then. */
async function stored(name: string, removed: boolean): Promise<void> {
  notice.value = t(removed ? 'openCases.timeRemoved' : 'openCases.timeStored', { name })
  await load()
}
</script>

<template>
  <div class="heading">
    <div>
      <h1 ref="heading" tabindex="-1">{{ t('pages.openCases.title') }}</h1>
      <p v-if="editable" class="muted lead">{{ t('openCases.storedAtOnce') }}</p>
    </div>
    <RouterLink v-if="event" :to="`/events/${event.id}`" class="button" :class="{ primary: found && !openCount }">
      {{ t(openCount ? 'openCases.later' : 'openCases.goOn') }}
    </RouterLink>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <p v-if="event?.state === 'Closed'" class="note">{{ t('prepare.closed') }}</p>
  <template v-else-if="editable">
    <template v-if="failed">
      <p role="alert">{{ t('openCases.loadFailed') }}</p>
      <button type="button" @click="load">{{ t('events.retry') }}</button>
    </template>
    <p v-if="problem" role="alert">{{ t(problem) }}</p>
    <!-- Always there, so that a screen reader reads out how many are left after each answer. -->
    <p role="status">
      <strong v-if="found">{{ openCount ? t('openCases.left', { count: n(openCount) }, openCount) : t('openCases.allDone') }}</strong>
    </p>
    <template v-if="sameTimes.length">
      <h2>{{ t('openCases.sameTime') }}</h2>
      <p>{{ t('openCases.sameTimeHint') }}</p>
      <div v-for="group in sameTimes" :key="group.runners[0]!.id" class="group">
        <template v-if="group.runners.length === 2">
          <label :for="`first-${group.runners[0]!.id}`">
            {{ t('openCases.whoWasFirst', { race: raceName(group.raceId), time: time(group.timeMs) }) }}
          </label>
          <select
            :id="`first-${group.runners[0]!.id}`"
            :value="firstOf(group)"
            @change="setFirst(group, ($event.target as HTMLSelectElement).value)"
          >
            <option value="">{{ t('openCases.stillOpen') }}</option>
            <option v-for="runner in group.runners" :key="runner.id" :value="runner.id">
              {{ t('openCases.runner', { name: nameOf(runner), number: runner.number ?? '–' }) }}
            </option>
            <option value="shared">{{ t('openCases.shared') }}</option>
          </select>
        </template>
        <fieldset v-else>
          <legend>{{ t('openCases.whichOrder', { race: raceName(group.raceId), time: time(group.timeMs) }) }}</legend>
          <p class="hint">{{ t('openCases.orderHint') }}</p>
          <div v-for="runner in group.runners" :key="runner.id" class="position">
            <label :for="`position-${runner.id}`">{{ t('openCases.runner', { name: nameOf(runner), number: runner.number ?? '–' }) }}</label>
            <select
              :id="`position-${runner.id}`"
              :value="positionOf(runner) ?? ''"
              @change="setPosition(group, runner.id, Number(($event.target as HTMLSelectElement).value) || null)"
            >
              <option value="">{{ t('openCases.stillOpen') }}</option>
              <option v-for="position in group.runners.length" :key="position" :value="position">{{ position }}</option>
            </select>
          </div>
        </fieldset>
      </div>
    </template>
    <template v-if="cases.length">
      <h2>{{ t('openCases.withoutTime') }}</h2>
      <DataTable
        :label="t('openCases.withoutTime')"
        :rows="cases"
        :columns="[
          { key: 'number', label: t('registrations.columns.number'), right: true },
          { key: 'name', label: t('openCases.name') },
          { key: 'race', label: t('registrations.race') },
          { key: 'why', label: t('openCases.why') },
          { key: 'decision', label: t('openCases.decision') },
        ]"
      >
        <template #number="{ row }">{{ row.number }}</template>
        <template #name="{ row }"><strong>{{ nameOf(row) }}</strong></template>
        <template #race="{ row }">{{ raceName(row.raceId) }}</template>
        <template #why="{ row }">{{ why(row) }}</template>
        <template #decision="{ row }">
          <span class="decision">
            <select
              :value="row.status"
              :aria-label="t('openCases.decisionFor', { name: nameOf(row) })"
              @change="setStatus(row, $event.target as HTMLSelectElement)"
            >
              <option value="Regular">
                {{ row.timeMs === null ? t('openCases.stillOpen') : t('openCases.timeCounts', { time: time(row.timeMs) }) }}
              </option>
              <option v-for="status in statuses" :key="status" :value="status">{{ t(`openCases.statuses.${status}`) }}</option>
            </select>
            <button
              v-if="canType(row)"
              type="button"
              class="quiet"
              :aria-label="t(row.isTimeTyped ? 'openCases.changeTimeFor' : 'openCases.enterTimeFor', { name: nameOf(row) })"
              @click="timeDialog?.open(row, nameOf(row))"
            >
              {{ t(row.isTimeTyped ? 'openCases.changeTime' : 'openCases.enterTime') }}
            </button>
          </span>
          <!-- Not for a deleted person, about whom nothing new is written down. -->
          <label v-if="row.status === 'Disqualified' && row.lastName !== null" class="reason">
            {{ t('openCases.reason') }}
            <input
              type="text"
              autocomplete="off"
              :maxlength="longestReason"
              :value="typedReasons[row.id] ?? row.reason ?? ''"
              :aria-label="t('openCases.reasonFor', { name: nameOf(row) })"
              @input="typedReasons[row.id] = ($event.target as HTMLInputElement).value"
              @keydown.enter="saveReason(row)"
              @blur="saveReason(row)"
            />
          </label>
        </template>
      </DataTable>
    </template>
    <EnterTimeDialog v-if="event" ref="timeDialog" :event-id="event.id" @stored="stored" @outdated="load" />
  </template>
</template>

<style scoped>
/* Only the script gives it the focus, after a row has gone. */
h1:focus {
  outline: none;
}
.group {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 1.5rem;
  margin-bottom: 0.5rem;
  padding: 0.75rem 1rem;
  border-radius: 8px;
  background: var(--surface);
}
.group > label {
  flex: 1 1 16rem;
}
.group > select {
  flex: 0 1 18rem;
  min-width: 0;
}
fieldset {
  min-width: 0;
  margin: 0;
  padding: 0;
  border: 0;
}
legend {
  padding: 0;
}
.position {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0.25rem 1rem;
  margin-top: 0.5rem;
}
.decision {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.25rem 0.5rem;
}
.reason {
  display: block;
  margin: 0.375rem 0;
}
.reason input {
  display: block;
  width: 100%;
  max-width: 20rem;
}
</style>
