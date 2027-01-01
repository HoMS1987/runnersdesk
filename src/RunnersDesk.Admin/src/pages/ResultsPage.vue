<script setup lang="ts">
/** The results of the races. From here the club creates result lists and certificates. */
import { computed, onUnmounted, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from '../AppIcon.vue'
import CertificatesDialog from '../CertificatesDialog.vue'
import DataTable from '../DataTable.vue'
import DisqualifyDialog from '../DisqualifyDialog.vue'
import { useEditable, useEvent } from '../events'
import ResultExcelDialog from '../ResultExcelDialog.vue'
import ResultListDialog from '../ResultListDialog.vue'
import { isFinished, isUnclear, isWithoutTime, lacksClass, type Result } from '../results'
import { useSession } from '../session'
import { nameOfRunner, timeText } from '../timeFile'

const { t, n, locale } = useI18n()
const { can, notice } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const editable = useEditable(event, () => can('ManageTimes'))
const heading = useTemplateRef('heading')
const listDialog = useTemplateRef('listDialog')
const excelDialog = useTemplateRef('excelDialog')
const certificatesDialog = useTemplateRef('certificatesDialog')
const disqualifyDialog = useTemplateRef('disqualifyDialog')

const races = computed(() => event.value?.races ?? [])
/** The race somebody has chosen; empty before. */
const raceId = ref('')
/** The race to show. At first one with places, because the others have nothing to list. */
const race = computed(
  () => races.value.find((one) => one.id === raceId.value) ?? races.value.find((one) => !one.withoutScoring) ?? races.value[0],
)
/** Address of the race on the server. */
const base = computed(() => `/api/events/${event.value?.id}/races/${race.value?.id}`)

/** The results of that race; null before the first answer. */
const results = ref<Result[] | null>(null)
const failed = ref(false)
/** Counts loads so a slow, older answer cannot overwrite a newer one. */
let generation = 0
/** Loads the results of the race. */
async function load(): Promise<void> {
  const mine = ++generation
  if (!race.value) return
  try {
    const response = await fetch(`${base.value}/results`)
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const body = (await response.json()) as Result[]
    if (mine !== generation) return
    results.value = body
    failed.value = false
  } catch {
    if (mine === generation) failed.value = true
  }
}
watch(
  () => race.value?.id,
  () => {
    // Another race must never appear below the name of this one.
    results.value = null
    failed.value = false
    void load()
  },
  { immediate: true },
)
onUnmounted(() => generation++)

const finished = computed(() => results.value?.filter(isFinished).length ?? 0)
/** What the page says below its heading. */
const lead = computed(() => {
  if (!race.value || !results.value) return ''
  const { name, withoutScoring } = race.value
  const count = withoutScoring ? results.value.length : finished.value
  return t(withoutScoring ? 'results.unscoredLead' : 'results.lead', { race: name, count: n(count) }, count)
})
/** What only the club can decide, in one or two sentences; empty if nothing is open or nobody gets a place. */
const openCases = computed(() => {
  if (!results.value || race.value?.withoutScoring) return ''
  const sentences: string[] = []
  const withoutTime = results.value.filter(isWithoutTime).length
  const unclear = results.value.filter(isUnclear).length
  if (withoutTime > 0) sentences.push(t('eventOverview.withoutTime', { count: n(withoutTime) }, withoutTime))
  if (unclear > 0) sentences.push(t('eventOverview.otherCases', { count: n(unclear) }, unclear))
  return sentences.join(' ')
})
/** How many at the finish miss a place because something is not known about them. */
const withoutClass = computed(() => (race.value?.withoutScoring ? 0 : (results.value?.filter(lacksClass).length ?? 0)))
/** What that means for a PDF. */
const pdfHint = computed(() => (openCases.value ? t('results.openHint') : ''))
/** Those with a time that counts. The others are decided where the open cases are. */
const runners = computed(() => results.value?.filter((r) => r.status === 'Regular' && r.timeMs !== null) ?? [])

const nameOf = (result: Result) => nameOfRunner(result) || t('registrations.deletedPerson')
/** A place as the table shows it. Only an equal time leaves one open. */
function placeText(place: number | null, result: Result): string {
  if (place !== null) return n(place)
  return result.sameTime ? t('results.undecided') : '–'
}
/** The place within gender or age class. Whoever has no age class is not in one, even with an equal time. */
const ageClassPlaceText = (result: Result) => (result.ageClass === null ? '–' : placeText(result.ageClassPlace, result))

/** The time as the table shows it. It is missing only if the club has not said why there is none. */
function timeOf(result: Result): string {
  if (result.timeMs !== null) return timeText(result.timeMs, locale.value)
  return isWithoutTime(result) ? t('results.missing') : '–'
}

/** After a disqualification: all places behind may have changed. */
async function disqualified(name: string): Promise<void> {
  notice.value = t('results.disqualified', { name })
  // The dialog gives the focus back to its button, which is gone if nobody else can be chosen.
  heading.value?.focus()
  await load()
}
/** The page is not up to date any more. */
async function outdated(): Promise<void> {
  await Promise.all([reloadEvent(), load()])
}
</script>

<template>
  <div class="heading">
    <div>
      <h1 ref="heading" tabindex="-1">{{ t('pages.results.title') }}</h1>
      <!-- Always there, so that a screen reader reads out the other race. -->
      <p class="muted lead" role="status">{{ lead }}</p>
    </div>
    <div v-if="race && results?.length" class="buttons">
      <button type="button" :class="{ primary: race.withoutScoring }" @click="certificatesDialog?.open()">
        <AppIcon name="download" :size="18" />{{ t('results.certificates') }}
      </button>
      <button v-if="!race.withoutScoring" type="button" @click="excelDialog?.open()">
        <AppIcon name="download" :size="18" />{{ t('results.excel') }}
      </button>
      <button v-if="!race.withoutScoring" type="button" class="primary" @click="listDialog?.open()">
        <AppIcon name="download" :size="18" />{{ t('results.list') }}
      </button>
    </div>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <p v-if="event && !race">{{ t('results.noRaces') }}</p>
  <div v-if="race" class="bar">
    <div v-if="races.length > 1" role="group" :aria-label="t('registrations.race')" class="races">
      <button v-for="one in races" :key="one.id" type="button" :aria-pressed="one.id === race.id" @click="raceId = one.id">{{ one.name }}</button>
    </div>
    <div v-if="editable && !race.withoutScoring" class="buttons">
      <button v-if="runners.length" type="button" class="quiet" @click="disqualifyDialog?.open()">{{ t('results.disqualifyOne') }}</button>
      <!-- The way back from a disqualification, also when nothing is open. -->
      <RouterLink :to="`/events/${event!.id}/times/open`" class="button quiet">{{ t('eventOverview.decisions') }}</RouterLink>
    </div>
  </div>
  <template v-if="failed">
    <p role="alert">{{ t('results.loadFailed') }}</p>
    <button type="button" @click="load">{{ t('events.retry') }}</button>
  </template>
  <template v-if="race && results">
    <p v-if="!results.length">{{ t('results.nobodyRegistered') }}</p>
    <p v-else-if="race.withoutScoring">{{ t('results.unscored') }}</p>
    <template v-else>
      <p v-if="openCases" class="note">
        {{ openCases }}
        <RouterLink v-if="editable" :to="`/events/${event!.id}/times/open`">{{ t('results.decide') }}</RouterLink>
      </p>
      <p v-if="withoutClass" class="note">
        {{ t('results.withoutClass', { count: n(withoutClass) }, withoutClass) }}
        <RouterLink :to="`/events/${event!.id}/registrations?only=ageClass`">{{ t('results.showThem') }}</RouterLink>
      </p>
      <DataTable
        :label="t('results.listOf', { race: race.name })"
        :rows="results"
        :columns="[
          { key: 'place', label: t('results.place'), right: true },
          { key: 'number', label: t('registrations.columns.number'), right: true },
          { key: 'name', label: t('openCases.name') },
          { key: 'year', label: t('results.year') },
          { key: 'club', label: t('results.club') },
          { key: 'ageClass', label: t('results.ageClass') },
          { key: 'ageClassPlace', label: t('results.ageClassPlace'), right: true },
          { key: 'genderPlace', label: t('results.genderPlace'), right: true },
          { key: 'time', label: t('results.time'), right: true },
        ]"
      >
        <template #place="{ row }"><strong>{{ placeText(row.place, row) }}</strong></template>
        <template #number="{ row }">{{ row.number }}</template>
        <template #name="{ row }">
          <strong>{{ nameOf(row) }}</strong>
          <span v-if="row.status !== 'Regular'" class="muted status">{{ t(`openCases.statuses.${row.status}`) }}</span>
        </template>
        <template #year="{ row }">{{ row.birthYear }}</template>
        <template #club="{ row }">{{ row.club ?? row.town }}</template>
        <template #ageClass="{ row }">{{ row.ageClass }}</template>
        <template #ageClassPlace="{ row }">{{ ageClassPlaceText(row) }}</template>
        <template #genderPlace="{ row }">{{ placeText(row.genderPlace, row) }}</template>
        <template #time="{ row }">{{ timeOf(row) }}</template>
      </DataTable>
    </template>
    <p v-if="editable && finished" class="onward">
      <RouterLink :to="`/events/${event!.id}/closing`" class="button">{{ t('results.toClosing') }}</RouterLink>
    </p>
    <ResultListDialog ref="listDialog" :base="base" :race="race.name" :results="results" :hint="pdfHint" />
    <ResultExcelDialog ref="excelDialog" :race-id="race.id" />
    <CertificatesDialog ref="certificatesDialog" :base="base" :race="race.name" :without-scoring="race.withoutScoring" :design="race.certificateDesignId" :hint="pdfHint" />
    <DisqualifyDialog
      ref="disqualifyDialog"
      :event-id="event!.id"
      :race="race.name"
      :runners="runners"
      @stored="disqualified"
      @outdated="outdated"
    />
  </template>
</template>

<style scoped>
/* Only the script gives it the focus. */
h1:focus {
  outline: none;
}
.buttons,
.bar,
.races {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}
.buttons button {
  display: inline-flex;
  align-items: center;
  gap: 0.375rem;
}
.bar {
  justify-content: space-between;
  margin: 0.75rem 0 1rem;
}
.races [aria-pressed='true'] {
  border-color: var(--primary);
  background: var(--selected);
}
.onward {
  text-align: right;
}
.status {
  display: block;
}
</style>
