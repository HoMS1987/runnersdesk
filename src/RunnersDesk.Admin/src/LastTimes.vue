<script setup lang="ts">
/** Says in the overview of an event which file with times was taken over last, and undoes it. */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useWhen } from './backups'
import { useLastFile } from './undo'
import UndoFile from './UndoFile.vue'

/** Answer of GET …/times/last. */
interface LastTimeFile {
  id: string
  fileName: string
  /** Milliseconds since 1970. */
  importedAt: number
  /** Times that would be removed. */
  added: number
  /** Times that would get their former value back. */
  replaced: number
}

const props = defineProps<{
  /** The event. */
  eventId: string
  /** Changes whenever the registrations are loaded anew, because the numbers here change with them. */
  version: unknown
}>()
const emit = defineEmits<{
  /** The file is undone. */
  undone: [file: { id: string; fileName: string }]
}>()

const { t, n } = useI18n()
const { when } = useWhen()
/** The file that can be undone; null if there is none. */
const last = useLastFile<LastTimeFile>(() => `/api/events/${props.eventId}/times/last`, () => props.version)

/** When it was taken over and how many times came from it, as "eingelesen heute, 14:07: 183 Zeiten". */
const note = computed(() => {
  if (!last.value) return ''
  const times = last.value.added + last.value.replaced
  return t('import.last', { when: when(last.value.importedAt), content: t('times.undo.content', { count: n(times) }, times) })
})
/** Texts for the reasons the server can have to refuse it. */
const refusals = computed(() => ({
  Closed: t('import.undo.refused.Closed'),
  ChangedMeanwhile: t('times.undo.laterFile'),
}))
</script>

<template>
  <UndoFile
    v-if="last"
    :name="last.fileName"
    :note="note"
    :action="t('import.undo.open')"
    :question="t('import.undo.title')"
    :confirm="t('import.undo.confirm')"
    :address="`/api/events/${eventId}/times/${last.id}`"
    :refusals="refusals"
    @undone="emit('undone', last)"
  >
    <template #effects>
      <p v-if="last.added">{{ t('times.undo.added', { count: n(last.added), file: last.fileName }, last.added) }}</p>
      <p v-if="last.replaced">{{ t('times.undo.replaced', { count: n(last.replaced) }, last.replaced) }}</p>
      <p>{{ t('times.undo.again') }}</p>
    </template>
  </UndoFile>
</template>
