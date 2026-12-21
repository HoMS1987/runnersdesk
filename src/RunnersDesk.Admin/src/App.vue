<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'
import TimingLive from './TimingLive.vue'

/** Answer of GET /api/status (see Program.cs on the server). */
interface Status {
  product: string
  /** Version without the commit suffix (ADR 0023). */
  version: string
  /** Message when runnersdesk.toml is invalid while the server runs on the last valid values (ADR 0024); else null. */
  settingsError: string | null
}

// The browser often opens before the server is ready, and the server can be away for a moment;
// keep asking until it answers.
const retryAfterMs = 2000

/** Last answer of the server; null until the first one arrives. */
const status = ref<Status | null>(null)
/** True after a failed request, so the page can say that it is retrying instead of just "connecting". */
const failed = ref(false)
/** Pending retry timer, kept so it can be cancelled when the page goes away. */
let retry: ReturnType<typeof setTimeout> | undefined

/** Asks the server for its status and schedules another attempt if that fails. */
async function loadStatus() {
  try {
    const response = await fetch('/api/status')
    // fetch only rejects on network errors; an error status such as 503 must retry as well.
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    status.value = (await response.json()) as Status
    failed.value = false
  } catch {
    failed.value = true
    retry = setTimeout(loadStatus, retryAfterMs)
  }
}

onMounted(loadStatus)
// Without this a closed page would keep polling.
onUnmounted(() => clearTimeout(retry))
</script>

<template>
  <main>
    <h1>RunnersDesk</h1>
    <p v-if="status">Version {{ status.version }}</p>
    <p v-else-if="failed">Keine Verbindung zum Server. Neuer Versuch läuft …</p>
    <p v-else>Verbinde mit dem Server …</p>
    <p v-if="status?.settingsError" role="alert">Fehler in den Einstellungen: {{ status.settingsError }}</p>
  </main>
  <!-- Raw live list of timing events below the status page (Spec 6.4) -->
  <TimingLive />
</template>

<style scoped>
main {
  padding: 1rem;
}
</style>
