<script setup lang="ts">
/** Everybody the club knows, from all events. From here somebody opens a person or adds one. */
import { computed, onMounted, onUnmounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import AppIcon from '../AppIcon.vue'
import DataTable from '../DataTable.vue'
import NewRunnerDialog from '../NewRunnerDialog.vue'
import { plain } from '../registrations'
import { byOrder, loadKeeping, runnerOrders, type RunnerOrder, type RunnerSummary } from '../runners'
import RunnerExcelDialog from '../RunnerExcelDialog.vue'
import SearchField from '../SearchField.vue'
import { useSession } from '../session'

const { t, n, locale } = useI18n()
const router = useRouter()
const { can } = useSession()

/** Null until the server has answered. */
const runners = ref<RunnerSummary[] | null>(null)
const loadFailed = ref(false)
/** Set on unmount so a late answer changes nothing. */
let disposed = false

/** Loads everybody. */
async function load(): Promise<void> {
  loadFailed.value = false
  try {
    const response = await fetch('/api/runners')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const body = (await response.json()) as RunnerSummary[]
    if (!disposed) runners.value = body
  } catch {
    if (!disposed) loadFailed.value = true
  }
}
/** After how many years without a race the club is asked to tidy up; null as long as there is nothing to tidy up. */
const years = ref<number | null>(null)
const due = computed(() => (runners.value ?? []).filter((runner) => runner.due).length)
/** Finds out whether there is something to tidy up, for those who may do that. */
async function askToTidyUp(): Promise<void> {
  if (!due.value || !can('DeleteRunners')) return
  try {
    const keeping = await loadKeeping()
    if (!disposed) years.value = keeping.years
  } catch {
    // Only a reminder. It comes with the next visit, and the list works without it.
  }
}
onMounted(async () => {
  await load()
  await askToTidyUp()
})
onUnmounted(() => (disposed = true))

const search = ref('')
/** Whom to show: everybody, or only those who agreed or did not agree to being remembered. */
const consent = ref<'' | 'yes' | 'no'>('')
const order = ref<RunnerOrder>('name')
const filtered = computed(() => search.value !== '' || consent.value !== '')
const agreed = computed(() => (runners.value ?? []).filter((runner) => runner.agreed).length)

const sorted = computed(() => [...(runners.value ?? [])].sort(byOrder(order.value, locale.value)))
/** What the search looks at for each person, by the id. Kept, so that it is not made again for every search. */
const texts = computed(
  () =>
    new Map(
      (runners.value ?? []).map((runner) => {
        const { firstName, lastName, club, town, birthYear } = runner
        // Both orders of the name, because people type either.
        const searched = [firstName + lastName, lastName + firstName, club ?? '', town ?? '', String(birthYear ?? '')]
        return [runner.id, searched.map(plain)]
      }),
    ),
)
/** What is left after the choice and the search. */
const shown = computed(() => {
  const wanted = plain(search.value)
  return sorted.value.filter((runner) => {
    const consentFits = consent.value === '' || runner.agreed === (consent.value === 'yes')
    return consentFits && texts.value.get(runner.id)!.some((text) => text.includes(wanted))
  })
})

const searchField = useTemplateRef('searchField')
/** Undoes the search and the choice. */
function showAll(): void {
  consent.value = ''
  // Also takes the focus, which would go away with the button.
  searchField.value?.clear()
}

const newRunner = useTemplateRef('newRunner')
const excelDialog = useTemplateRef('excelDialog')
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.runners.title') }}</h1>
      <p v-if="runners?.length" class="muted lead">
        {{ t('runners.count', { count: n(runners.length) }, runners.length) }}
        {{ t('runners.agreed', { count: n(agreed) }, agreed) }}
      </p>
    </div>
    <div v-if="runners" class="buttons">
      <button v-if="can('ExportRunners') && runners.length" type="button" class="file" aria-haspopup="dialog" @click="excelDialog?.open()">
        <AppIcon name="download" :size="18" />{{ t('runners.excel.open') }}
      </button>
      <RouterLink v-if="can('ManageTeams')" to="/runners/clubs" class="button">{{ t('pages.clubs.title') }}</RouterLink>
      <button type="button" aria-haspopup="dialog" @click="newRunner?.open()">{{ t('runners.new') }}</button>
    </div>
  </div>
  <template v-if="loadFailed">
    <p role="alert">{{ t('runners.loadFailed') }}</p>
    <button type="button" @click="load">{{ t('events.retry') }}</button>
  </template>
  <p v-else-if="runners && !runners.length" class="muted">{{ t('runners.none') }}</p>
  <template v-else-if="runners">
    <div v-if="years !== null" class="note tidy">
      <p>
        <strong>{{ t('runners.tidy.due', { count: n(due), since: t('runners.tidy.since', years) }, due) }}</strong>
        {{ t('runners.tidy.invitation') }}
      </p>
      <RouterLink to="/runners/tidy" class="button">{{ t('pages.tidy.title') }}</RouterLink>
    </div>
    <div class="filter">
      <div class="wide">
        <label for="search">{{ t('registrations.search') }}</label>
        <SearchField id="search" ref="searchField" v-model="search" />
      </div>
      <div>
        <label for="consent">{{ t('runners.remember') }}</label>
        <select id="consent" v-model="consent">
          <option value="">{{ t('registrations.allRaces') }}</option>
          <option value="yes">{{ t('runners.consent.yes') }}</option>
          <option value="no">{{ t('runners.consent.no') }}</option>
        </select>
      </div>
      <div>
        <label for="order">{{ t('runners.order') }}</label>
        <select id="order" v-model="order">
          <option v-for="one in runnerOrders" :key="one" :value="one">{{ t(`runners.orders.${one}`) }}</option>
        </select>
      </div>
    </div>
    <!-- Always there, so that a screen reader reads out what the search has found. -->
    <p class="muted found" role="status">
      {{ filtered ? t('registrations.found', { count: n(shown.length), all: n(runners.length) }) : '' }}
    </p>
    <template v-if="!shown.length">
      <p>{{ t('runners.nobody') }}</p>
      <button type="button" @click="showAll">{{ t('runners.showAll') }}</button>
    </template>
    <DataTable
      v-else
      :label="t('pages.runners.title')"
      :rows="shown"
      :columns="[
        { key: 'name', label: t('prepare.name') },
        { key: 'year', label: t('registrations.columns.year'), right: true },
        { key: 'club', label: t('registrations.columns.club') },
        { key: 'last', label: t('runners.last') },
        { key: 'agreed', label: t('runners.remember') },
      ]"
    >
      <template #name="{ row }">
        <RouterLink :to="`/runners/${row.id}`" class="open">{{ row.lastName }}, {{ row.firstName }}</RouterLink>
      </template>
      <template #year="{ row }">{{ row.birthYear }}</template>
      <template #club="{ row }">{{ row.club ?? row.town }}</template>
      <template #last="{ row }">{{ row.lastEvent }}</template>
      <template #agreed="{ row }">{{ t(row.agreed ? 'runners.yes' : 'runners.no') }}</template>
    </DataTable>
  </template>
  <RunnerExcelDialog v-if="runners && can('ExportRunners')" ref="excelDialog" :all="runners.length" :agreed="agreed" />
  <NewRunnerDialog v-if="runners" ref="newRunner" :known="runners" @created="router.push(`/runners/${$event}`)" />
</template>

<style scoped>
/* In a narrow window it stands right above the first field. */
.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 1rem;
}
.file {
  display: inline-flex;
  align-items: center;
  gap: 0.375rem;
}
.tidy {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 1rem;
}
.tidy p {
  flex: 1 1 18rem;
  margin: 0;
}
.filter {
  display: flex;
  flex-wrap: wrap;
  gap: 0.875rem 1rem;
}
.filter > div {
  flex: 0 1 12rem;
  min-width: 0;
}
.filter > .wide {
  flex-basis: 18rem;
}
@media (max-width: 720px) {
  .filter > div {
    flex-grow: 1;
  }
}
label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
.filter :is(input, select) {
  width: 100%;
}
.found {
  min-height: 1.4em;
  margin: 0.5rem 0;
}
.open {
  display: inline-flex;
  align-items: center;
  min-height: 44px;
  font-weight: 650;
  overflow-wrap: anywhere;
}
</style>
