<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'

interface Status {
  product: string
  version: string
  settingsError: string | null
}

// The browser often opens before the server is ready, and the laptop can be away for a moment;
// keep asking until it answers.
const retryAfterMs = 2000

const status = ref<Status | null>(null)
const failed = ref(false)
let retry: ReturnType<typeof setTimeout> | undefined

async function loadStatus() {
  try {
    const response = await fetch('/api/status')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    status.value = (await response.json()) as Status
    failed.value = false
  } catch {
    failed.value = true
    retry = setTimeout(loadStatus, retryAfterMs)
  }
}

onMounted(loadStatus)
onUnmounted(() => clearTimeout(retry))
</script>

<template>
  <main>
    <h1>RunnersDesk Zeitnahme</h1>
    <p v-if="status">Version {{ status.version }}</p>
    <p v-else-if="failed">Keine Verbindung zum Laptop. Neuer Versuch läuft …</p>
    <p v-else>Verbinde mit dem Laptop …</p>
    <p v-if="status?.settingsError" role="alert">Fehler in den Einstellungen: {{ status.settingsError }}</p>
  </main>
</template>

<style scoped>
main {
  padding: 1rem;
}
</style>
