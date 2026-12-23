<script setup lang="ts">
/**
 * Raw timing screen of the phone (Spec 6.8): one large "Zeit" button, a list of the recorded times
 * with their stored status, and a header with connection, backlog, clock and storage information.
 *
 * Lifecycle (Spec 6.2, 6.5, 6.6): this component owns the event store, time base, sender and clock
 * sampler. It never shows "übertragen" before the store says `confirmed`, and it never reloads the page.
 */
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { createClockSampler, createTimeBase, monoNow, type ClockOffset, type ClockSampler, type TimeBase } from './timing/clock'
import { openEventStore, type EventStatus, type EventStore } from './timing/eventStore'
import { createNativeEventBackup, type EventBackup, type EventBackupPlugin } from './timing/eventBackup'
import { createTapFeedback, type TapFeedback } from './timing/feedback'
import { isHomeScreenHintClosed, rememberHomeScreenHintClosed, shouldOfferHomeScreen } from './timing/homeScreenHint'
import { createLocalNetworkAccess, type LocalAccessState, type LocalNetworkAccessEnvironment } from './timing/localNetworkAccess'
import { createNetworkBinding, type NetworkBinding } from './timing/networkBinding'
import { createSender, type Sender } from './timing/sender'
import { isNativeApp, loadServerAddress, normalizeServerAddress, saveServerAddress } from './timing/serverAddress'
import { createScreenWakeLock, type WakeLockState } from './timing/wakeLock'
import { pwaState } from './pwa'

const props = withDefaults(defineProps<{
  /** Name of the IndexedDB database; tests pass a unique one so they do not share events. */
  dbName?: string
  /**
   * Second copy of the events outside IndexedDB. Tests pass one; when left out, the Android app uses its own file
   * plugin and the browser has none (spec of the backup file).
   */
  backup?: EventBackup
  /** Vibration for saved and failed taps; tests pass a fake, otherwise it is built for this device. */
  feedback?: TapFeedback
  /** Keeps the Android app on the laptop's Wi-Fi; tests pass a fake, otherwise it is built for this device. */
  networkBinding?: NetworkBinding
  /** Loads the plugin that knows the local network permission; tests pass a fake. */
  loadLocalAccess?: LocalNetworkAccessEnvironment['loadPlugin']
}>(), { dbName: 'runnersdesk-timing', backup: undefined, feedback: undefined, networkBinding: undefined, loadLocalAccess: undefined })

/** One row of the list. */
interface Row {
  /** Event id (UUID); the list key. */
  id: string
  /** Per-phone sequence number shown as "#n". */
  seq: number
  /** Phone wall time, already formatted for display. */
  time: string
  /** Status word taken from the stored status only, never guessed. */
  status: string
}

const statusWord: Record<EventStatus, string> = {
  saved: 'gespeichert',
  confirmed: 'übertragen',
  rejected: 'abgelehnt',
}

const rows = ref<Row[]>([])
/** Taps (not clock samples) that wait for the server; the "offen" number in the header. */
const openTaps = ref(0)
/** Taps the server refused for good. */
const rejectedTaps = ref(0)
const connected = ref<boolean | null>(null)
const clockOffset = ref<ClockOffset | null>(null)
const persistent = ref(false)
const tapError = ref(false)

let store: EventStore | undefined
/** Created at once (it needs no I/O) so a tap that arrives while the database opens still gets its time base. */
const timeBase: TimeBase = createTimeBase()
/**
 * Resolves with the store once the database is open; a tap during startup waits for it instead of being dropped.
 * Rejects when the database cannot be opened, so a tap shows the error instead of waiting forever (Spec 6.2).
 */
let resolveStore: (opened: EventStore) => void = () => {}
let rejectStore: (reason: unknown) => void = () => {}
const storeReady = new Promise<EventStore>((resolve, reject) => {
  resolveStore = resolve
  rejectStore = reject
})
// Every tap handles the rejection itself; this keeps it from counting as unhandled when no tap happens.
storeReady.catch(() => {})
/** Counts refreshes; a slower, older refresh must not overwrite the result of a newer one. */
let refreshGeneration = 0
let sender: Sender | undefined
let sampler: ClockSampler | undefined

/** True inside the Android app; there the page does not come from the server (ADR 0018). */
const nativeApp = isNativeApp()

/** Set when the backup file could not be read or written; the times themselves are in IndexedDB. */
const backupProblem = ref<'' | 'Sicherungsdatei nicht geschrieben' | 'Sicherungsdatei nicht lesbar'>('')

/** Whether the screen stays on. The Android app does that natively (MainActivity), so it never asks the WebView. */
const screenState = ref<WakeLockState>(nativeApp ? 'held' : 'waiting')
const screenLock = nativeApp
  ? undefined
  : createScreenWakeLock({ wakeLock: navigator.wakeLock, onChange: updateScreenState })

/** Copies the state of the wake lock to the screen. */
function updateScreenState(): void {
  if (screenLock) screenState.value = screenLock.state
}

const screenLine = computed(() => {
  if (screenState.value === 'held') return 'Bildschirm bleibt an'
  if (screenState.value === 'waiting') return 'Tippen, damit der Bildschirm an bleibt'
  return 'Bildschirm kann ausgehen: am Handy die automatische Sperre so lang wie möglich stellen'
})

/** True once the stored times are known; before that nobody can say whether a time was already taken. */
const listLoaded = ref(false)
/** True when this browser gets the home screen hint and the helper has not closed it. */
const homeScreenOffer = ref(
  shouldOfferHomeScreen({
    nativeApp,
    secureContext: window.isSecureContext,
    standalone: (navigator as Navigator & { standalone?: boolean }).standalone,
    userAgent: navigator.userAgent,
    maxTouchPoints: navigator.maxTouchPoints,
  }) && !isHomeScreenHintClosed(),
)
/** Only before the first time: the web app would not show times that were taken in this tab. */
const showHomeScreenHint = computed(() => homeScreenOffer.value && listLoaded.value && rows.value.length === 0)

/** Closes the hint for good on this phone. */
function closeHomeScreenHint(): void {
  homeScreenOffer.value = false
  rememberHomeScreenHintClosed()
}

/** Vibration for saved and failed taps (see feedback.ts). */
const feedback: TapFeedback =
  props.feedback ?? createTapFeedback({ nativeApp, vibrate: navigator.vibrate?.bind(navigator) })
/** Keeps the Android app on the laptop's Wi-Fi (see networkBinding.ts). */
const networkBinding: NetworkBinding = props.networkBinding ?? createNetworkBinding({ nativeApp })
/** Whether the helper has to allow access to the local network first (Android 17 and later). */
const localAccessState = ref<LocalAccessState>('ok')
const localAccess = createLocalNetworkAccess({
  nativeApp,
  loadPlugin: props.loadLocalAccess,
  onChange: () => {
    localAccessState.value = localAccess.state
    // Just allowed: do not wait for the next attempt, which can be up to 30 s away.
    if (localAccess.state === 'ok') onOnline()
  },
})
/** True for a moment after a stored tap; colours the button. */
const savedFlash = ref(false)
/** Length of the flash, in ms. */
const FLASH_MS = 250
let flashTimer: ReturnType<typeof setTimeout> | undefined

/** Lights the button up; a new tap during the flash restarts it, so every stored tap is seen. */
function flashSaved(): void {
  clearTimeout(flashTimer)
  savedFlash.value = true
  flashTimer = setTimeout(() => (savedFlash.value = false), FLASH_MS)
}
/**
 * Where the server is: `''` in the browser, where every call stays relative to the page; in the Android app the
 * saved address, or `null` until the helper has entered one.
 */
const serverBase = ref<string | null>(nativeApp ? loadServerAddress() : '')
/** True while the Android app shows the address form: on first start and after "Server ändern". */
const editingAddress = ref(nativeApp && serverBase.value === null)
/** Text in the address field. */
const addressInput = ref('')
/** True after the helper entered something that is not an address. */
const addressError = ref(false)
/** The server address as the helper typed it, without the scheme. */
const shownAddress = computed(() => serverBase.value?.replace(/^https?:\/\//, '') ?? '')
/** Set on unmount so work that finishes later does not touch a closed store. */
let disposed = false

/** Formats a Unix time in ms as local HH:MM:SS,s with one decimal (tenths are cut, not rounded, so 59.96 s never shows 60,0). */
function formatWallTime(wallTs: number): string {
  const d = new Date(wallTs)
  const two = (n: number) => String(n).padStart(2, '0')
  const tenth = Math.floor(d.getMilliseconds() / 100)
  return `${two(d.getHours())}:${two(d.getMinutes())}:${two(d.getSeconds())},${tenth}`
}

/** Formats the clock offset in seconds with sign and German comma, e.g. "+0,03". */
function formatOffset(offsetMs: number): string {
  const text = (offsetMs / 1000).toFixed(2)
  // A value that rounds to zero is shown as "+0,00" rather than "-0,00".
  const signed = Number(text) === 0 ? '+0.00' : offsetMs < 0 ? text : `+${text}`
  return signed.replace('.', ',')
}

const clockLine = computed(() =>
  clockOffset.value
    ? `Uhr: ${formatOffset(clockOffset.value.offsetMs)} s (Laufzeit ${Math.round(clockOffset.value.rttMs)} ms)`
    : 'Uhr nicht abgeglichen',
)

/**
 * Connection state shown in the header: the result of whichever of outbox and clock sampler reported last.
 *
 * @remarks The outbox only reports while it has something to send, so after the server disappears with
 * nothing pending only the sampler notices. On a tie the outbox wins, because it reflects real uploads.
 */
function currentConnection(): boolean | null {
  const senderAt = sender?.connectedAt ?? -Infinity
  const samplerAt = sampler?.lastAt ?? -Infinity
  if (sampler?.lastOk != null && samplerAt > senderAt) return sampler.lastOk
  return sender?.connected ?? null
}

/** Reloads list, counts and live values from the store and the helpers. */
async function refresh(): Promise<void> {
  if (disposed || !store) return
  const generation = ++refreshGeneration
  try {
    const events = await store.list()
    // Disposed, or a newer refresh has started meanwhile and will deliver fresher data.
    if (disposed || generation !== refreshGeneration) return
    // Only taps are listed and counted; clock samples are internal events the runner does not need to see.
    const taps = events.filter((e) => e.type === 'Tap')
    rows.value = taps.map((e) => ({ id: e.id, seq: e.seq, time: formatWallTime(e.wallTs), status: statusWord[e.status] }))
    listLoaded.value = true
    openTaps.value = taps.filter((e) => e.status === 'saved').length
    rejectedTaps.value = taps.filter((e) => e.status === 'rejected').length
    connected.value = currentConnection()
    clockOffset.value = sampler?.last ?? null
  } catch {
    // The store may be closing while a late callback arrives; the next refresh shows the truth.
  }
}

/**
 * Records a time. Storing comes first and the network is never awaited, so a slow or missing
 * server cannot delay or lose a tap (Spec 6.2).
 */
async function tap(): Promise<void> {
  // Read the clocks first: the time belongs to the moment of the tap, not to when the write finishes.
  const monoTs = monoNow()
  const wallTs = Date.now()
  try {
    const target = await storeReady
    await target.record({ type: 'Tap', timeBase: timeBase.id, monoTs, wallTs, payload: null })
    tapError.value = false
  } catch {
    tapError.value = true
    feedback.failed()
    return
  }
  // Only now, with the time durable: the helper feels and sees that this tap counted.
  feedback.saved()
  flashSaved()
  await refresh()
  sender?.trigger()
}

/**
 * Starts outbox and clock sampler against the current server address, replacing ones that are already running.
 *
 * @remarks Without an address (Android app before the first entry) nothing talks to the network; taps are still
 * stored and go out as soon as an address is known.
 */
function startNetwork(): void {
  sender?.stop()
  sampler?.stop()
  sender = undefined
  sampler = undefined
  // Before the first request, so that it already takes the right way.
  networkBinding.useServer(serverBase.value || null)
  localAccess.useServer(serverBase.value || null)
  if (!store || serverBase.value === null) return
  const baseUrl = serverBase.value
  sender = createSender({ store, baseUrl, onChange: () => void refresh() })
  sampler = createClockSampler({ store, timeBase, sender, baseUrl, onChange: () => void refresh() })
  // Events left 'saved' by an earlier session or tapped before the address was known go out now, even if
  // nothing is tapped and the clock endpoint fails.
  sender.trigger()
}

/** Opens the address form again, prefilled with the current address. */
function editAddress(): void {
  addressInput.value = shownAddress.value
  addressError.value = false
  editingAddress.value = true
}

/** Checks and saves the entered server address, then talks to the new address only. */
async function saveAddress(): Promise<void> {
  const address = normalizeServerAddress(addressInput.value)
  if (address === null) {
    addressError.value = true
    return
  }
  saveServerAddress(address)
  serverBase.value = address
  addressError.value = false
  editingAddress.value = false
  startNetwork()
  await refresh()
}

/** The network came back: send what is open and measure the clock again (the sampler checks the time base itself). */
function onOnline(): void {
  sender?.trigger()
  void sampler?.sampleNow().then(refresh)
}

/** Returning to the page may follow a suspended phone; check the clock base at once, then measure (Spec 6.5). */
function onVisibility(): void {
  if (document.visibilityState !== 'visible') return
  // The helper may come back from the settings.
  localAccess.recheck()
  timeBase.checkJump()
  void sampler?.sampleNow().then(refresh)
  sender?.trigger()
}

/**
 * Asks the browser to keep the stored times; only possible in a secure context (Spec 6.2).
 *
 * @remarks Skipped in the Android app: its WebView always refuses, and the data sits in the app's own storage,
 * which only "Speicher löschen" or uninstalling removes (hand test 2026-12-21).
 */
async function requestPersistence(): Promise<void> {
  if (nativeApp) return
  try {
    if (window.isSecureContext && navigator.storage?.persist) {
      persistent.value = await navigator.storage.persist()
    }
  } catch {
    // Not granted counts as "nicht dauerhaft"; the times are still saved.
  }
}

/**
 * The backup for this run: the one passed in, else the app's file plugin inside the Android app, else none.
 *
 * @remarks `@capacitor/core` is imported only inside the app, so the page in the browser does not load it.
 */
async function resolveBackup(): Promise<EventBackup | undefined> {
  if (props.backup) return props.backup
  if (!nativeApp) return undefined
  const { registerPlugin } = await import('@capacitor/core')
  return createNativeEventBackup(registerPlugin<EventBackupPlugin>('EventBackup'))
}

onMounted(async () => {
  // Before the database opens: the screen must stay on even if that is slow or fails.
  updateScreenState()
  screenLock?.start()
  let opened: EventStore
  try {
    const backup = await resolveBackup()
    opened = await openEventStore(props.dbName, {
      backup,
      // Reading happens once at opening, writing with every event; the message says which one failed.
      onBackupError: () => {
        backupProblem.value = store ? 'Sicherungsdatei nicht geschrieben' : 'Sicherungsdatei nicht lesbar'
      },
    })
  } catch (error) {
    // Without a store no time can be saved; every tap now reports the error (Spec 6.2).
    rejectStore(error)
    return
  }
  if (disposed) {
    // Unmounted while the database was opening.
    opened.close()
    return
  }
  store = opened
  resolveStore(opened)
  startNetwork()
  window.addEventListener('online', onOnline)
  document.addEventListener('visibilitychange', onVisibility)
  await refresh()
  void requestPersistence()
})

onUnmounted(() => {
  disposed = true
  screenLock?.stop()
  clearTimeout(flashTimer)
  sender?.stop()
  sampler?.stop()
  window.removeEventListener('online', onOnline)
  document.removeEventListener('visibilitychange', onVisibility)
  store?.close()
})
</script>

<template>
  <main>
    <h1>RunnersDesk Zeitnahme (Test)</h1>

    <header>
      <p>{{ connected === true ? 'Verbunden' : 'Keine Verbindung' }} · {{ openTaps }} offen</p>
      <p v-if="rejectedTaps > 0" role="alert">{{ rejectedTaps }} Zeiten vom Server abgelehnt</p>
      <!-- Android app only: the time is saved, but its second copy outside the WebView is missing. -->
      <p v-if="backupProblem" role="alert">{{ backupProblem }}</p>
      <p>{{ clockLine }}</p>
      <p>{{ screenLine }}</p>
      <p>{{ nativeApp ? 'Speicher in der App' : persistent ? 'Speicher dauerhaft' : 'Speicher nicht dauerhaft' }}</p>
      <p>{{ pwaState.offlineReady ? 'Offline-Start bereit' : 'Offline-Start nicht verfügbar' }}</p>
      <p v-if="pwaState.needRefresh">Neue Version beim nächsten Öffnen</p>
    </header>

    <!-- Android app only: the page is not served by the server, so the helper names it once (ADR 0018). -->
    <form v-if="editingAddress" class="server" @submit.prevent="saveAddress">
      <label for="server-address">Adresse des Servers</label>
      <input
        id="server-address"
        v-model="addressInput"
        type="text"
        inputmode="url"
        autocomplete="off"
        autocapitalize="off"
        spellcheck="false"
        placeholder="192.168.1.20:5080"
      />
      <button type="submit">Speichern</button>
      <p v-if="addressError" role="alert">Keine gültige Adresse, zum Beispiel 192.168.1.20:5080</p>
    </form>
    <p v-else-if="nativeApp" class="server">
      Server: {{ shownAddress }}
      <button type="button" class="change-server" @click="editAddress">Server ändern</button>
    </p>

    <!-- Never disabled: fast repeated taps must all be stored. -->
    <button type="button" class="tap" :class="{ saved: savedFlash }" @click="tap">Zeit</button>
    <p v-if="tapError" role="alert">Zeit konnte nicht gespeichert werden</p>

    <!-- Android app only. Below the button like the hint after it; times are stored with or without the permission. -->
    <aside v-if="localAccessState === 'ask'" class="hint">
      <p>
        <strong>Eine Erlaubnis fehlt noch:</strong> Damit deine Zeiten beim Laptop ankommen, braucht die App Zugriff auf
        Geräte im WLAN. Das Handy fragt gleich danach, bitte dort zustimmen.
      </p>
      <button type="button" class="allow-local" @click="localAccess.request()">Weiter</button>
    </aside>
    <aside v-else-if="localAccessState !== 'ok'" class="hint">
      <p>
        <strong>Die App darf den Laptop nicht erreichen.</strong> Deine Zeiten bleiben auf dem Handy gespeichert, bis du
        den Zugriff auf Geräte im WLAN erlaubst.
      </p>
      <button v-if="localAccessState === 'refused'" type="button" class="allow-local" @click="localAccess.request()">
        Noch einmal fragen
      </button>
      <template v-else>
        <p>In den Einstellungen der App unter „Berechtigungen“ den Zugriff erlauben, dann hierher zurückkehren.</p>
        <button type="button" class="open-settings" @click="localAccess.openSettings()">Einstellungen öffnen</button>
      </template>
    </aside>

    <!-- Below the button, so that its disappearing never moves the button under a finger. -->
    <aside v-if="showHomeScreenHint" class="hint">
      <p>
        <strong>Am besten jetzt auf den Home-Bildschirm legen:</strong> im Safari-Menü auf „Teilen“ tippen, dann auf
        „Zum Home-Bildschirm“. Dort bleiben die Zeiten dauerhaft gespeichert.
      </p>
      <p>Danach nur noch das Symbol „Zeitnahme“ benutzen. Zeiten aus Safari sind dort nicht zu sehen.</p>
      <button type="button" @click="closeHomeScreenHint">Hinweis schließen</button>
    </aside>

    <ul>
      <li v-for="row in rows" :key="row.id">#{{ row.seq }} {{ row.time }} {{ row.status }}</li>
    </ul>
  </main>
</template>

<style scoped>
main {
  padding: 1rem;
}

header p {
  margin: 0.25rem 0;
}

.server input {
  display: block;
  width: 100%;
  margin: 0.25rem 0 0.5rem;
  font-size: 1.25rem;
}

.tap {
  width: 100%;
  min-height: 8rem;
  margin: 1rem 0;
  font-size: 2.5rem;
}

/* Short flash after a time is stored; also visible where the phone cannot vibrate (iPhone browser). */
.tap.saved {
  background: #1b7f3b;
  color: #fff;
}

.hint {
  padding: 0.75rem 1rem;
  border: 1px solid currentColor;
  border-radius: 0.5rem;
}

.hint p {
  margin: 0 0 0.5rem;
}

.hint button {
  min-height: 2.75rem;
  padding: 0 1rem;
}

ul {
  list-style: none;
  padding: 0;
  font-variant-numeric: tabular-nums;
}
</style>
