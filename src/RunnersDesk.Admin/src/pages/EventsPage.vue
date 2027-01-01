<script setup lang="ts">
/** All events of the club, the latest first. From here somebody opens one or creates a new one. */
import { computed, onMounted, onUnmounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import DataTable from '../DataTable.vue'
import { dateOf, type EventSummary } from '../events'
import NewEventDialog from '../NewEventDialog.vue'
import { loadPractice, type Practice } from '../practice'
import PracticeDialog from '../PracticeDialog.vue'
import { useSession } from '../session'

const { t, d, n } = useI18n()
const router = useRouter()
const { can, warning } = useSession()

/** Null until the server has answered. */
const events = ref<EventSummary[] | null>(null)
const loadFailed = ref(false)
/** Whether an event for practising can be created; null while that is not known. */
const practice = ref<Practice | null>(null)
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
onMounted(async () => {
  if (!can('ManageEvents')) return
  try {
    const answer = await loadPractice()
    if (!disposed) practice.value = answer
  } catch {
    // The list matters more. Without an answer, practising is not offered this time.
  }
})
onUnmounted(() => (disposed = true))

/** Key of the text for how far an event is. Times without closing are named, because closing is easily forgotten. */
const stateOf = (event: EventSummary) => (event.state === 'Closed' ? 'closed' : event.hasTimes ? 'hasTimes' : event.state === 'Running' ? 'running' : 'planned')

/** Events a new one can be based on. The invented one is no example for a real one. */
const templates = computed(() => (events.value ?? []).filter((event) => !event.isPractice))

/**
 * Opens the new event where its races are, because it needs them first.
 * @param id The new event.
 * @param template Name of the event whose races it has got; empty if it has none yet.
 */
async function prepare(id: string, template: string): Promise<void> {
  await router.push(`/events/${id}/prepare`)
  // It asks for a check, so it stays until somebody closes it. Changing the page clears it, so it comes after that.
  if (template) warning.value = t('events.template.done', { name: template })
}

const newEvent = useTemplateRef('newEvent')
const practiceDialog = useTemplateRef('practiceDialog')
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.events.title') }}</h1>
      <p class="muted lead">{{ t(can('ManageEvents') ? 'events.lead' : 'events.leadReading') }}</p>
    </div>
    <div v-if="can('ManageEvents')" class="buttons">
      <button type="button" class="primary" aria-haspopup="dialog" @click="newEvent?.open()">{{ t('events.new') }}</button>
      <!-- There is only one at a time. -->
      <button v-if="practice?.isOffered && !practice.eventId" type="button" aria-haspopup="dialog" @click="practiceDialog?.open()">
        {{ t('practice.create.open') }}
      </button>
    </div>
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
    <template #name="{ row }">
      <RouterLink :to="`/events/${row.id}`" class="open">{{ row.name }}</RouterLink>
      <span v-if="row.isPractice" class="mark">{{ t('practice.label') }}</span>
    </template>
    <template #day="{ row }">{{ d(dateOf(row.day), 'day') }}</template>
    <template #location="{ row }">{{ row.location }}</template>
    <template #runners="{ row }">{{ n(row.runners) }}</template>
    <template #state="{ row }">{{ t(`events.state.${stateOf(row)}`) }}</template>
  </DataTable>
  <NewEventDialog v-if="can('ManageEvents')" ref="newEvent" :templates="templates" @created="prepare" />
  <PracticeDialog v-if="can('ManageEvents')" ref="practiceDialog" action="create" @done="router.push(`/events/${$event}`)" />
</template>

<style scoped>
.open {
  display: inline-flex;
  align-items: center;
  min-height: 44px;
  font-weight: 650;
  overflow-wrap: anywhere;
}
.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 1rem;
}
.mark {
  margin-left: 0.5rem;
  padding: 0.125rem 0.5rem;
  border-radius: 999px;
  background: var(--warning-surface);
  color: var(--warning-text);
  font-size: 0.875rem;
}
</style>
