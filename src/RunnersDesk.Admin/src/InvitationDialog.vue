<script setup lang="ts">
/** Shows the link with which a person chooses a password, once: the server does not keep it. */
import { computed, nextTick, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AllowDevices from './AllowDevices.vue'
import NetworkChoice from './NetworkChoice.vue'
import QrCode from './QrCode.vue'
import { useServerAddress, type PageAddress, type ServerAddresses } from './serverAddress'

const props = defineProps<{
  /** Where this page was opened; defaults to the address bar. Tests pass one. */
  page?: PageAddress
}>()

const { t } = useI18n()
const network = ref<ServerAddresses | null>(null)
/** The address is still being looked for. */
const searching = ref(false)
const { openedLocally, selected, origin } = useServerAddress(network, props.page)

/** Whom the link is for and its secret part. Gone when the dialog closes. */
const invitation = ref<{ name: string; secret: string } | null>(null)
/** What became of copying. */
const copied = ref<'' | 'copied' | 'copyFailed'>('')
const dialog = useTemplateRef('dialog')
const field = useTemplateRef('field')

/** The link, with the address of the page itself if this computer is in no network. */
const link = computed(() => (invitation.value && origin.value ? `${origin.value}/invite#${invitation.value.secret}` : null))

/**
 * Opens the dialog.
 * @param name Whom the link is for.
 * @param secret What the server has answered.
 */
async function open(name: string, secret: string): Promise<void> {
  copied.value = ''
  invitation.value = { name, secret }
  searching.value = openedLocally
  await nextTick()
  dialog.value?.showModal()
  if (openedLocally) await search()
}
defineExpose({ open })

/** Asks under which address other devices reach this computer. */
async function search(): Promise<void> {
  try {
    const response = await fetch('/api/timing/join-code')
    network.value = response.ok ? ((await response.json()) as ServerAddresses) : null
  } catch {
    // The text about the missing address says what still works.
    network.value = null
  }
  searching.value = false
}

/** Copies the link. Over plain HTTP the clipboard is missing, so the older way through the selection follows. */
async function copy(): Promise<void> {
  try {
    await navigator.clipboard.writeText(link.value ?? '')
    copied.value = 'copied'
  } catch {
    field.value?.select()
    copied.value = document.execCommand?.('copy') ? 'copied' : 'copyFailed'
  }
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="link-title" @close="invitation = null">
    <template v-if="invitation">
      <h2 id="link-title">{{ t('link.title', { name: invitation.name }) }}</h2>
      <p>{{ t('link.lead', { name: invitation.name }) }}</p>
      <!-- The link leads to this computer, where nobody else gets in yet. -->
      <AllowDevices v-if="openedLocally && network?.isBlocked" @allowed="search" />
      <template v-else-if="link">
        <QrCode :text="link" :label="t('link.qrLabel')" />
        <NetworkChoice v-if="openedLocally" v-model="selected" :addresses="network?.addresses ?? []" />
        <div class="copy">
          <input ref="field" type="text" readonly :value="link" :aria-label="t('link.label')" />
          <button type="button" @click="copy">{{ t('link.copy') }}</button>
        </div>
        <p role="status" class="hint">{{ copied ? t(`link.${copied}`) : t('link.once') }}</p>
      </template>
      <p v-else-if="!searching" role="alert">{{ t('link.noAddress') }}</p>
      <p>{{ t('link.here', { name: invitation.name }) }}</p>
      <div class="form-actions">
        <button type="button" class="primary" @click="dialog?.close()">{{ t('recovery.done') }}</button>
        <RouterLink :to="{ path: '/invite', hash: `#${invitation.secret}` }" class="button">{{ t('link.setHere') }}</RouterLink>
      </div>
    </template>
  </dialog>
</template>

<style scoped>
svg {
  display: block;
  max-width: 100%;
  margin: 0 auto;
}
.copy {
  display: flex;
  gap: 0.5rem;
  margin-top: 0.75rem;
}
.copy input {
  flex: 1;
  min-width: 0;
}
</style>
