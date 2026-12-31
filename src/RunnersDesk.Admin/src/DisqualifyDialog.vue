<script setup lang="ts">
/** Takes somebody with a time out of the scoring. It can be changed again where the open cases are decided. */
import { computed, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { longestReason } from './openCases'
import type { Result } from './results'
import { send } from './session'
import { nameOfRunner } from './timeFile'

const props = defineProps<{
  /** The event. */
  eventId: string
  /** Name of the race. */
  race: string
  /** Those who can be chosen. */
  runners: readonly Result[]
}>()
const emit = defineEmits<{
  /** It is stored. */
  stored: [name: string]
  /** It is not, because something has changed since the page was loaded. */
  outdated: []
}>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const field = useTemplateRef('field')
/** The registration; empty as long as nobody is chosen. */
const id = ref('')
const reason = ref('')
/** Somebody tried to go on without choosing. */
const checked = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')
const busy = ref(false)

const nameOf = (runner: Result) => nameOfRunner(runner) || t('registrations.deletedPerson')
/** By start number, because typing one then finds the person in the open list. */
const sorted = computed(() => [...props.runners].sort((a, b) => (a.number ?? Infinity) - (b.number ?? Infinity)))
const chosen = computed(() => props.runners.find((runner) => runner.id === id.value))

/** Opens the dialog with nobody chosen. */
function open(): void {
  id.value = ''
  reason.value = ''
  checked.value = false
  problem.value = ''
  dialog.value?.showModal()
}
defineExpose({ open })

/** Stores it. */
async function save(): Promise<void> {
  if (busy.value) return
  checked.value = true
  if (!chosen.value) {
    field.value?.focus()
    return
  }
  const name = nameOf(chosen.value)
  // About a deleted person nothing new is written down.
  const why = chosen.value.lastName === null ? '' : reason.value.trim()
  busy.value = true
  problem.value = ''
  try {
    const response = await send('PUT', `/api/events/${props.eventId}/cases/${id.value}/status`, { status: 'Disqualified', reason: why || null })
    if (response.status === 409 || response.status === 404) {
      const closed = response.status === 409 && ((await response.json()) as { reason: string }).reason === 'Closed'
      problem.value = closed ? 'openCases.closed' : 'openCases.changedMeanwhile'
      emit('outdated')
    } else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      dialog.value?.close()
      emit('stored', name)
    }
  } catch {
    problem.value = 'openCases.saveFailed'
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="disqualify-title">
    <h2 id="disqualify-title">{{ t('results.disqualifyIn', { race }) }}</h2>
    <form class="stacked" novalidate @submit.prevent="save">
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <p>{{ t('results.disqualifyHint') }}</p>
      <label for="disqualify-who">{{ t('results.who') }}</label>
      <select
        id="disqualify-who"
        ref="field"
        v-model="id"
        autofocus
        :aria-invalid="checked && !chosen"
        :aria-describedby="checked && !chosen ? 'disqualify-who-hint' : undefined"
      >
        <option value="">{{ t('results.choose') }}</option>
        <option v-for="runner in sorted" :key="runner.id" :value="runner.id">
          {{ t('results.runner', { name: nameOf(runner), number: runner.number ?? '–' }) }}
        </option>
      </select>
      <p v-if="checked && !chosen" id="disqualify-who-hint" class="hint invalid">{{ t('results.whoMissing') }}</p>
      <template v-if="!chosen || chosen.lastName !== null">
        <label for="disqualify-reason">{{ t('openCases.reason') }}</label>
        <input id="disqualify-reason" v-model="reason" type="text" autocomplete="off" :maxlength="longestReason" />
      </template>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t('results.disqualify') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>
