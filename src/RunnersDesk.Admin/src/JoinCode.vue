<script setup lang="ts">
/**
 * "Connect a phone or tablet": the QR code a phone scans, and the same as text for typing (design "Handy per QR-Code verbinden").
 */
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import NetworkChoice from './NetworkChoice.vue'
import QrCode from './QrCode.vue'
import { useServerAddress, type PageAddress, type ServerAddresses } from './serverAddress'
import { useSession } from './session'

/** Answer of GET and POST /api/timing/join-code. */
interface JoinCodeView extends ServerAddresses {
  /** Ten characters without separators. */
  code: string
  /** The firewall of this computer keeps other devices out. */
  isBlocked: boolean
}

/** Component props. */
const props = defineProps<{
  /** Where this page was opened; defaults to the address bar. Tests pass one. */
  page?: PageAddress
}>()

const { t } = useI18n()
const { can } = useSession()

/** Delay before another attempt after the code could not be loaded. */
const retryAfterMs = 5000

const view = ref<JoinCodeView | null>(null)
/** True after a failed request until the next successful one. */
const failed = ref(false)
/** The last attempt to replace the code did not work. */
const renewFailed = ref(false)
/** Windows is asking for an administrator right now. */
const asking = ref(false)
/** Nobody has agreed to the last question of Windows. */
const refused = ref(false)
let retry: ReturnType<typeof setTimeout> | undefined
/** Set on unmount so a late answer starts no new timer. */
let disposed = false

/** Loads the code, or replaces it with `POST`. Only loading is repeated by itself. */
async function request(method: 'GET' | 'POST'): Promise<void> {
  clearTimeout(retry)
  if (method === 'POST') renewFailed.value = false
  try {
    const response = await fetch('/api/timing/join-code', { method })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    view.value = (await response.json()) as JoinCodeView
    failed.value = false
  } catch {
    // The code on the screen may be the one somebody wanted to get rid of, so this is not only about loading.
    if (method === 'POST') renewFailed.value = true
    else failed.value = true
    if (!disposed) retry = setTimeout(load, retryAfterMs)
  }
}

/** Loads the code and the current addresses. */
function load(): void {
  void request('GET')
}

/** Lets Windows ask whether other devices may get in. The answer comes only after somebody has decided. */
async function allow(): Promise<void> {
  asking.value = true
  refused.value = false
  try {
    const response = await fetch('/api/network-access', { method: 'POST' })
    refused.value = !response.ok
  } catch {
    refused.value = true
  }
  asking.value = false
  load()
}

onMounted(() => {
  load()
  // Whoever comes back to this window may have just joined another Wi-Fi, which changes the addresses.
  window.addEventListener('focus', load)
})
onUnmounted(() => {
  disposed = true
  clearTimeout(retry)
  window.removeEventListener('focus', load)
})

const { openedLocally, selected, origin } = useServerAddress(view, props.page)

/** Address of the timing page for phones; null while there is none. */
const timingPage = computed(() => (view.value && origin.value ? `${origin.value}/t/` : null))

/** The code in two groups, which are easier to type. */
const shownCode = computed(() => view.value?.code.replace(/^(.{5})/, '$1-') ?? '')
</script>

<template>
  <section>
    <h2>{{ t('join.heading') }}</h2>
    <p v-if="failed" role="alert">{{ t('join.failed') }}</p>
    <template v-if="view?.isBlocked">
      <p>{{ t('join.blocked') }}</p>
      <p><button type="button" class="primary" :disabled="asking" @click="allow">{{ t(asking ? 'join.asking' : 'join.allow') }}</button></p>
      <p v-if="refused" role="alert">{{ t('join.refused') }}</p>
    </template>
    <template v-else-if="view">
      <p v-if="!timingPage" role="alert">{{ t('join.noNetwork') }}</p>
      <div v-else class="join">
        <!-- The code follows the `#`, which browsers never send, so it stays out of every log. -->
        <QrCode :text="`${timingPage}#c=${view.code}`" :label="t('join.qrLabel')" />
        <div>
          <p>{{ t('join.scan') }}</p>
          <p>{{ t('join.byHand') }}</p>
          <p class="typed">{{ timingPage.replace(/^http:\/\//, '') }}</p>
          <p class="typed">{{ t('join.code', { code: shownCode }) }}</p>
        </div>
      </div>
      <NetworkChoice v-if="openedLocally" v-model="selected" :addresses="view.addresses" />
      <p v-if="can('ManageDevices')">
        <button type="button" @click="request('POST')">{{ t('join.renew') }}</button>
        {{ t('join.renewHint') }}
      </p>
      <p v-if="renewFailed" role="alert">{{ t('join.renewFailed') }}</p>
    </template>
  </section>
</template>

<style scoped>
h2 {
  margin-top: 0;
}
.join {
  display: flex;
  flex-wrap: wrap;
  gap: 0 1rem;
}
.typed {
  margin: 0.25rem 0;
  font-family: ui-monospace, monospace;
  font-size: 1.25rem;
}
</style>
