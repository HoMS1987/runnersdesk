<script setup lang="ts">
/** All events of the club, the latest first. From here somebody opens one or creates a new one. */
import { onMounted, onUnmounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import DataTable from '../DataTable.vue'
import { dateOf, type EventSummary } from '../events'
import NewEventDialog from '../NewEventDialog.vue'
import { useSession } from '../session'

const { t, d, n } = useI18n()
const router = useRouter()
const { can } = useSession()

/** Null until the server has answered. */
const events = ref<EventSummary[] | null>(null)
const loadFailed = ref(false)
/** Set on unmount so a late answer changes nothing. */
let disposed = false

async function load(): Promise<void> {
  loadFailed.value = false
  try {
    const response = await fetch('/api/events')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const body = (await response.json()) as EventSummary[]
    if (!disposed) events.value = body
  } catch {
    if (!disposed) loadFailed.value = true
  }
}
onMounted(load)
onUnmounted(() => (disposed = true))

/** Key of the text for how far an event is. Times without closing are named, because closing is easily forgotten. */
const stateOf = (event: EventSummary) => (event.state === 'Closed' ? 'closed' : event.hasTimes ? 'hasTimes' : event.state === 'Running' ? 'running' : 'planned')

const newEvent = useTemplateRef('newEvent')
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.events.title') }}</h1>
      <p class="muted lead">{{ t(can('ManageEvents') ? 'events.lead' : 'events.leadReading') }}</p>
    </div>
    <button v-if="can('ManageEvents')" type="button" class="primary" aria-haspopup="dialog" @click="newEvent?.open()">{{ t('events.new') }}</button>
  </div>
  <template v-if="loadFailed">
    <p role="alert">{{ t('events.loadFailed') }}</p>
    <button type="button" @click="load">{{ t('events.retry') }}</button>
  </template>
  <p v-else-if="events && !events.length" class="muted">{{ t('events.none') }}</p>
  <DataTable
    v-else-if="events"
    :label="t('pages.events.title')"
    :rows="events"
    :columns="[
      { key: 'name', label: t('events.columns.name') },
      { key: 'day', label: t('prepare.day') },
      { key: 'location', label: t('events.columns.location') },
      { key: 'runners', label: t('events.columns.runners'), right: true },
      { key: 'state', label: t('events.columns.state') },
    ]"
  >
    <template #name="{ row }"><RouterLink :to="`/events/${row.id}`" class="open">{{ row.name }}</RouterLink></template>
    <template #day="{ row }">{{ d(dateOf(row.day), 'day') }}</template>
    <template #location="{ row }">{{ row.location }}</template>
    <template #runners="{ row }">{{ n(row.runners) }}</template>
    <template #state="{ row }">{{ t(`events.state.${stateOf(row)}`) }}</template>
  </DataTable>
  <!-- A new event needs its races first, so it does not begin at its overview. -->
  <NewEventDialog v-if="can('ManageEvents')" ref="newEvent" @created="router.push(`/events/${$event}/prepare`)" />
</template>

<style scoped>
.open {
  display: inline-flex;
  align-items: center;
  min-height: 44px;
  font-weight: 650;
  overflow-wrap: anywhere;
}
</style>
