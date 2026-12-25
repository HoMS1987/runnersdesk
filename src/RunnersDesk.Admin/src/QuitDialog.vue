<script setup lang="ts">
/**
 * "RunnersDesk beenden" in the menu, because Windows often hides the symbol near the clock. Asks only if devices are in touch,
 * like the symbol does (design "Start, Symbol und Installer").
 */
import { ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { send, useSession } from './session'

const { t } = useI18n()
const { stop } = useSession()

const dialog = useTemplateRef('dialog')
/** Number of devices that are in touch; 0 while the server has not told. */
const devices = ref(0)
const busy = ref(false)
const failed = ref(false)

/** Ends RunnersDesk, or asks first. */
async function open(): Promise<void> {
  devices.value = 0
  failed.value = false
  try {
    const response = await fetch('/api/quit')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    devices.value = ((await response.json()) as { activeDevices: number }).activeDevices
  } catch {
    failed.value = true
  }
  if (devices.value === 0 && !failed.value) await quit()
  if (devices.value > 0 || failed.value) dialog.value?.showModal()
}
defineExpose({ open })

async function quit(): Promise<void> {
  if (busy.value) return
  busy.value = true
  failed.value = false
  try {
    const response = await send('POST', '/api/quit')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    stop()
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="quit-title">
    <h2 id="quit-title">{{ t('quit.heading') }}</h2>
    <p v-if="devices > 0">{{ t('quit.devices', devices) }}</p>
    <p v-if="failed" role="alert">{{ t('quit.failed') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" autofocus @click="dialog?.close()">{{ t('quit.keep') }}</button>
      <button type="button" :disabled="busy" @click="quit">{{ t('quit.confirm') }}</button>
    </div>
  </dialog>
</template>
