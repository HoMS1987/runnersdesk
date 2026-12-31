<script setup lang="ts">
/** A line about something that was taken over last, with a button that undoes it after a question. */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import { refusalOf } from './registrations'

const props = defineProps<{
  /** What it is, for example the name of the file. */
  name: string
  /** When that was and what it brought. */
  note: string
  /** Text of the button. */
  action: string
  /** The question. */
  question: string
  /** Text of the button that answers it with yes. */
  confirm: string
  /** Address the server deletes it at. */
  address: string
  /** Texts for the reasons the server can have to refuse it. */
  refusals: Record<string, string>
}>()
const emit = defineEmits<{
  /** It is undone. */
  undone: []
}>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const problem = ref('')
const busy = ref(false)
/** Asks before anything is undone. */
function ask(): void {
  problem.value = ''
  dialog.value?.showModal()
}

/** Undoes it after somebody has confirmed the question. */
async function undo(): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  try {
    const refusal = await refusalOf(await fetch(props.address, { method: 'DELETE' }))
    // Unknown: somebody else was faster, and it is undone as wanted.
    if (refusal && refusal !== 'Unknown') problem.value = props.refusals[refusal] ?? t('import.undo.failed')
    else {
      dialog.value?.close()
      emit('undone')
    }
  } catch {
    problem.value = t('import.undo.failed')
  }
  busy.value = false
}
</script>

<template>
  <div class="last">
    <AppIcon name="done" :size="18" />
    <span class="text"><strong>{{ name }}</strong> {{ note }}</span>
    <!-- More buttons for the same file. -->
    <slot />
    <button type="button" class="quiet" aria-haspopup="dialog" @click="ask">{{ action }}</button>

    <dialog ref="dialog" aria-labelledby="undo-title">
      <h2 id="undo-title">{{ question }}</h2>
      <p v-if="problem" role="alert">{{ problem }}</p>
      <!-- What will happen. -->
      <slot name="effects" />
      <div class="form-actions">
        <button type="button" class="primary" :disabled="busy" @click="undo">{{ confirm }}</button>
        <!-- Has the focus first, so that Enter by habit changes nothing. -->
        <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </dialog>
  </div>
</template>

<style scoped>
.last {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.25rem 0.75rem;
  margin-bottom: 1rem;
  padding: 0.375rem 0.875rem;
  border-radius: 8px;
  background: var(--surface);
}
.text {
  flex: 1 1 12rem;
  min-width: 0;
  overflow-wrap: anywhere;
}
</style>
