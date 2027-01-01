<script setup lang="ts">
/** Takes a time somebody types for a runner, for example from the notes at the finish line, and puts such a time right later. */
import { nextTick, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Case } from './openCases'
import { send } from './session'
import { timeText } from './timeFile'

const props = defineProps<{
  /** The event. */
  eventId: string
}>()
const emit = defineEmits<{
  /** The time is stored, or taken away. */
  stored: [name: string, removed: boolean]
  /** The server knows more than this page. */
  outdated: []
}>()

const { t, locale } = useI18n()
const dialog = useTemplateRef('dialog')
const field = useTemplateRef('field')
const person = ref({ id: '', name: '' })
/** The typed time that is put right, in milliseconds; null if there was none. */
const known = ref<number | null>(null)
const time = ref('')
/** The server could not read what was typed. */
const invalid = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')
const busy = ref(false)

/**
 * Opens the dialog.
 * @param one The registration.
 * @param name The runner, as the title shows it.
 */
function open(one: Case, name: string): void {
  person.value = { id: one.id, name }
  known.value = one.timeMs
  time.value = one.timeMs === null ? '' : timeText(one.timeMs, locale.value)
  invalid.value = false
  problem.value = ''
  dialog.value?.showModal()
}
defineExpose({ open })

/** Sends the time. Only the server knows how it reads one, so nothing is checked here. */
async function save(): Promise<void> {
  if (busy.value) return
  busy.value = true
  invalid.value = false
  problem.value = ''
  try {
    // With the time this page has shown, so that a change at another computer is not lost.
    const body = { time: time.value, knownMs: known.value }
    const response = await send('PUT', `/api/events/${props.eventId}/cases/${person.value.id}/time`, body)
    if (response.ok) {
      dialog.value?.close()
      emit('stored', person.value.name, !time.value.trim())
    } else if (response.status === 422) {
      invalid.value = true
      await nextTick()
      field.value?.focus()
    } else if (response.status === 409) {
      const { reason } = (await response.json()) as { reason: string }
      if (reason === 'HasTime') problem.value = 'openCases.hasTime'
      else problem.value = reason === 'Closed' ? 'openCases.closed' : 'openCases.timeChanged'
      emit('outdated')
    } else throw new Error(`HTTP ${response.status}`)
  } catch {
    problem.value = 'openCases.saveFailed'
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="time-title">
    <h2 id="time-title">{{ t('openCases.timeOf', { name: person.name }) }}</h2>
    <form class="stacked" novalidate @submit.prevent="save">
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <label for="typed-time">{{ t('openCases.time') }}</label>
      <input
        id="typed-time"
        ref="field"
        v-model="time"
        type="text"
        autocomplete="off"
        autofocus
        :aria-invalid="invalid"
        aria-describedby="typed-time-hint"
      />
      <p id="typed-time-hint" class="hint" :class="{ invalid }">{{ t(invalid ? 'openCases.timeInvalid' : 'openCases.timeHint') }}</p>
      <p v-if="known !== null" class="hint">{{ t('openCases.takeAway') }}</p>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t('prepare.save') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>
