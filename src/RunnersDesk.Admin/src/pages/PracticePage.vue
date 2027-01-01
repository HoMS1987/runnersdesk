<script setup lang="ts">
/** Whether the interface offers an event for practising. A club that does not need it sees nothing of it any more. */
import { onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { loadPractice, type Practice } from '../practice'
import { send } from '../session'
import StatusMessage from '../StatusMessage.vue'

const { t } = useI18n()

/** Null until the server has answered. */
const practice = ref<Practice | null>(null)
/** Key of the text for what went wrong. */
const problem = ref<'' | 'loadFailed' | 'saveFailed'>('')
const message = ref('')
const busy = ref(false)
const dialog = useTemplateRef('dialog')

/** Loads the current setting. */
async function load(): Promise<void> {
  problem.value = ''
  try {
    practice.value = await loadPractice()
  } catch {
    problem.value = 'loadFailed'
  }
}
onMounted(load)

/** Asks first if switching off also deletes something; everything else is saved at once. */
function change(event: Event): void {
  const box = event.target as HTMLInputElement
  const isOffered = box.checked
  // Nothing is saved yet, so the box goes on showing what counts. Vue sets it once that has changed.
  box.checked = !isOffered
  if (isOffered || !practice.value?.eventId) {
    void save(isOffered)
    return
  }
  dialog.value?.showModal()
}

/** Saves the setting and shows what the server has made of it. */
async function save(isOffered: boolean): Promise<void> {
  dialog.value?.close()
  message.value = problem.value = ''
  busy.value = true
  try {
    const response = await send('PUT', '/api/practice', { isOffered })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    practice.value = { isOffered, eventId: isOffered ? practice.value!.eventId : null }
    message.value = t(isOffered ? 'practice.setting.on' : 'practice.setting.off')
  } catch {
    problem.value = 'saveFailed'
  }
  busy.value = false
}
</script>

<template>
  <h1>{{ t('pages.practice.title') }}</h1>
  <p class="muted lead">{{ t('practice.setting.lead') }}</p>
  <p v-if="problem" role="alert">{{ t(`retention.${problem}`) }}</p>
  <button v-if="problem === 'loadFailed'" type="button" @click="load">{{ t('retention.retry') }}</button>
  <div v-if="practice" class="tick">
    <input
      id="practice-offered"
      type="checkbox"
      aria-describedby="practice-hint"
      :checked="practice.isOffered"
      :disabled="busy"
      @change="change"
    />
    <div>
      <label for="practice-offered">{{ t('practice.setting.label') }}</label>
      <p id="practice-hint" class="hint">{{ t('practice.setting.hint') }}</p>
    </div>
  </div>
  <dialog ref="dialog" aria-labelledby="practice-off">
    <h2 id="practice-off">{{ t('practice.setting.title') }}</h2>
    <p>{{ t('practice.delete.effect') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" @click="save(false)">{{ t('practice.setting.confirm') }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="dialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
  <StatusMessage v-model="message" />
</template>
