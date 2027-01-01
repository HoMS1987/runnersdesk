<script setup lang="ts">
/** Gives a club the runners start for another name (A-09). */
import { nextTick, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { RunnersClub } from './clubs'
import { send } from './session'

const emit = defineEmits<{
  /** The club has its new name. */
  renamed: [name: string]
  /** The club is no longer there. */
  outdated: []
}>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const field = useTemplateRef('field')
const id = ref('')
const name = ref('')
/** What is wrong with the name; empty if nothing is. */
const problem = ref('')
const failed = ref(false)
const busy = ref(false)

/**
 * Opens the dialog with the present name.
 * @param club The club.
 */
function open(club: RunnersClub): void {
  id.value = club.id
  name.value = club.name
  problem.value = ''
  failed.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

/** Says what is wrong with the name and puts the cursor into the field. */
async function refuse(text: string): Promise<void> {
  problem.value = text
  // The hint appears in the page only after Vue has drawn it again, and a screen reader reads it out together with the field.
  await nextTick()
  field.value?.focus()
}

/** Checks the name and sends it. */
async function save(): Promise<void> {
  if (busy.value) return
  problem.value = ''
  failed.value = false
  const typed = name.value.trim()
  if (!typed) return refuse(t('clubs.rename.missing'))

  busy.value = true
  try {
    const response = await send('PUT', `/api/teams/${id.value}`, { name: typed })
    if (response.status === 409) {
      const other = (await response.json()) as { name: string }
      await refuse(t('clubs.rename.taken', { name: other.name }))
    } else if (response.ok || response.status === 404) {
      dialog.value?.close()
      if (response.ok) emit('renamed', typed)
      else emit('outdated')
    } else throw new Error(`HTTP ${response.status}`)
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="rename-title">
    <h2 id="rename-title">{{ t('clubs.rename.title') }}</h2>
    <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
    <form class="stacked" novalidate autocomplete="off" @submit.prevent="save">
      <p v-if="failed" role="alert">{{ t('clubs.failed') }}</p>
      <label for="club-name">{{ t('prepare.name') }}</label>
      <input
        id="club-name"
        ref="field"
        v-model="name"
        type="text"
        autocomplete="off"
        maxlength="200"
        autofocus
        :aria-invalid="problem !== ''"
        :aria-describedby="problem ? 'club-name-problem club-name-hint' : 'club-name-hint'"
      />
      <p v-if="problem" id="club-name-problem" class="hint invalid">{{ problem }}</p>
      <p id="club-name-hint" class="hint">{{ t('clubs.rename.hint') }}</p>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t('clubs.rename.save') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>
