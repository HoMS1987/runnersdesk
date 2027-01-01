<script setup lang="ts">
/** The frame for the choices of a PDF: creates it, saves it and says what went wrong. The choices are in the slot. */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import { savePdf } from './results'
import { useSession } from './session'

const props = defineProps<{
  /** Heading. */
  title: string
  /** Name of the file without its ending. Among the downloads there can be the same one of last year, so it says which one this is. */
  file: string
  /** Where the server creates the PDF, with all choices. */
  address: string
  /** Something to know before; empty for nothing. */
  hint: string
}>()

const emit = defineEmits<{ /** The PDF is there. */ created: [] }>()
const { t } = useI18n()
const { notice } = useSession()
const dialog = useTemplateRef('dialog')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')

/** Opens the dialog. The choices stay as they were, because the next race usually gets the same. */
function open(): void {
  problem.value = ''
  dialog.value?.showModal()
}
defineExpose({ open })

/** Creates the PDF. Many certificates take a few seconds. */
async function create(): Promise<void> {
  if (busy.value) return
  busy.value = true
  const file = `${props.file}.pdf`
  problem.value = await savePdf(props.address, file)
  busy.value = false
  if (problem.value) return
  emit('created')
  dialog.value?.close()
  notice.value = t('results.saved', { file })
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="pdf-title">
    <h2 id="pdf-title">{{ title }}</h2>
    <form class="stacked" @submit.prevent="create">
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <p v-if="hint" class="note">{{ hint }}</p>
      <slot />
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">
          <AppIcon name="download" :size="18" />{{ t(busy ? 'results.creating' : 'results.create') }}
        </button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>

<style scoped>
.form-actions .primary {
  display: inline-flex;
  align-items: center;
  gap: 0.375rem;
}
</style>
