<script setup lang="ts">
/** Asks before age classes of the club are deleted, because nothing brings them back. */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { ageClassesAddress, type AgeClassSet } from './ageClasses'

const emit = defineEmits<{ /** They are gone. */ deleted: [name: string] }>()
const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const set = ref<AgeClassSet | null>(null)
const failed = ref(false)
const busy = ref(false)

/**
 * Opens the question.
 * @param which The age classes it is about.
 */
function open(which: AgeClassSet): void {
  set.value = which
  failed.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

/** Deletes them after somebody has confirmed the question. */
async function remove(): Promise<void> {
  const { id, name } = set.value!
  busy.value = true
  failed.value = false
  try {
    const response = await fetch(`${ageClassesAddress}/${id}`, { method: 'DELETE' })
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
  <dialog ref="dialog" aria-labelledby="delete-classes-title">
    <h2 id="delete-classes-title">{{ t('certificates.delete.title', { name: set?.name }) }}</h2>
    <p v-if="failed" role="alert">{{ t('certificates.failed') }}</p>
    <p>{{ t('ageClasses.deleteEffect') }}</p>
    <p v-if="set?.usedBy.length">{{ t('ageClasses.deleteKeeps', { events: set.usedBy.map((use) => use.name).join(', ') }) }}</p>
    <p class="note">{{ t('certificates.delete.final') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" :disabled="busy" @click="remove">{{ t('certificates.delete.confirm') }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
</template>
