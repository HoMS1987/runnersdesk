<script setup lang="ts">
/**
 * "Connect a phone or tablet": the QR code a phone scans, and the same as text for typing (design "Handy per QR-Code verbinden").
 */
import { encode } from 'uqr'
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useSession } from './session'

/** An address of the computer the server runs on. */
interface LocalAddress {
  /** Name of the network adapter, e.g. "WLAN". */
  network: string
  /** IPv4 address. */
  address: string
}

/** Answer of GET and POST /api/timing/join-code. */
interface JoinCodeView {
  /** Ten characters without separators. */
  code: string
  /** Port of the server. */
  port: number
  /** Addresses of the server, the most likely one first. */
  addresses: LocalAddress[]
}

/** Component props. */
const props = defineProps<{
  /** Where this page was opened; defaults to the address bar. Tests pass one. */
  page?: Pick<Location, 'hostname' | 'origin'>
}>()

const { t } = useI18n()
const { can } = useSession()

/** Delay before another attempt after the code could not be loaded. */
const retryAfterMs = 5000

const view = ref<JoinCodeView | null>(null)
/** True after a failed request until the next successful one. */
const failed = ref(false)
/** Address the operator chose; ignored once the computer no longer has it. */
const chosen = ref<string | null>(null)
let retry: ReturnType<typeof setTimeout> | undefined
/** Set on unmount so a late answer starts no new timer. */
let disposed = false

/** Loads the code, or replaces it with `POST`. Only loading is repeated by itself. */
async function request(method: 'GET' | 'POST'): Promise<void> {
  clearTimeout(retry)
  try {
    const response = await fetch('/api/timing/join-code', { method })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    view.value = (await response.json()) as JoinCodeView
    failed.value = false
  } catch {
    failed.value = true
    if (!disposed) retry = setTimeout(load, retryAfterMs)
  }
}

/** Loads the code and the current addresses. */
function load(): void {
  void request('GET')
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

const page = props.page ?? window.location
/** True if the page was opened with an address that means "this computer" and is therefore useless for a phone. */
const openedLocally = /^(localhost|127(\.\d+){3}|\[::1\])$/.test(page.hostname)

/** The address in the QR code when the page was opened locally: the chosen one while it exists, else the first. */
const selected = computed({
  get: () => {
    const all = view.value?.addresses.map((a) => a.address) ?? []
    return chosen.value !== null && all.includes(chosen.value) ? chosen.value : (all[0] ?? null)
  },
  set: (address) => (chosen.value = address),
})

/** Address of the timing page for phones; null while there is none. */
const timingPage = computed(() => {
  if (!view.value) return null
  // Opened with a network address or a name: that one demonstrably works.
  if (!openedLocally) return `${page.origin}/t/`
  return selected.value === null ? null : `http://${selected.value}:${view.value.port}/t/`
})

/** The QR code as an SVG path. The code follows the `#`, which browsers never send, so it stays out of every log. */
const qr = computed(() => {
  if (!view.value || !timingPage.value) return null
  // Four modules of white around it are part of the standard; without them some cameras do not find the code.
  const { size, data } = encode(`${timingPage.value}#c=${view.value.code}`, { ecc: 'M', border: 4 })
  const path = data.flatMap((row, y) => row.flatMap((dark, x) => (dark ? [`M${x} ${y}h1v1h-1z`] : []))).join('')
  return { size, path }
})

/** The code in two groups, which are easier to type. */
const shownCode = computed(() => view.value?.code.replace(/^(.{5})/, '$1-') ?? '')
</script>

<template>
  <section>
    <h2>{{ t('join.heading') }}</h2>
    <p v-if="failed" role="alert">{{ t('join.failed') }}</p>
    <template v-if="view">
      <p v-if="!timingPage" role="alert">{{ t('join.noNetwork') }}</p>
      <div v-else class="join">
        <!-- Always black on white: many cameras do not read an inverted code. -->
        <svg v-if="qr" :viewBox="`0 0 ${qr.size} ${qr.size}`" role="img" :aria-label="t('join.qrLabel')">
          <rect width="100%" height="100%" fill="#fff" />
          <path :d="qr.path" fill="#000" />
        </svg>
        <div>
          <p>{{ t('join.scan') }}</p>
          <p>{{ t('join.byHand') }}</p>
          <p class="typed">{{ timingPage.replace(/^http:\/\//, '') }}</p>
          <p class="typed">{{ t('join.code', { code: shownCode }) }}</p>
        </div>
      </div>
      <p v-if="openedLocally && view.addresses.length > 1">
        <label>
          {{ t('join.network') }}
          <select v-model="selected">
            <option v-for="a in view.addresses" :key="a.address" :value="a.address">
              {{ t('join.networkOption', { network: a.network, address: a.address }) }}
            </option>
          </select>
        </label>
      </p>
      <p v-if="can('ManageDevices')">
        <button type="button" @click="request('POST')">{{ t('join.renew') }}</button>
        {{ t('join.renewHint') }}
      </p>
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
svg {
  width: 16rem;
  height: 16rem;
  shape-rendering: crispEdges;
}
.typed {
  margin: 0.25rem 0;
  font-family: ui-monospace, monospace;
  font-size: 1.25rem;
}
</style>
