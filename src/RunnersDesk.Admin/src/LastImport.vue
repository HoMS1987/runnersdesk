<script setup lang="ts">
/** Says above the list which file was taken over last, or that start numbers were given out, and undoes it as long as there are no times. */
import { computed, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import { useWhen } from './backups'
import LeftOutRows from './LeftOutRows.vue'
import { keepLeftOut, keptLeftOut } from './registrationFile'
import { refusalOf } from './registrations'
import { useSession } from './session'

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
const last = ref<Import | null>(null)
/** The rows that were not taken over, as long as this window remembers them. */
const leftOut = computed(() => {
  const { value: shown } = last
  const kept = keptLeftOut(props.eventId, session.value?.user ?? null)
  // They stay while start numbers are given out, but beside another file they would seem to come from that one.
  return shown && (shown.fileName === null || shown.id === kept?.importId) ? kept : null
})

/** Counts loads so a slow, older answer cannot overwrite a newer one. */
let generation = 0
async function load(): Promise<void> {
  const mine = ++generation
  let found: Import | null = null
  try {
    const response = await fetch(`/api/events/${props.eventId}/imports/last`)
    // 204: there is nothing to undo.
    if (response.status === 200) found = (await response.json()) as Import
  } catch {
    // The list says that the server is away. Without this line nothing is missing that somebody needs.
  }
  if (mine === generation) last.value = found
}
watch(() => [props.eventId, props.version], load, { immediate: true })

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

const undoDialog = useTemplateRef('undoDialog')
const problem = ref('')
const busy = ref(false)
/** Asks before the file is undone. */
function ask(): void {
  problem.value = ''
  undoDialog.value?.showModal()
}

/** Undoes the file after somebody has confirmed the question. */
async function undo(): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  try {
    const response = await fetch(`/api/events/${props.eventId}/imports/${last.value!.id}`, { method: 'DELETE' })
    const refusal = await refusalOf(response)
    if (refusal && refusal !== 'Unknown') {
      problem.value = `${texts.value}.refused.${refusal === 'HasTime' ? 'HasTime' : 'Closed'}`
    } else {
      // Unknown: somebody else was faster, and it is undone as wanted.
      const text = t(`${texts.value}.done`, { file: last.value!.fileName ?? '' })
      undoDialog.value?.close()
      if (leftOut.value?.importId === last.value!.id) keepLeftOut(null)
      emit('undone', text)
    }
  } catch {
    problem.value = 'import.undo.failed'
  }
  busy.value = false
}
</script>

<template>
  <div v-if="last" class="last">
    <AppIcon name="done" :size="18" />
    <span class="text">
      <strong>{{ last.fileName ?? t('startNumbers.undo.last') }}</strong>
      {{ t(last.fileName === null ? 'startNumbers.undo.when' : 'import.last', { when: when(last.importedAt), content }) }}
    </span>
    <LeftOutRows v-if="leftOut" :left-out="leftOut" quiet />
    <button type="button" class="quiet" aria-haspopup="dialog" @click="ask">{{ t(`${texts}.open`) }}</button>

    <dialog ref="undoDialog" aria-labelledby="undo-title">
      <h2 id="undo-title">{{ t(`${texts}.title`) }}</h2>
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <p v-if="last.entries">
        {{ t('import.undo.entries', { count: n(last.entries), file: last.fileName ?? '' }, last.entries) }}
      </p>
      <p v-if="last.numbers">{{ t(`${texts}.numbers`, { count: n(last.numbers) }, last.numbers) }}</p>
      <p v-if="last.fileName === null">{{ t('startNumbers.undo.warning') }}</p>
      <p v-if="last.entries">{{ t('import.undo.people') }}</p>
      <div class="form-actions">
        <button type="button" class="primary" :disabled="busy" @click="undo">{{ t(`${texts}.confirm`) }}</button>
        <!-- Has the focus first, so that Enter by habit changes nothing. -->
        <button type="button" autofocus @click="undoDialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </dialog>
  </div>
</template>

<style scoped>
.last {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.25rem 0.75rem;
  margin-bottom: 1rem;
  padding: 0.375rem 0.875rem;
  border-radius: 8px;
  background: var(--surface);
}
.text {
  flex: 1 1 12rem;
  min-width: 0;
  overflow-wrap: anywhere;
}
</style>
