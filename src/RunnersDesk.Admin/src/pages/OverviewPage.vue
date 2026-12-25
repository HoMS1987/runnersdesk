<script setup lang="ts">
/** The start page: what is still to do, each with the way there. */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from '../AppIcon.vue'
import { useBackups, useWhen } from '../backups'
import { useSession } from '../session'
import { useTiming } from '../timing'

const { t } = useI18n()
const { overview: timing } = useTiming()
const { overview: backups, loadFailed: backupsUnknown } = useBackups()
const { when } = useWhen()
const { can } = useSession()

/** What is to do, the most urgent first. */
const tasks = computed(() => {
  const found = []
  // Only for people who can do something about it.
  const mine = can('ManageBackups') ? backups.value : null
  if (mine?.failed) found.push({ key: 'backupFailed', to: '/settings/backup' })
  // Without a device no times can arrive.
  if (timing.value && !timing.value.devices.some((device) => device.connected)) found.push({ key: 'noDevice', to: '/timing' })
  if (mine?.copyDue) found.push({ key: mine.copiedAt ? 'copyOld' : 'copyMissing', to: '/settings/backup' })
  return found
})

/** "Nothing to do" is only true once everything has been answered. */
const known = computed(() => timing.value && (backups.value || !can('ManageBackups')))
/** Nobody knows whether the data are backed up. */
const unknown = computed(() => can('ManageBackups') && !backups.value && backupsUnknown.value)
</script>

<template>
  <h1>{{ t('pages.overview.title') }}</h1>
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
  flex: 1;
  flex-wrap: wrap;
  gap: 0 0.625rem;
}
</style>
