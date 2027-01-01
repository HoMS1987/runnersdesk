<script setup lang="ts">
/** Asks which name stays and then joins clubs that are the same (A-09). */
import { computed, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { RunnersClub } from './clubs'
import { send } from './session'

const emit = defineEmits<{
  /** The clubs are one now; sent with the name that stays. */
  merged: [name: string]
  /** One of the clubs is no longer there. */
  outdated: []
}>()

const { t, n } = useI18n()
const dialog = useTemplateRef('dialog')
/** The clubs to join, the one with the most runners first. */
const clubs = ref<RunnersClub[]>([])
/** Id of the club whose name stays. */
const staying = ref('')
const stayingName = computed(() => clubs.value.find((club) => club.id === staying.value)?.name ?? '')
const failed = ref(false)
const busy = ref(false)

/**
 * Opens the dialog. The name most runners have is chosen.
 * @param chosen The clubs to join, at least two.
 */
function open(chosen: readonly RunnersClub[]): void {
  clubs.value = [...chosen].sort((a, b) => b.runners - a.runners)
  staying.value = clubs.value[0]!.id
  failed.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

/** Joins the clubs. */
async function merge(): Promise<void> {
  if (busy.value) return
  busy.value = true
  failed.value = false
  const name = stayingName.value
  const body = {
    into: staying.value,
    from: clubs.value.map((club) => club.id).filter((id) => id !== staying.value),
  }
  try {
    const response = await send('POST', '/api/teams/merge', body)
    if (!response.ok && response.status !== 404) throw new Error(`HTTP ${response.status}`)
    dialog.value?.close()
    if (response.ok) emit('merged', name)
    else emit('outdated')
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="merge-title">
    <h2 id="merge-title">{{ t('clubs.merge.title', { count: n(clubs.length) }) }}</h2>
    <p v-if="failed" role="alert">{{ t('clubs.failed') }}</p>
    <fieldset>
      <legend>{{ t('clubs.merge.question') }}</legend>
      <label v-for="club in clubs" :key="club.id">
        <input v-model="staying" type="radio" name="staying" :value="club.id" :disabled="busy" />
        <span>
          {{ club.name }}
          <span class="muted">({{ t('clubs.runners', { count: n(club.runners) }, club.runners) }})</span>
        </span>
      </label>
    </fieldset>
    <p>{{ t('clubs.merge.effect', { name: stayingName }) }}</p>
    <p class="note">{{ t('clubs.merge.final') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" :disabled="busy" @click="merge">{{ t('clubs.merge.confirm') }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
</template>

<style scoped>
fieldset {
  min-width: 0;
  margin: 0 0 1rem;
  padding: 0;
  border: 0;
}
legend {
  padding: 0;
  font-weight: 650;
}
label {
  display: flex;
  gap: 0.625rem;
  align-items: center;
  min-height: 44px;
}
label > span {
  min-width: 0;
  overflow-wrap: anywhere;
}
input {
  flex: none;
  width: 1.25rem;
  min-height: 1.25rem;
  margin: 0;
}
p {
  overflow-wrap: anywhere;
}
</style>
