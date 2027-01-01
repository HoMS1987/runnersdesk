<script setup lang="ts">
/** Asks before a design is deleted, because nothing brings it back. */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { designsAddress, type DesignSummary } from './certificates'

const emit = defineEmits<{ /** It is gone. */ deleted: [name: string] }>()
const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const design = ref<DesignSummary | null>(null)
const failed = ref(false)
const busy = ref(false)

/**
 * Opens the question.
 * @param which The design it is about.
 */
function open(which: DesignSummary): void {
  design.value = which
  failed.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

/** Deletes the design after somebody has confirmed the question. */
async function remove(): Promise<void> {
  const { id, name } = design.value!
  busy.value = true
  failed.value = false
  try {
    const response = await fetch(`${designsAddress}/${id}`, { method: 'DELETE' })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    dialog.value?.close()
    emit('deleted', name)
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="delete-design-title">
    <h2 id="delete-design-title">{{ t('certificates.delete.title', { name: design?.name }) }}</h2>
    <p v-if="failed" role="alert">{{ t('certificates.failed') }}</p>
    <p>{{ t('certificates.delete.effect') }}</p>
    <p class="note">{{ t('certificates.delete.final') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" :disabled="busy" @click="remove">{{ t('certificates.delete.confirm') }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
</template>
