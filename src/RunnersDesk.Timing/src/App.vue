<script setup lang="ts">
import { onMounted, ref } from 'vue'

interface Status {
  product: string
  version: string
  settingsError: string | null
}

const status = ref<Status | null>(null)
const failed = ref(false)

onMounted(async () => {
  try {
    const response = await fetch('/api/status')
    status.value = (await response.json()) as Status
  } catch {
    failed.value = true
  }
})
</script>

<template>
  <main>
    <h1>RunnersDesk Zeitnahme</h1>
    <p v-if="status">Version {{ status.version }}</p>
    <p v-else-if="failed">Keine Verbindung zum Laptop.</p>
    <p v-if="status?.settingsError" role="alert">Fehler in den Einstellungen: {{ status.settingsError }}</p>
  </main>
</template>

<style scoped>
main {
  padding: 1rem;
}
</style>
