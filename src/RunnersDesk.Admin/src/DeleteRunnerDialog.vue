<script setup lang="ts">
/** Asks before the data of a person is deleted, because nothing brings it back (A-87, A-88). */
import { computed, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { isOver } from './events'
import type { RunnerView } from './runners'
import { useSession } from './session'

/** Component props. */
const props = defineProps<{
  /** The person. */
  runner: RunnerView
}>()

const { t } = useI18n()
const router = useRouter()
const { notice } = useSession()
const dialog = useTemplateRef('dialog')
const failed = ref(false)
const busy = ref(false)

const name = computed(() => `${props.runner.firstName} ${props.runner.lastName}`)
/** Events to come, or still without a time on their day, in which the person would stand without a name. Each of them once, also with two races. */
const upcoming = computed(() => {
  const open = props.runner.participations.filter((one) => !isOver(one.day) && one.timeMs === null)
  return [...new Set(open.map((one) => one.eventName))].join(', ')
})

/** Opens the dialog. */
function open(): void {
  failed.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

/** Deletes the person after somebody has confirmed the question. */
async function remove(): Promise<void> {
  const text = t('runners.delete.done', { name: name.value })
  busy.value = true
  failed.value = false
  try {
    const response = await fetch(`/api/runners/${props.runner.id}`, { method: 'DELETE' })
    // 404: somebody else was faster, and the person is gone as wanted.
    if (!response.ok && response.status !== 404) throw new Error(`HTTP ${response.status}`)
    dialog.value?.close()
    await router.push('/runners')
    notice.value = text
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="delete-runner-title">
    <h2 id="delete-runner-title">{{ t('runners.delete.title', { name }) }}</h2>
    <p v-if="failed" role="alert">{{ t('runners.delete.failed') }}</p>
    <p>{{ t('runners.delete.effect') }}</p>
    <p v-if="runner.participations.length">{{ t('runners.delete.results', runner.participations.length) }}</p>
    <p v-if="upcoming">{{ t('runners.delete.upcoming', { name, events: upcoming }) }}</p>
    <p class="note">{{ t('runners.delete.final') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" :disabled="busy" @click="remove">{{ t('runners.delete.confirm') }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
</template>
