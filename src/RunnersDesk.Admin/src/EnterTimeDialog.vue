<script setup lang="ts">
/** Takes a time somebody types for a runner without one, for example from the notes at the finish line. */
import { nextTick, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { send } from './session'

const props = defineProps<{
  /** The event. */
  eventId: string
}>()
const emit = defineEmits<{
  /** The time is stored. */
  stored: [name: string]
}>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const field = useTemplateRef('field')
const person = ref({ id: '', name: '' })
const time = ref('')
/** The server could not read what was typed. */
const invalid = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')
const busy = ref(false)

/**
 * Opens the dialog.
 * @param id The registration.
 * @param name The runner, as the title shows it.
 */
function open(id: string, name: string): void {
  person.value = { id, name }
  time.value = ''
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
    const response = await send('PUT', `/api/events/${props.eventId}/cases/${person.value.id}/time`, { time: time.value })
    if (response.ok) {
      dialog.value?.close()
      emit('stored', person.value.name)
    } else if (response.status === 422) {
      invalid.value = true
      await nextTick()
      field.value?.focus()
    } else if (response.status === 409) {
      const { reason } = (await response.json()) as { reason: string }
      problem.value = reason === 'HasTime' ? 'openCases.hasTime' : 'openCases.closed'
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
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t('prepare.save') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>
