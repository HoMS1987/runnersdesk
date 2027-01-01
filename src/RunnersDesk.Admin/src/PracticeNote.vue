<script setup lang="ts">
/** Stands above every page of the practice event, so that nobody takes it for a real one. */
import { useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import PracticeDialog from './PracticeDialog.vue'
import { useSession } from './session'

const { t } = useI18n()
const router = useRouter()
const { can, notice } = useSession()
const restartDialog = useTemplateRef('restartDialog')
const deleteDialog = useTemplateRef('deleteDialog')

/** Opens the new practice event, which has another address than the one before. */
async function restarted(eventId: string | null): Promise<void> {
  await router.push(`/events/${eventId}`)
  notice.value = t('practice.restart.done')
}

/** Leaves the event that is gone. */
async function deleted(): Promise<void> {
  await router.push('/events')
  notice.value = t('practice.delete.done')
}
</script>

<template>
  <div class="note practice" role="group" :aria-label="t('practice.label')">
    <p><strong>{{ t('practice.label') }}.</strong> {{ t('practice.invented') }}</p>
    <template v-if="can('ManageEvents')">
      <button type="button" aria-haspopup="dialog" @click="restartDialog?.open()">{{ t('practice.restart.open') }}</button>
      <button type="button" aria-haspopup="dialog" @click="deleteDialog?.open()">{{ t('practice.delete.open') }}</button>
      <PracticeDialog ref="restartDialog" action="restart" @done="restarted" />
      <PracticeDialog ref="deleteDialog" action="delete" @done="deleted" />
    </template>
  </div>
</template>

<style scoped>
.practice {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 0.75rem;
}
.practice > p {
  flex: 1 1 14rem;
  margin: 0;
}
</style>
