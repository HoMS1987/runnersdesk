<script setup lang="ts">
/** The log of this device for finding faults (design 6.13): to read, to copy and to pass on. Times are taken and sent meanwhile. */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { closeOnBackdrop } from './dialogs'
import type { DeviceLog } from './timing/deviceLog'

const props = defineProps<{
  /** Where the text comes from. */
  log: Pick<DeviceLog, 'text'>
}>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const field = useTemplateRef('field')
/** The log as it was when the dialog opened. */
const text = ref('')
/** Result of the last attempt to copy the log. */
const copied = ref<'' | 'copied' | 'copyFailed'>('')
/** True where the phone can pass the text on to another app; browsers offer it over HTTPS only. */
const canShare = typeof navigator.share === 'function'

/** Shows the log as it is now. */
async function open(): Promise<void> {
  copied.value = ''
  text.value = await props.log.text()
  // Two quick taps open it once; showing an open dialog again would be an error.
  if (!dialog.value?.open) dialog.value?.showModal()
}
defineExpose({ open })

/** Copies the log. Over plain HTTP the clipboard is missing, so the older way through the selection follows. */
async function copy(): Promise<void> {
  try {
    await navigator.clipboard.writeText(text.value)
    copied.value = 'copied'
  } catch {
    field.value?.select()
    copied.value = document.execCommand?.('copy') ? 'copied' : 'copyFailed'
  }
}

/** Passes the log on through the share menu of the phone. */
function share(): void {
  // Rejects when the helper closes the menu, which is no fault.
  navigator.share({ title: 'RunnersDesk', text: text.value }).catch(() => {})
}
</script>

<template>
  <dialog ref="dialog" class="log" closedby="any" aria-labelledby="log-title" @click="closeOnBackdrop">
    <h2 id="log-title">{{ t('log.open') }}</h2>
    <p>{{ t('log.about') }}</p>
    <textarea ref="field" readonly :aria-label="t('log.text')" :value="text"></textarea>
    <!-- Always there: a screen reader reads out changes only in an element it already knows. -->
    <p role="status">{{ copied && t(`log.${copied}`) }}</p>
    <div class="actions">
      <button v-if="canShare" type="button" class="share-log" @click="share">{{ t('log.share') }}</button>
      <button type="button" class="copy-log" @click="copy">{{ t('log.copy') }}</button>
      <button type="button" class="close-log primary" autofocus @click="dialog?.close()">{{ t('log.close') }}</button>
    </div>
  </dialog>
</template>

<style scoped>
.log {
  box-sizing: border-box;
  width: min(640px, calc(100vw - 2rem));
  max-height: calc(100dvh - 2rem);
  padding: 1.125rem;
  border: 1px solid var(--line);
  border-radius: 14px;
  background: var(--raised);
  color: var(--text);
  box-shadow: var(--shadow);
}
/* Only while it is open; otherwise the closed dialog would be visible. */
.log[open] {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}
.log::backdrop {
  background: rgb(8 10 16 / 50%);
}
h2,
p {
  margin: 0;
}
h2 {
  font-size: 1.375rem;
  line-height: 1.2;
}
/* Only the text scrolls, so that the buttons below stay in reach. 16px or more keeps the iPhone from zooming in on a tap. */
textarea {
  box-sizing: border-box;
  flex: 1 1 18rem;
  width: 100%;
  min-height: 6rem;
  font-size: 1rem;
}
.actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 0.625rem;
}
.actions button {
  min-height: 44px;
  padding: 0 1.125rem;
  border: 1px solid var(--muted);
  border-radius: 8px;
  background: none;
  color: var(--text);
  font: inherit;
  font-weight: 600;
}
.actions .primary {
  border-color: var(--primary);
  background: var(--primary);
  color: var(--on-primary);
}
</style>
