<script setup lang="ts">
/** The frame for the choices of a PDF or an Excel file: creates it, saves it and says what went wrong. The choices are in the slot. */
import { nextTick, ref, useId, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import { saveCreated } from './results'
import { useSession } from './session'

const { type = 'pdf', file, address, hint = '', nobody = 'results.nobody' } = defineProps<{
  /** What kind of file it is, which is also the ending of its name. */
  type?: 'pdf' | 'xlsx'
  /** Heading. */
  title: string
  /** Name of the file without its ending. Among the downloads there can be the same one of last year, so it says which one this is. */
  file: string
  /** Where the server creates the file, with all choices. */
  address: string
  /** Something to know before; empty for nothing. */
  hint?: string
  /** Key of the text if nobody would be in the file. */
  nobody?: string
}>()

const emit = defineEmits<{ /** The file is there. */ created: [] }>()
const { t } = useI18n()
const { notice } = useSession()
const dialog = useTemplateRef('dialog')
/** Id of the heading. A page can have several of these dialogs, and each needs a name of its own. */
const titleId = useId()
/** Whether the choices are there. While the dialog is closed, a preview in them would be a second table on the page. */
const isOpen = ref(false)
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')

/** Opens the dialog. The choices stay as they were, because the next race usually gets the same. */
async function open(): Promise<void> {
  problem.value = ''
  isOpen.value = true
  // The browser gives the focus to the first choice, so it has to be there before.
  await nextTick()
  dialog.value?.showModal()
}
defineExpose({ open })

/** Creates the file. Many certificates take a few seconds. */
async function create(): Promise<void> {
  if (busy.value) return
  busy.value = true
  const fileName = `${file}.${type}`
  const wrong = await saveCreated(address, fileName)
  busy.value = false
  if (wrong === 'nobody') problem.value = nobody
  else if (wrong === 'failed') problem.value = type === 'pdf' ? 'results.failed' : 'excel.failed'
  else problem.value = ''
  if (problem.value) return
  emit('created')
  dialog.value?.close()
  notice.value = t('results.saved', { file: fileName })
}
</script>

<template>
  <dialog ref="dialog" @close="isOpen = false" :aria-labelledby="titleId">
    <h2 :id="titleId">{{ title }}</h2>
    <form class="stacked" @submit.prevent="create">
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <p v-if="hint" class="note">{{ hint }}</p>
      <slot v-if="isOpen" />
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">
          <AppIcon name="download" :size="18" />{{ t(type === 'pdf' ? (busy ? 'results.creating' : 'results.create') : busy ? 'excel.creating' : 'excel.create') }}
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
