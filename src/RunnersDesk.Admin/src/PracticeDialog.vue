<script setup lang="ts">
/** Explains what happens to the practice event before it is created, begun again or deleted. */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { changePractice, type PracticeAction } from './practice'

/** Component props. */
const props = defineProps<{
  /** What the dialog is for. */
  action: PracticeAction
}>()
/** Sent when it is done, with the event to go on with; null after deleting. */
const emit = defineEmits<{ done: [eventId: string | null] }>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
/** Key of the text for what went wrong. */
const problem = ref('')
const busy = ref(false)

/** Opens the dialog. */
function open(): void {
  problem.value = ''
  dialog.value?.showModal()
}
defineExpose({ open })

/** Does what the dialog is for. */
async function confirm(): Promise<void> {
  busy.value = true
  problem.value = ''
  const outcome = await changePractice(props.action, t('practice.name'))
  busy.value = false
  if ('problem' in outcome) {
    problem.value = outcome.problem
    return
  }
  dialog.value?.close()
  emit('done', outcome.eventId)
}
</script>

<template>
  <dialog ref="dialog" :aria-labelledby="`practice-${action}`">
    <h2 :id="`practice-${action}`">{{ t(`practice.${action}.title`) }}</h2>
    <p v-if="problem" role="alert">{{ t(problem) }}</p>
    <p>{{ t(`practice.${action}.effect`) }}</p>
    <div class="form-actions">
      <button type="button" class="primary" :disabled="busy" @click="confirm">{{ t(`practice.${action}.confirm`) }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
</template>
