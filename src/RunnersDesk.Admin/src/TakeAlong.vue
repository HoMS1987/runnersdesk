<script setup lang="ts">
/** Hands out all data of a server with PostgreSQL as one file, for moving to a laptop or another server (ADR 0053). */
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import { saveFile } from './results'
import StatusMessage from './StatusMessage.vue'

const { t } = useI18n()
const busy = ref(false)
const failed = ref(false)
const message = ref('')

/** The name the server gives the file, which says from when it is. */
function nameOf(response: Response): string {
  const header = response.headers.get('Content-Disposition') ?? ''
  return /filename="?([^";]+)/.exec(header)?.[1] ?? 'runnersdesk.db.gz'
}

/** Gets the file and saves it. A plain link could neither say that it takes a while nor that it failed. */
async function download(): Promise<void> {
  if (busy.value) return
  busy.value = true
  failed.value = false
  message.value = ''
  try {
    const response = await fetch('/api/backups/export')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const file = nameOf(response)
    saveFile(await response.blob(), file)
    message.value = t('results.saved', { file })
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <h2>{{ t('backups.takeAlong.heading') }}</h2>
  <p>{{ t('backups.takeAlong.content') }}</p>
  <p v-if="failed" role="alert">{{ t('backups.takeAlong.failed') }}</p>
  <button type="button" class="primary" :disabled="busy" @click="download">
    <AppIcon name="download" :size="18" />{{ t(busy ? 'backups.takeAlong.busy' : 'backups.takeAlong.action') }}
  </button>
  <h2>{{ t('backups.takeAlong.know') }}</h2>
  <ul>
    <li>{{ t('backups.takeAlong.readable') }}</li>
    <li>{{ t('backups.takeAlong.users') }}</li>
    <li>{{ t('backups.takeAlong.later') }}</li>
  </ul>
  <StatusMessage v-model="message" />
</template>

<style scoped>
button {
  display: inline-flex;
  align-items: center;
  gap: 0.375rem;
}
h2:not(:first-child) {
  margin-top: 1.75rem;
}
ul {
  display: flex;
  flex-direction: column;
  gap: 0.375rem;
  /* The message at the bottom of the window must not cover the last line. */
  margin: 0 0 4rem;
  padding-left: 1.25rem;
}
</style>
