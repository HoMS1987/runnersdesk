<script setup lang="ts">
/** Creates a design for certificates: with a file of the club as background, or on white paper. */
import { computed, nextTick, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { storeBackground } from './background'
import { designsAddress, maxNameLength, pageFormats, pageLimits, type PageFormat } from './certificates'
import FileButton from './FileButton.vue'
import NumberField from './NumberField.vue'
import { send } from './session'

const emit = defineEmits<{ /** The design is there. */ created: [id: string] }>()
const { t, locale } = useI18n()
const dialog = useTemplateRef('dialog')
const nameField = useTemplateRef('nameField')

/** Which fields a design starts with, as the server names them (CertificateDesignEndpoints.cs). */
const starts = ['Results', 'TakingPart', 'Empty'] as const
/** What is chosen when the dialog opens. */
const initial = () => ({
  name: '',
  paper: 'file' as 'file' | 'white',
  file: null as File | null,
  format: 'A4Portrait' as PageFormat | 'Own',
  width: 210,
  height: 297,
  start: 'Results' as (typeof starts)[number],
})
const choice = reactive(initial())
/** Texts for what is wrong; empty if nothing is. */
const nameProblem = ref('')
const fileProblem = ref('')
const failed = ref(false)
const busy = ref(false)
/** Size of the page. With a file it follows from the file, and A4 only counts for a moment. */
const page = computed(() => {
  if (choice.paper === 'file') return pageFormats.A4Portrait
  return choice.format === 'Own' ? ([choice.width, choice.height] as const) : pageFormats[choice.format]
})

/** Opens the dialog with empty fields. */
function open(): void {
  Object.assign(choice, initial())
  nameProblem.value = fileProblem.value = ''
  failed.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

/** Keeps the chosen file until the design is created. */
function chooseFile(event: Event): void {
  const field = event.target as HTMLInputElement
  choice.file = field.files?.[0] ?? choice.file
  // Otherwise nothing would happen when somebody chooses the same file again, for example after changing it.
  field.value = ''
  fileProblem.value = ''
}

/** Creates the design and stores the background. */
async function create(): Promise<void> {
  if (busy.value) return
  failed.value = false
  nameProblem.value = choice.name.trim() ? '' : t('certificates.nameMissing')
  fileProblem.value = choice.paper === 'file' && !choice.file ? t('certificates.fileMissing') : ''
  if (nameProblem.value) {
    // The hint appears in the page only after Vue has drawn it again, and a screen reader reads it out together with the field.
    await nextTick()
    nameField.value?.focus()
  }
  if (nameProblem.value || fileProblem.value) return

  busy.value = true
  try {
    const [pageWidth, pageHeight] = page.value
    const response = await send('POST', designsAddress, { name: choice.name.trim(), start: choice.start, pageWidth, pageHeight, language: locale.value })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const { id } = (await response.json()) as { id: string }
    const problem = choice.paper === 'file' ? await storeBackground(id, choice.file!) : null
    if (problem) {
      fileProblem.value = t(`certificates.problems.${problem}`)
      // Without its background it is not what was wanted. If even this fails, the list shows it, and it can be deleted there.
      await fetch(`${designsAddress}/${id}`, { method: 'DELETE' })
    } else {
      dialog.value?.close()
      emit('created', id)
    }
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="new-design-title">
    <h2 id="new-design-title">{{ t('certificates.new') }}</h2>
    <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
    <form class="stacked" novalidate autocomplete="off" @submit.prevent="create">
      <p v-if="failed" role="alert">{{ t('certificates.failed') }}</p>
      <label for="design-name">{{ t('certificates.name') }}</label>
      <input
        id="design-name"
        ref="nameField"
        v-model="choice.name"
        type="text"
        autofocus
        :maxlength="maxNameLength"
        :aria-invalid="nameProblem !== ''"
        aria-describedby="design-name-hint"
      />
      <p id="design-name-hint" class="hint" :class="{ invalid: nameProblem }">{{ nameProblem || t('certificates.nameHint') }}</p>

      <label for="design-paper">{{ t('certificates.background') }}</label>
      <select id="design-paper" v-model="choice.paper">
        <option value="file">{{ t('certificates.ownFile') }}</option>
        <option value="white">{{ t('certificates.whitePaper') }}</option>
      </select>
      <template v-if="choice.paper === 'file'">
        <div class="line">
          <FileButton accept=".pdf,image/*" :disabled="busy" @change="chooseFile">{{ t(choice.file ? 'certificates.otherFile' : 'certificates.chooseFile') }}</FileButton>
          <span class="file">{{ choice.file?.name }}</span>
        </div>
        <p v-if="fileProblem" class="hint invalid" role="alert">{{ fileProblem }}</p>
        <p class="hint">{{ t('certificates.fileHint') }}</p>
      </template>
      <template v-else>
        <label for="design-format">{{ t('certificates.format') }}</label>
        <select id="design-format" v-model="choice.format">
          <option v-for="(_, format) in pageFormats" :key="format" :value="format">{{ t(`certificates.formats.${format}`) }}</option>
          <option value="Own">{{ t('certificates.formats.Own') }}</option>
        </select>
        <div v-if="choice.format === 'Own'" class="line sides">
          <NumberField v-model="choice.width" :label="t('certificates.width')" v-bind="pageLimits" />
          <NumberField v-model="choice.height" :label="t('certificates.height')" v-bind="pageLimits" />
        </div>
      </template>

      <label for="design-start">{{ t('certificates.firstFields') }}</label>
      <select id="design-start" v-model="choice.start">
        <option v-for="start in starts" :key="start" :value="start">{{ t(`certificates.starts.${start}`) }}</option>
      </select>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t(busy ? 'certificates.creating' : 'certificates.create') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>

<style scoped>
.line {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem;
  margin-top: 0.75rem;
}
.sides > * {
  flex: 1 1 8rem;
}
.file {
  min-width: 0;
  overflow-wrap: anywhere;
}
</style>
