<script setup lang="ts">
/** The two ways to get times while practising: let the server fill them in, or read a file as after a real race. */
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { saveFile } from './results'
import { send } from './session'

/** Sent once everybody has an invented time. */
const emit = defineEmits<{ filled: [] }>()

const { t, locale } = useI18n()
/** Key of the text for what went wrong. */
const problem = ref('')
const busy = ref(false)

/** Gives the people invented times. */
async function fill(): Promise<void> {
  busy.value = true
  problem.value = ''
  try {
    const response = await send('POST', '/api/practice/times', { fileName: t('practice.times.fileName') })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    emit('filled')
  } catch {
    problem.value = 'practice.times.failed'
  }
  busy.value = false
}

/** Saves the same times as a file, for practising how to read one. */
async function download(): Promise<void> {
  problem.value = ''
  try {
    const response = await fetch(`/api/practice/times.csv?language=${locale.value}`)
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    saveFile(await response.blob(), t('practice.times.fileName'))
  } catch {
    problem.value = 'practice.times.downloadFailed'
  }
}
</script>

<template>
  <p v-if="problem" role="alert" class="problem">{{ t(problem) }}</p>
  <button type="button" @click="download">{{ t('practice.times.download') }}</button>
  <button type="button" class="primary" :disabled="busy" @click="fill">{{ t('practice.times.fill') }}</button>
</template>

<style scoped>
/* On a line of its own above the buttons. */
.problem {
  flex-basis: 100%;
  margin: 0;
}
</style>
