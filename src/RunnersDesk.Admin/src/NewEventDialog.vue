<script setup lang="ts">
/** Asks for what every event has. Everything else follows on the page for preparing it. */
import { nextTick, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { isPlausibleDay } from './events'
import { send } from './session'

/** Sent with the id of the new event. */
const emit = defineEmits<{ created: [id: string] }>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const form = useTemplateRef('form')
const input = reactive({ name: '', day: '', location: '' })
/** Shown after the first attempt, not while somebody is still typing. */
const checked = ref(false)
const failed = ref(false)
const busy = ref(false)

/** Opens the dialog with empty fields. */
function open(): void {
  Object.assign(input, { name: '', day: '', location: '' })
  checked.value = failed.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

async function create(): Promise<void> {
  if (busy.value) return
  checked.value = true
  failed.value = false
  if (!input.name.trim() || !isPlausibleDay(input.day)) {
    // The marks follow `checked`.
    await nextTick()
    form.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
    return
  }
  busy.value = true
  try {
    const response = await send('POST', '/api/events', input)
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const { id } = (await response.json()) as { id: string }
    dialog.value?.close()
    emit('created', id)
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="new-event-title">
    <h2 id="new-event-title">{{ t('events.new') }}</h2>
    <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
    <form ref="form" class="stacked" novalidate @submit.prevent="create">
      <p v-if="failed" role="alert">{{ t('events.createFailed') }}</p>
      <label for="new-name">{{ t('prepare.name') }}</label>
      <input id="new-name" v-model="input.name" type="text" autocomplete="off" maxlength="200" autofocus :aria-invalid="checked && !input.name.trim()" aria-describedby="new-name-hint" />
      <p id="new-name-hint" class="hint" :class="{ invalid: checked && !input.name.trim() }">{{ t(checked && !input.name.trim() ? 'prepare.nameMissing' : 'events.nameHint') }}</p>
      <label for="new-day">{{ t('prepare.day') }}</label>
      <input id="new-day" v-model="input.day" type="date" :aria-invalid="checked && !isPlausibleDay(input.day)" :aria-describedby="checked && !isPlausibleDay(input.day) ? 'new-day-hint' : undefined" />
      <p v-if="checked && !isPlausibleDay(input.day)" id="new-day-hint" class="hint invalid">{{ t('prepare.dayMissing') }}</p>
      <label for="new-location">{{ t('prepare.locationOptional') }}</label>
      <input id="new-location" v-model="input.location" type="text" autocomplete="off" maxlength="200" />
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t('events.create') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>
