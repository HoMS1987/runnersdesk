<script setup lang="ts">
/** Says above the list which file was taken over last, or that start numbers were given out, and undoes it as long as there are no times. */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useWhen } from './backups'
import LeftOutRows from './LeftOutRows.vue'
import { keepLeftOut, keptLeftOut } from './registrationFile'
import { useSession } from './session'
import { useLastFile } from './undo'
import UndoFile from './UndoFile.vue'

/** Answer of GET …/imports/last. */
interface Import {
  id: string
  /** Null if start numbers were given out without a file. */
  fileName: string | null
  /** Milliseconds since 1970. */
  importedAt: number
  /** Registrations that came from it and are still there. */
  entries: number
  /** Start numbers it added to registrations that were there before. */
  numbers: number
}

const props = defineProps<{
  /** The event. */
  eventId: string
  /** Changes whenever the list is loaded anew, because the numbers here change with it. */
  version: unknown
}>()
const emit = defineEmits<{
  /** The file is undone, with the message about it. */
  undone: [message: string]
}>()

const { t, n, locale } = useI18n()
const { when } = useWhen()
const { session } = useSession()
/** The file that can be undone; null if there is none. */
const last = useLastFile<Import>(() => `/api/events/${props.eventId}/imports/last`, () => props.version)
/** The rows that were not taken over, as long as this window remembers them. */
const leftOut = computed(() => {
  const { value: shown } = last
  const kept = keptLeftOut(props.eventId, session.value?.user ?? null)
  // They stay while start numbers are given out, but beside another file they would seem to come from that one.
  return shown && (shown.fileName === null || shown.id === kept?.importId) ? kept : null
})

/** What came from the file, as "183 Meldungen und 5 Startnummern". */
const content = computed(() => {
  if (!last.value) return ''
  const { entries, numbers } = last.value
  const parts: string[] = []
  if (entries > 0) parts.push(t('import.entries', { count: n(entries) }, entries))
  if (numbers > 0) parts.push(t('import.numbers', { count: n(numbers) }, numbers))
  return new Intl.ListFormat(locale.value).format(parts)
})

/** Where the texts for undoing are: a file and numbers without one need different words. */
const texts = computed(() => (last.value?.fileName == null ? 'startNumbers.undo' : 'import.undo'))

/** Texts for the reasons the server can have to refuse it. */
const refusals = computed(() => ({
  HasTime: t(`${texts.value}.refused.HasTime`),
  Closed: t(`${texts.value}.refused.Closed`),
}))

/** Says that it is undone, and forgets the rows of the file that were left out. */
function tell(): void {
  const { id, fileName } = last.value!
  if (leftOut.value?.importId === id) keepLeftOut(null)
  emit('undone', t(`${texts.value}.done`, { file: fileName ?? '' }))
}
</script>

<template>
  <UndoFile
    v-if="last"
    :name="last.fileName ?? t('startNumbers.undo.last')"
    :note="t(last.fileName === null ? 'startNumbers.undo.when' : 'import.last', { when: when(last.importedAt), content })"
    :action="t(`${texts}.open`)"
    :question="t(`${texts}.title`)"
    :confirm="t(`${texts}.confirm`)"
    :address="`/api/events/${eventId}/imports/${last.id}`"
    :refusals="refusals"
    @undone="tell"
  >
    <LeftOutRows v-if="leftOut" :left-out="leftOut" quiet />
    <template #effects>
      <p v-if="last.entries">
        {{ t('import.undo.entries', { count: n(last.entries), file: last.fileName ?? '' }, last.entries) }}
      </p>
      <p v-if="last.numbers">{{ t(`${texts}.numbers`, { count: n(last.numbers) }, last.numbers) }}</p>
      <p v-if="last.fileName === null">{{ t('startNumbers.undo.warning') }}</p>
      <p v-if="last.entries">{{ t('import.undo.people') }}</p>
    </template>
  </UndoFile>
</template>
