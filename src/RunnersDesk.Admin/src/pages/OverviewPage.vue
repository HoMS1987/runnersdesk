<script setup lang="ts">
/** The start page: the way into the event that is due, and what else is still to do, each with the way there. */
import { computed, onUnmounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from '../AppIcon.vue'
import { useBackups, useWhen } from '../backups'
import { currentEvent, dateOf, type EventSummary } from '../events'
import { useSession } from '../session'
import { useTiming } from '../timing'

const { t, d } = useI18n()
const { overview: timing } = useTiming()
const { overview: backups, loadFailed: backupsUnknown } = useBackups()
const { when } = useWhen()
const { can } = useSession()

/** All events; null before the first answer, and for somebody who may not see them. */
const events = ref<EventSummary[] | null>(null)
const eventsFailed = ref(false)
/** Counts loads, so that an answer from before locking shows nothing any more. */
let generation = 0
async function loadEvents(): Promise<void> {
  const mine = ++generation
  events.value = null
  eventsFailed.value = false
  if (!can('SeeEvents')) return
  try {
    const response = await fetch('/api/events')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const body = (await response.json()) as EventSummary[]
    if (mine === generation) events.value = body
  } catch {
    if (mine === generation) eventsFailed.value = true
  }
}
watch(() => can('SeeEvents'), loadEvents, { immediate: true })
onUnmounted(() => generation++)
const current = computed(() => (events.value ? currentEvent(events.value) : undefined))
/** Nothing is planned, so a new event is the next step. */
const needsEvent = computed(() => events.value !== null && !current.value && can('ManageEvents'))

/** What is to do, the most urgent first. */
const tasks = computed(() => {
  const found = []
  // Only for people who can do something about it.
  const mine = can('ManageBackups') ? backups.value : null
  if (mine?.failed) found.push({ key: 'backupFailed', to: '/settings/backup' })
  if (mine?.copyDue) found.push({ key: mine.copiedAt ? 'copyOld' : 'copyMissing', to: '/settings/backup' })
  // Last, because the times of phones do not reach the results yet.
  if (timing.value && !timing.value.devices.some((device) => device.connected)) found.push({ key: 'noDevice', to: '/timing' })
  return found
})

/** "Nothing to do" is only true once everything has been answered. */
const known = computed(() => timing.value && (backups.value || !can('ManageBackups')))
/** Nobody knows whether the data are backed up. */
const unknown = computed(() => can('ManageBackups') && !backups.value && backupsUnknown.value)
</script>

<template>
  <h1>{{ t('pages.overview.title') }}</h1>
  <section v-if="current || needsEvent" class="next" aria-labelledby="next-title">
    <div>
      <h2 id="next-title">{{ current ? current.name : t('overview.newEvent.title') }}</h2>
      <p>{{ current ? d(dateOf(current.day), 'day') : t('overview.newEvent.hint') }}</p>
    </div>
    <RouterLink :to="current ? `/events/${current.id}` : '/events'" class="button primary">
      {{ t(current ? 'overview.openEvent' : 'overview.newEvent.action') }}
    </RouterLink>
  </section>
  <template v-if="eventsFailed">
    <p role="alert">{{ t('events.loadFailed') }}</p>
    <button type="button" @click="loadEvents">{{ t('events.retry') }}</button>
  </template>
  <template v-if="tasks.length || known || unknown">
    <h2>{{ t('overview.toDo') }}</h2>
    <ul v-if="tasks.length">
      <li v-for="task in tasks" :key="task.key">
        <span class="warning"><AppIcon name="warning" :size="18" /></span>
        <span class="text">
          <strong>{{ t(`overview.${task.key}.title`) }}</strong>
          <span class="muted">{{ t(`overview.${task.key}.hint`, { when: backups?.copiedAt ? when(backups.copiedAt) : '' }) }}</span>
        </span>
        <RouterLink :to="task.to" class="button">{{ t(`overview.${task.key}.action`) }}</RouterLink>
      </li>
    </ul>
    <p v-if="unknown" role="alert">{{ t('backups.loadFailed') }}</p>
    <p v-else-if="!tasks.length" class="muted">{{ t('overview.nothingToDo') }}</p>
  </template>
</template>

<style scoped>
.next {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem 1.5rem;
  margin-top: 1rem;
  padding: 1rem;
  border-radius: 8px;
  background: var(--surface);
}
.next > div {
  flex: 1 1 14rem;
  min-width: 0;
  overflow-wrap: anywhere;
}
.next h2 {
  margin: 0;
}
.next p {
  margin: 0.25rem 0 0;
}
ul {
  margin: 0;
  padding: 0;
  list-style: none;
}
li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.625rem;
  padding: 0.5rem 0;
  border-bottom: 1px solid var(--line);
}
.text {
  display: flex;
  /* In a narrow window the button goes below instead of squeezing the text. */
  flex: 1 1 10rem;
  flex-wrap: wrap;
  gap: 0 0.625rem;
}
</style>
