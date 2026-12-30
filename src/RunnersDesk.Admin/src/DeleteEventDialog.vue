<script setup lang="ts">
/** Asks before an event is deleted, because nothing brings it back. */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { refusedBecause, useEvent, type EventView } from './events'
import { useSession } from './session'

/** Component props. */
const props = defineProps<{
  /** The event, without registrations. */
  event: EventView
}>()

const { t } = useI18n()
const router = useRouter()
const { notice } = useSession()
const { reload } = useEvent()
const dialog = useTemplateRef('dialog')
/** Key of the text for what went wrong. */
const problem = ref('')
/** The server knows more than this page, for example a new registration. */
const outdated = ref(false)
const busy = ref(false)

/** Opens the dialog. */
function open(): void {
  problem.value = ''
  outdated.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

async function remove(): Promise<void> {
  const { id, name } = props.event
  busy.value = true
  problem.value = ''
  try {
    const response = await fetch(`/api/events/${id}`, { method: 'DELETE' })
    const reason = await refusedBecause(response)
    if (reason) {
      outdated.value = true
      problem.value = `prepare.delete.refused.${reason}`
    } else if (response.ok || response.status === 404) {
      // 404: somebody else was faster, and the event is gone as wanted.
      notice.value = t('prepare.delete.done', { name })
      dialog.value?.close()
      await router.push('/events')
    } else throw new Error(`HTTP ${response.status}`)
  } catch {
    problem.value = 'prepare.delete.failed'
  }
  busy.value = false
}

/** Only now, because the page takes this dialog away once the event cannot be deleted any more. */
function onClosed(): void {
  if (outdated.value) void reload()
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="delete-title" @close="onClosed">
    <h2 id="delete-title">{{ t('prepare.delete.title', { name: event.name }) }}</h2>
    <p v-if="problem" role="alert">{{ t(problem) }}</p>
    <p>{{ t('prepare.delete.effect') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" :disabled="busy || outdated" @click="remove">{{ t('prepare.delete.confirm') }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
</template>
