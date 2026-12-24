<script setup lang="ts">
/** The way out when the database is damaged and nobody can sign in: at the laptop itself a backup can be restored. */
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useWhen, type BackupOverview, type BackupView } from '../backups'
import EntryCard from '../EntryCard.vue'
import FileButton from '../FileButton.vue'
import { useRestore } from '../restore'
import { send, useSession } from '../session'

const { t } = useI18n()
const { session } = useSession()
// The page is on the same computer as the server, so both have the same clock.
const { when } = useWhen(ref(0))
const { restoring, refused, restore, restoreFile } = useRestore()

/** The newest first. */
const backups = ref<BackupView[]>([])
onMounted(async () => {
  if (!session.value?.canRestore) return
  try {
    const response = await fetch('/api/backups')
    if (response.ok) backups.value = ((await response.json()) as BackupOverview).backups
  } catch {
    // A file can still be chosen.
  }
})

const restoreBackup = (backup: BackupView, from: string) => restore(from, () => send('POST', '/api/backups/restore', { name: backup.name }))
</script>

<template>
  <EntryCard>
    <h1>{{ t('pages.damaged.title') }}</h1>
    <p class="lead">{{ t('damaged.lead') }}</p>
    <p class="muted">{{ t('damaged.phones') }}</p>
    <p v-if="!session?.canRestore" class="note">{{ t('damaged.elsewhere') }}</p>
    <template v-else>
      <p v-if="refused" role="alert">{{ refused }}</p>
      <h2>{{ t('damaged.choose') }}</h2>
      <ul v-if="backups.length">
        <li v-for="backup in backups" :key="backup.name">
          <span class="when">{{ when(backup.createdAt, 'seconds') }}</span>
          <button type="button" :disabled="restoring" :aria-label="t('backups.restoreOne', { when: when(backup.createdAt, 'seconds') })" @click="restoreBackup(backup, when(backup.createdAt))">
            {{ t('backups.restore') }}
          </button>
        </li>
      </ul>
      <div class="form-actions">
        <FileButton :disabled="restoring" @change="restoreFile">{{ t(restoring ? 'backups.restoring' : 'backups.fromFile') }}</FileButton>
      </div>
    </template>
  </EntryCard>
</template>

<style scoped>
ul {
  max-height: 20rem;
  margin: 0;
  padding: 0;
  overflow: auto;
  list-style: none;
}
li {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem;
  padding: 0.375rem 0;
  border-bottom: 1px solid var(--line);
}
.when::first-letter {
  text-transform: uppercase;
}
</style>
