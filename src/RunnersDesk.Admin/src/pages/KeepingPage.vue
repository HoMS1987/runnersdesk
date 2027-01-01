<script setup lang="ts">
/** After how many years without a race the club is asked whether the data of runners can be deleted (ADR 0019). */
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { loadKeeping, type Keeping } from '../runners'
import { send } from '../session'
import StatusMessage from '../StatusMessage.vue'

const { t } = useI18n()

/** Null until the server has answered. */
const keeping = ref<Keeping | null>(null)
/** Key of the text for what went wrong. */
const problem = ref<'' | 'loadFailed' | 'saveFailed'>('')
const message = ref('')
/** Every number of years that can be chosen. */
const choices = computed(() => {
  if (!keeping.value) return []
  const { fewestYears, mostYears } = keeping.value
  return Array.from({ length: mostYears - fewestYears + 1 }, (_, i) => fewestYears + i)
})

/** Loads the current number. */
async function load(): Promise<void> {
  problem.value = ''
  try {
    keeping.value = await loadKeeping()
  } catch {
    problem.value = 'loadFailed'
  }
}
onMounted(load)

/** Saves the chosen number. If that fails, the message redraws the page, and the field shows again what really counts. */
async function save(event: Event): Promise<void> {
  const years = Number((event.target as HTMLSelectElement).value)
  message.value = problem.value = ''
  try {
    const response = await send('PUT', '/api/runners/keeping', { years })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    keeping.value = { ...keeping.value!, years }
    message.value = t('keeping.saved')
  } catch {
    problem.value = 'saveFailed'
  }
}
</script>

<template>
  <h1>{{ t('pages.keeping.title') }}</h1>
  <p class="muted lead">{{ t('keeping.lead') }}</p>
  <p v-if="problem" role="alert">{{ t(`retention.${problem}`) }}</p>
  <button v-if="problem === 'loadFailed'" type="button" @click="load">{{ t('retention.retry') }}</button>
  <div v-if="keeping" class="rows">
    <div>
      <label for="keeping-years"><strong>{{ t('keeping.label') }}</strong></label>
      <select id="keeping-years" aria-describedby="keeping-hint" :value="keeping.years" @change="save">
        <option v-for="years in choices" :key="years" :value="years">{{ t('keeping.years', years) }}</option>
      </select>
      <span id="keeping-hint" class="hint">{{ t('keeping.hint') }}</span>
    </div>
  </div>
  <StatusMessage v-model="message" />
</template>

<style scoped>
select {
  width: 9rem;
}
</style>
