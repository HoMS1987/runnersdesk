<script setup lang="ts">
/**
 * Raw timing screen of the phone (Spec 6.8): one large button to take a time, a list of the recorded times
 * with their stored status, and a header with connection, backlog, clock and storage information.
 *
 * Lifecycle (Spec 6.2, 6.5, 6.6): this component owns the event store, time base, sender and clock
 * sampler. It never shows a time as sent before the store says `confirmed`, and it never reloads the page.
 */
import { computed, onMounted, onUnmounted, ref, shallowRef, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import AboutDialog from './AboutDialog.vue'
import AppIcon from './AppIcon.vue'
import { offsetSeconds } from './i18n'
import JoinForm from './JoinForm.vue'
import StartChoice from './StartChoice.vue'
import { createAccess, readJoinCode, type Access, type AccessState } from './timing/access'
import { createAndroidAppCheck, visit } from './timing/androidApp'
import { buildAppLink, isAppMissing, listenForAppLinks, loadKey, loadOrder, readAppLink, removeOrder, saveKey, saveOrder, type JoinOrder } from './timing/appLink'
import { createClockSampler, createTimeBase, monoNow, type ClockOffset, type ClockSampler, type TimeBase } from './timing/clock'
import { openEventStore, type EventStatus, type EventStore, type HeldTaps, type NewEvent } from './timing/eventStore'
import { newUuid } from './timing/ids'
import { createNativeEventBackup, type EventBackup, type EventBackupPlugin } from './timing/eventBackup'
import { createTapFeedback, type TapFeedback } from './timing/feedback'
import { isHomeScreenHintClosed, rememberHomeScreenHintClosed, shouldOfferHomeScreen } from './timing/homeScreenHint'
import { createLocalNetworkAccess, isLocalServer, type LocalAccessState, type LocalNetworkAccessEnvironment } from './timing/localNetworkAccess'
import { createNetworkBinding, type NetworkBinding } from './timing/networkBinding'
import { createDeviceLog, describeError, type DeviceLog } from './timing/deviceLog'
import { createLogSender, type LogSender } from './timing/logSender'
import { clearDeviceLabel, detectDeviceKind, loadDeviceLabel, saveDeviceLabel, type DeviceLabel } from './timing/deviceLabel'
import { createProtocolCheck, type ProtocolCheck, type ProtocolState } from './timing/protocol'
import { createSender, type BatchResult, type Sender } from './timing/sender'
import { isNativeApp, loadServerAddress, saveServerAddress } from './timing/serverAddress'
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
  /** Log on the phone; tests pass a fake, otherwise it gets its own database next to the one with the times. */
  log?: DeviceLog
  /** Reports the links that open the Android app; tests pass a fake. */
  listenForLinks?: typeof listenForAppLinks
}>(), { dbName: 'runnersdesk-timing', backup: undefined, feedback: undefined, networkBinding: undefined, loadLocalAccess: undefined, log: undefined, listenForLinks: undefined })

const { t, d, n } = useI18n()

/** What happened around the times, for finding faults later (design 6.13). Never awaited while recording. */
const log: DeviceLog = props.log ?? createDeviceLog({ name: `${props.dbName}-log` })
/** Text of the log while it is shown, otherwise null. */
const logText = ref<string | null>(null)
/** Result of the last attempt to copy the log. */
const logCopied = ref<'' | 'copied' | 'copyFailed'>('')
const logField = ref<HTMLTextAreaElement>()
/** True where the phone can pass the text on to another app; browsers offer it over HTTPS only. */
const canShare = typeof navigator.share === 'function'

/** One row of the list. */
interface Row {
  /** Event id (UUID); the list key. */
  id: string
  /** Per-phone sequence number shown as "#n". */
  seq: number
  /** Phone wall time in Unix ms. */
  wallTs: number
  /** The stored status, never guessed; `held` waits for another laptop or club. */
  status: EventStatus | 'held'
}

/** The dialog behind "ⓘ". It only lies above the page; everything below keeps running. */
const about = useTemplateRef('about')

/** Taps that are for another laptop or club, and which of them to ask about; null without any. */
const held = ref<HeldTaps | null>(null)

const rows = ref<Row[]>([])
/** Taps (not clock samples) that wait for the server; the number in the header. */
const openTaps = ref(0)
/** Taps the server refused for good. */
const rejectedTaps = ref(0)
/** Taps that would be lost or late if the helper left now: also those that could not even be stored. */
const waitingTaps = computed(() => openTaps.value + (tapError.value ? unsaved.value.length : 0))
const connected = ref<boolean | null>(null)
const clockOffset = ref<ClockOffset | null>(null)
const persistent = ref(false)
/**
 * Taps on their way into the store, oldest first. Usually empty again within milliseconds; if storing fails, they stay here
 * with their times and are tried again until it works.
 */
const unsaved = shallowRef<(NewEvent & { id: string })[]>([])
/** True while taps wait here because storing failed or takes unusually long. */
const tapError = ref(false)

let store: EventStore | undefined
/** Why the database could not be opened the last time; undefined while it is being opened or open. */
let openFailure: unknown
/** The running attempt to store the waiting taps; there is only one at a time, so they keep their order. */
let storing: Promise<void> | undefined
/** Next attempt to store the waiting taps after a failure. */
let retryTimer: ReturnType<typeof setTimeout> | undefined
/** Next attempt to open the database. One of its own, because every tap replaces the other one. */
let openTimer: ReturnType<typeof setTimeout> | undefined
/** Ids of waiting taps that are in the log already. */
const loggedTaps = new Set<string>()
/** Pause between two attempts to store the waiting taps or to open the database. */
const STORE_RETRY_MS = 2000
/** How long storing may take before the helper is told. Longer than any phone needs, also right after the start. */
const STORE_SLOW_MS = 3000
/** Created at once (it needs no I/O) so a tap that arrives while the database opens still gets its time base. */
const timeBase: TimeBase = createTimeBase()
/** Counts refreshes; a slower, older refresh must not overwrite the result of a newer one. */
let refreshGeneration = 0
let sender: Sender | undefined
let sampler: ClockSampler | undefined
let logSender: LogSender | undefined
let access: Access | undefined
/** Compares the versions of phone and server; one for each server. */
let protocol: ProtocolCheck | undefined
/** Ends listening for links that open the app. */
let stopLinks: (() => void) | undefined

/** Whether the server takes times from this phone. */
const accessState = ref<AccessState>('unknown')
/** What the laptop calls this phone; null before it joined for the first time. */
const deviceLabel = ref<DeviceLabel | null>(loadDeviceLabel())
/** Shown at the top, so that the helper can tell the laptop which phone this is. */
const deviceName = computed(() =>
  deviceLabel.value ? (deviceLabel.value.name ?? t('header.device', { number: deviceLabel.value.number })) : null,
)

/** Shows and keeps a new name; the server repeats the known one with every upload. */
function onLabel(label: DeviceLabel | null): void {
  if (!label || (label.number === deviceLabel.value?.number && label.name === deviceLabel.value.name)) return
  deviceLabel.value = label
  saveDeviceLabel(label)
}

/** True once the server said that it does not know this phone or the code. */
const accessRefused = computed(() => accessState.value === 'missing' || accessState.value === 'wrongCode')
/** True inside the Android app; there the page does not come from the server (ADR 0018). */
const nativeApp = isNativeApp()

/** Whether phone and server speak the same version of the protocol. */
const protocolState = ref<ProtocolState>('ok')
/** Which text says what to do about different versions; null without any. */
const outdated = computed(() => {
  if (protocolState.value === 'ok') return null
  if (nativeApp) return protocolState.value === 'phoneOlder' ? 'app' : 'server'
  // The page comes from the server, so loading it again always helps. But that would lose times that are not even stored.
  return tapError.value ? null : 'page'
})
/** First part of the status line. */
const connectionLine = computed(() => {
  if (accessRefused.value) return t('header.noAccess')
  if (protocolState.value !== 'ok') return t('header.otherVersion')
  return connected.value === true ? t('header.connected') : t('header.disconnected')
})

/**
 * Whether the page starts without the server. Without a service worker, over plain HTTP, it never will, so the helper has to keep
 * it open. With one it only takes a moment, and a long text that gets short then would move the button.
 */
const offlineLine = computed(() => {
  if (pwaState.offlineReady) return t('header.offlineReady')
  return 'serviceWorker' in navigator ? t('header.offlineLater') : t('header.offlineUnavailable')
})

/** Set when the backup file could not be read or written; the times themselves are in IndexedDB. */
const backupProblem = ref<'' | 'write' | 'read'>('')

/** Whether the screen stays on. The Android app does that natively (MainActivity), so it never asks the WebView. */
const screenState = ref<WakeLockState>(nativeApp ? 'held' : 'waiting')
const screenLock = nativeApp
  ? undefined
  : createScreenWakeLock({ wakeLock: navigator.wakeLock, onChange: updateScreenState })

/** Copies the state of the wake lock to the screen. */
function updateScreenState(): void {
  if (!screenLock) return
  screenState.value = screenLock.state
  log.add('screen.state', screenLock.state)
}

const screenLine = computed(() => {
  if (screenState.value === 'held') return t('screen.held')
  if (screenState.value === 'waiting') return t('screen.waiting')
  return t('screen.unavailable')
})

/** True once the stored times are known; before that nobody can say whether a time was already taken. */
const listLoaded = ref(false)
/** True once it is certain that this device holds no times. */
const noTimes = computed(() => listLoaded.value && rows.value.length === 0 && waitingTaps.value === 0)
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
const showHomeScreenHint = computed(() => homeScreenOffer.value && noTimes.value)

/** Closes the hint for good on this phone. */
function closeHomeScreenHint(): void {
  homeScreenOffer.value = false
  rememberHomeScreenHintClosed()
}

/** Vibration for saved and failed taps (see feedback.ts). */
const feedback: TapFeedback =
  props.feedback ?? createTapFeedback({ nativeApp, vibrate: navigator.vibrate?.bind(navigator) })
/** Keeps the Android app on the laptop's Wi-Fi (see networkBinding.ts). */
const networkBinding: NetworkBinding = props.networkBinding ?? createNetworkBinding({ nativeApp, onError: (error) => log.add('wifi.failed', describeError(error)) })
/** Whether the helper has to allow access to the local network first (Android 17 and later). */
const localAccessState = ref<LocalAccessState>('ok')
const localAccess = createLocalNetworkAccess({
  nativeApp,
  loadPlugin: props.loadLocalAccess,
  onChange: () => {
    localAccessState.value = localAccess.state
    log.add('localAccess.state', localAccess.state)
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
/** True while the Android app shows the address form: on first start and when the helper changes the server. */
const editingAddress = ref(nativeApp && serverBase.value === null)
/** The server address as the helper typed it, without the scheme. */
const shownAddress = computed(() => serverBase.value?.replace(/^https?:\/\//, '') ?? '')
/** Set on unmount so work that finishes later does not touch a closed store. */
let disposed = false

/** True where the app is an option at all: in a browser on Android. */
const onAndroid = !nativeApp && detectDeviceKind(navigator) === 'Android'
/** The code this tab joined with, for the button that opens the Android app. */
const usedCode = ref(onAndroid ? visit.code : null)
/** Id of this phone; null until the database is open. */
const ownDeviceId = ref<string | null>(null)
/** True after the button found no app on this phone. */
const appMissing = ref(false)
/** Whether the server has the Android app to install; null until it has answered. */
const canInstallApp = ref<boolean | null>(null)
/** Asks for it. */
const appCheck = onAndroid ? createAndroidAppCheck((has) => (canInstallApp.value = has)) : undefined
/** The choice between browser and app. */
const choice = useTemplateRef('choice')
/** The app would know nothing of times that wait here, and Android soon stops a page in the background. */
const timesWait = computed(() => waitingTaps.value > 0 || !!held.value?.ask)
// Then somebody is in the middle of taking times, for example after a reload without a connection.
watch(timesWait, (wait) => wait && choice.value?.close())
/** After the choice has closed, how long a tap on the big button does not count: it is the second of a double tap or was meant for the choice. */
const CHOICE_PAUSE_MS = 500
/** When the choice closed. */
let choiceClosedAt = -Infinity
/** Address of the button that opens the Android app, or null where it is of no use. */
const appLink = computed(() => {
  if (!onAndroid || !usedCode.value || !ownDeviceId.value || accessRefused.value) return null
  return buildAppLink(
    { server: window.location.origin, code: usedCode.value, sameDeviceAs: ownDeviceId.value },
    window.location.origin + window.location.pathname,
  )
})

const clockLine = computed(() =>
  clockOffset.value
    ? t('header.clock', {
        offset: n(offsetSeconds(clockOffset.value.offsetMs), 'offset'),
        roundTrip: Math.round(clockOffset.value.rttMs),
      })
    : t('header.clockUnsynced'),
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

/** Last values written to the log, so only changes add a line. */
let loggedConnection: boolean | null = null
let loggedOffset: number | null = null
let loggedTimeBase = timeBase.id
/** Smallest change of the clock difference worth a line; normal measurements differ by a few ms. */
const OFFSET_CHANGE_MS = 100

/**
 * The server for the log. A public address names the club, so only an address in the local network is written down.
 */
function serverForLog(): string {
  const address = serverBase.value || window.location.origin
  return isLocalServer(address) ? address : new URL(address).protocol + ' public or this device'
}

/** An error text for the log; browsers may put the host name into it, which must not name the club. */
function errorForLog(text: string): string {
  const { host, hostname } = new URL(serverBase.value || window.location.origin)
  return text.replaceAll(host, 'server').replaceAll(hostname, 'server')
}

/** Notes what changed since the last report of outbox or clock sampler. */
function noteNetwork(): void {
  if (timeBase.id !== loggedTimeBase) {
    loggedTimeBase = timeBase.id
    log.add('clock.jumped')
  }
  const now = currentConnection()
  if (now !== null && now !== loggedConnection) {
    loggedConnection = now
    log.add(now ? 'connection.ok' : 'connection.lost')
  }
  const last = sampler?.last
  if (last && (loggedOffset === null || Math.abs(last.offsetMs - loggedOffset) >= OFFSET_CHANGE_MS)) {
    loggedOffset = last.offsetMs
    log.add('clock.synced', `offset ${Math.round(last.offsetMs)} ms, round trip ${Math.round(last.rttMs)} ms`)
  }
}

/** Notes uploaded taps and refusals. Clock samples go out every 10 s and would push everything else out. */
function noteBatch({ storedTaps, rejected, label, sentAgain, renumbered }: BatchResult): void {
  onLabel(label)
  if (renumbered > 0) log.add('upload.renumbered', `${renumbered} events, the server had their numbers already`)
  if (sentAgain > 0) log.add('upload.again', `${sentAgain} events, the server restored a backup`)
  if (storedTaps.length > 0) log.add('upload.done', storedTaps.map((seq) => `#${seq}`).join(' '))
  for (const r of rejected) log.add('upload.rejected', `${r.type} #${r.seq}: ${r.reason}`)
}

/**
 * Notes every failed upload. The log counts equal ones in one line, so it shows whether the phone kept trying.
 * The reason tells a server that is out of reach from one that answers with an error.
 */
function noteFailure(reason: string): void {
  log.add('upload.failed', errorForLog(reason))
}

/** Called by outbox and clock sampler after every attempt. */
function onNetworkChange(): void {
  noteNetwork()
  void refresh()
}

/** Errors nobody caught; without the log they are gone with the page. */
function onUncaught(event: ErrorEvent | PromiseRejectionEvent): void {
  log.add('app.error', errorForLog(describeError('reason' in event ? event.reason : (event.error ?? event.message))))
}

/** Shows the log as it is now. */
async function openLog(): Promise<void> {
  logCopied.value = ''
  logText.value = await log.text()
}

/** Copies the log. Over plain HTTP the clipboard is missing, so the older way through the selection follows. */
async function copyLog(): Promise<void> {
  try {
    await navigator.clipboard.writeText(logText.value ?? '')
    logCopied.value = 'copied'
  } catch {
    logField.value?.select()
    logCopied.value = document.execCommand?.('copy') ? 'copied' : 'copyFailed'
  }
}

/** Passes the log on through the share menu of the phone. */
function shareLog(): void {
  // Rejects when the helper closes the menu, which is no fault.
  navigator.share({ title: 'RunnersDesk', text: logText.value ?? '' }).catch(() => {})
}

/** The access changed: show it, and send what is waiting once there is access. */
function onAccessChange(): void {
  const before = accessState.value
  accessState.value = access?.state ?? 'unknown'
  log.add('access.state', accessState.value)
  // The form for the right code is on the page below the choice.
  if (accessState.value === 'wrongCode') {
    choice.value?.close()
    rememberCode(null)
  }
  // The code has done its job or never will. Removed, so that neither a bookmark nor a reload uses it again.
  if (accessState.value === 'ok' || accessState.value === 'wrongCode') {
    if (nativeApp) setOrder(null)
    else if (readJoinCode(window.location.hash)) clearHash()
  }
  // From 'unknown' the access was there all along, and nothing had to wait for it.
  if (accessState.value === 'ok' && before !== 'unknown') void onAccessGranted()
}

/** Sends and measures as soon as there is access. */
async function onAccessGranted(): Promise<void> {
  const current = sampler
  sender?.trigger()
  // This can be a measurement that began without access and was refused; then the screen would say "no connection" until
  // the next regular one.
  await current?.sampleNow()
  if (current?.lastOk === false) await current.sampleNow()
  await refresh()
}

/** Removes what the QR code or the way back from the app put behind the address of the page. */
function clearHash(): void {
  history.replaceState(history.state, '', window.location.pathname + window.location.search)
}

/**
 * Lets the helper choose between browser and app, if the QR code or the way back from a missing app has opened this page. Only at the
 * start and not when the code comes into a page that is in use: somebody could be about to take a time.
 */
function offerChoice(): void {
  const { hash } = window.location
  if (onAndroid && !visit.timesTaken && (readJoinCode(hash) || isAppMissing(hash))) void choice.value?.open('choice')
}

/** Keeps the code for the button that opens the app, or forgets it. */
function rememberCode(code: string | null): void {
  usedCode.value = code
  if (onAndroid) visit.code = code
}

/** The choice has closed, by the helper or by itself. */
function onChoiceClosed(): void {
  choiceClosedAt = monoNow()
}

/**
 * Joins with the code from the address, if there is one. Also runs when the QR code opens the page that is already open.
 * @param change Set if the address changed while the page was open. At the start offerChoice() has decided about the dialog.
 */
function joinFromAddress(change?: HashChangeEvent): void {
  if (isAppMissing(window.location.hash)) {
    appMissing.value = true
    clearHash()
    if (change && canInstallApp.value && !timesWait.value) void choice.value?.open('install')
  }
  const code = readJoinCode(window.location.hash)
  if (code) joinInBrowser(code)
}

/** Joins with a code and remembers it for the button that opens the app. */
function joinInBrowser(code: string): void {
  rememberCode(code)
  // The app may have been installed since.
  appMissing.value = false
  appCheck?.ask()
  void leaveServer()
  access?.join(code)
}

/**
 * To be called before the phone joins or changes the address: that can be at another club, and what waits for the one before
 * must not go there without a question.
 */
async function leaveServer(): Promise<void> {
  try {
    await store?.leaveServer()
  } catch (error) {
    // Joining matters more: without it nothing goes out at all.
    log.add('storage.failed', describeError(error))
  }
}

/** After an answer, how long a tap does not count as one for the next question; nobody reads faster than that. */
const HELD_PAUSE_MS = 1000

/** When the last question was answered, on the monotonic clock. */
let heldAnsweredAt = -Infinity

/** Does what the helper decided about the times for another laptop or club. */
async function decideHeld(send: boolean): Promise<void> {
  const day = held.value?.ask?.day
  if (!store || day === undefined) return
  // The question about another day comes at once and has its buttons in the same place, so a double tap would answer both.
  if (monoNow() - heldAnsweredAt < HELD_PAUSE_MS) return
  heldAnsweredAt = monoNow()
  try {
    await (send ? store.takeOverHeld(day) : store.keepHeld(day))
    log.add(send ? 'upload.takenOver' : 'upload.kept')
  } catch (error) {
    // The question stays on the page, so the helper can answer it again.
    log.add('storage.failed', describeError(error))
  }
  await refresh()
  sender?.trigger()
}

/** Joins with what the helper typed; in the app that can also be just another address. */
function joinByHand(server: string | null, code: string): void {
  if (server === null) joinInBrowser(code)
  else useServer(server, code ? { server, code } : null)
}

/** The code that waits for the laptop (Android app only). */
let order: JoinOrder | null = nativeApp ? loadOrder() : null

/** True from a change of the server until the store knows about it; the link can come before the database is open. */
let moved = false

/** Keeps the code until the server has answered: the phone may be in another Wi-Fi yet, and the app may be closed. */
function setOrder(next: JoinOrder | null): void {
  order = next
  keep(() => (next ? saveOrder(next) : removeOrder()))
}

/** Writes to the storage of the app. A failure only matters after the next start, so the app goes on without it. */
function keep(write: () => void): void {
  try {
    write()
  } catch (error) {
    log.add('storage.failed', describeError(error))
  }
}

/** The app was opened with a link. It wins over everything typed before, because the helper has just scanned. */
function onAppLink(link: string): void {
  const next = readAppLink(link)
  log.add('app.link', next ? 'join' : 'unusable')
  if (next) useServer(next.server, next)
}

/**
 * Talks to this server from now on (Android app only).
 *
 * @param next The code to join with; null keeps the access the app may already have.
 */
function useServer(server: string, next: JoinOrder | null): void {
  keep(() => saveServerAddress(server))
  setOrder(next)
  if (server !== serverBase.value) {
    deviceLabel.value = null
    keep(clearDeviceLabel)
  }
  serverBase.value = server
  editingAddress.value = false
  moved = true
  startNetwork()
  void refresh()
}

/** Reloads list, counts and live values from the store and the helpers. */
async function refresh(): Promise<void> {
  if (disposed || !store) return
  const generation = ++refreshGeneration
  try {
    const [events, waiting] = await Promise.all([store.list(), store.held()])
    // Disposed, or a newer refresh has started meanwhile and will deliver fresher data.
    if (disposed || generation !== refreshGeneration) return
    // Only taps are listed and counted; clock samples are internal events the runner does not need to see.
    const taps = events.filter((e) => e.type === 'Tap')
    const heldIds = new Set(waiting.taps.map((e) => e.id))
    rows.value = taps.map((e) => ({ id: e.id, seq: e.seq, wallTs: e.wallTs, status: heldIds.has(e.id) ? 'held' : e.status }))
    listLoaded.value = true
    if (heldIds.size > 0 && !held.value) log.add('upload.held', `${heldIds.size} times are for another server`)
    held.value = heldIds.size > 0 ? waiting : null
    openTaps.value = rows.value.filter((r) => r.status === 'saved').length
    rejectedTaps.value = taps.filter((e) => e.status === 'rejected').length
    connected.value = currentConnection()
    clockOffset.value = sampler?.last ?? null
  } catch {
    // The store may be closing while a late callback arrives; the next refresh shows the truth.
  }
}

/** How long after a finger or mouse button on the big button a click still belongs to it. */
const CLICK_AFTER_PRESS_MS = 1000
/** When a finger or mouse button was last put on the big button or lifted from it. */
let lastPointerAt = -Infinity

/**
 * Takes the time at the moment the finger comes down. A phone reports no click if the finger slips a little before it is
 * lifted, so that time would be lost; besides, the runner crosses the line when the helper presses, not when they let go.
 * @param event The finger, pen or mouse button. Only the main button of a mouse counts.
 */
function onPress(event: PointerEvent): void {
  if (event.button !== 0) return
  lastPointerAt = monoNow()
  void tap()
}

/** Remembers when the finger was lifted, because after a long press the click comes only then. */
function onRelease(): void {
  lastPointerAt = monoNow()
}

/**
 * Takes the time for whoever uses the keyboard or a screen reader. A click after a finger has its time already.
 * @param event The click; `detail` is 0 if it comes from the keyboard.
 */
function onClick(event: MouseEvent): void {
  if (event.detail > 0 && monoNow() - lastPointerAt < CLICK_AFTER_PRESS_MS) return
  void tap()
}

/**
 * Records a time. Storing comes first and the network is never awaited, so a slow or missing
 * server cannot delay or lose a tap (Spec 6.2).
 */
async function tap(): Promise<void> {
  // Once somebody has taken times, a real one must not get lost; one too many does less harm. The times on the device count as well,
  // because scanning the code again opens a new tab. The tab knows of a time that is only now being stored.
  if (monoNow() - choiceClosedAt < CHOICE_PAUSE_MS && noTimes.value && !visit.timesTaken) return
  // Everything that belongs to the moment of the tap comes first and without waiting. The time base is checked here as well:
  // after the phone slept, the finger can be faster than the event that reports the page as visible.
  const slept = timeBase.checkJump()
  const event = { id: newUuid(), type: 'Tap' as const, timeBase: timeBase.id, monoTs: monoNow(), wallTs: Date.now(), payload: null }
  unsaved.value = [...unsaved.value, event]
  if (onAndroid) visit.noteTime()
  // The new time base has no measurement yet, and without one the time is less exact.
  if (slept) void sampler?.sampleNow()
  // A database can also hang without an error.
  setTimeout(() => {
    if (disposed || !unsaved.value.includes(event)) return
    tapError.value = true
    noteUnsaved(new Error('Storing takes too long.'))
  }, STORE_SLOW_MS)
  await storeTaps()
}

/** Moves the waiting taps into the store. After a failure they stay, and it tries again by itself. */
async function storeTaps(): Promise<void> {
  // While the database is being opened, the taps wait; openStore() comes back here.
  if (!store && openFailure === undefined) return
  // The running attempt takes a new tap as well, because it goes on until none is left.
  if (storing) return storing
  storing = moveTaps().finally(() => (storing = undefined))
  await storing
  if (tapError.value || disposed) return
  // Made after the attempt had looked for the last time.
  if (unsaved.value.length > 0) return storeTaps()
  // Only after the attempt has ended: reading the list takes a while, and a tap made meanwhile needs an attempt of its own.
  await refresh()
  sender?.trigger()
}

/** One attempt of {@link storeTaps}, up to the first failure. */
async function moveTaps(): Promise<void> {
  clearTimeout(retryTimer)
  while (unsaved.value[0] && !disposed) {
    const next = unsaved.value[0]
    try {
      if (!store) throw openFailure
      await store.record(next)
    } catch (error) {
      if (disposed) return
      noteUnsaved(error)
      tapError.value = true
      if (store) retryTimer = setTimeout(() => void storeTaps(), STORE_RETRY_MS)
      return
    }
    unsaved.value = unsaved.value.slice(1)
    if (loggedTaps.delete(next.id)) log.add('tap.savedLater', new Date(next.wallTs).toISOString())
    // Only now, with the time durable: the helper feels and sees that this tap counted.
    feedback.saved()
    flashSaved()
  }
  tapError.value = false
}

/**
 * Signals taps that could not be stored, each once, and writes their times to the log, so that they are not lost with the page.
 */
function noteUnsaved(error: unknown): void {
  const news = unsaved.value.filter((e) => !loggedTaps.has(e.id))
  if (news.length === 0) return
  feedback.failed()
  for (const e of news) {
    loggedTaps.add(e.id)
    // A line of its own for each, because the log cuts long ones.
    log.add('tap.failed', `${new Date(e.wallTs).toISOString()}: ${describeError(error)}`)
  }
}

/** Asks before the page is closed or loaded again while times exist only here. Not every browser does. */
function onBeforeUnload(event: BeforeUnloadEvent): void {
  if (unsaved.value.length > 0) event.preventDefault()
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
  logSender?.stop()
  access?.stop()
  logSender = undefined
  access = undefined
  sender = undefined
  sampler = undefined
  // Before the first request, so that it already takes the right way.
  networkBinding.useServer(serverBase.value || null)
  localAccess.useServer(serverBase.value || null)
  if (!store || serverBase.value === null) return
  const baseUrl = serverBase.value
  // Before anything reads from the store, so that nothing goes out in between.
  if (moved || order) void leaveServer()
  moved = false
  // Another server: its connection and clock are news again.
  loggedConnection = null
  loggedOffset = null
  log.add('server.set', serverForLog())
  const { deviceId } = store
  ownDeviceId.value = deviceId
  accessState.value = 'unknown'
  protocolState.value = 'ok'
  const check = createProtocolCheck(() => {
    // A late answer of the server before says nothing about this one.
    if (protocol !== check) return
    protocolState.value = check.state
    log.add('protocol.state', check.state)
  })
  protocol = check
  const appKey = nativeApp ? { current: loadKey(baseUrl), save: (key: string) => keep(() => saveKey(baseUrl, key)) } : undefined
  access = createAccess({ deviceId, kind: detectDeviceKind(navigator), baseUrl, onChange: onAccessChange, onLabel, appKey, protocol })
  const { fetch } = access
  sender = createSender({ store, baseUrl, fetch, protocol, onChange: onNetworkChange, onBatch: noteBatch, onFailure: noteFailure })
  sampler = createClockSampler({ store, timeBase, sender, baseUrl, fetch, onChange: onNetworkChange })
  // The log goes last: only while the server answers and no time is waiting. Clock measurements do not count: one is made every
  // few seconds, and whether it is just on its way when the log asks would be luck.
  const maySend = async () => currentConnection() === true && !(await store!.pending(Infinity)).some((e) => e.type === 'Tap')
  logSender = createLogSender({ log, deviceId, maySend, baseUrl, fetch })
  // Events left 'saved' by an earlier session or tapped before the address was known go out now, even if
  // nothing is tapped and the clock endpoint fails.
  sender.trigger()
  if (!nativeApp) return joinFromAddress()
  const { join } = access
  const waiting = order
  // By then the helper may have chosen another server.
  if (waiting?.server === baseUrl) join(waiting.code, waiting.sameDeviceAs)
}

/** The network came back: send what is open and measure the clock again (the sampler checks the time base itself). */
function onOnline(): void {
  sender?.trigger()
  void sampler?.sampleNow().then(refresh)
}

/** Returning to the page may follow a suspended phone; check the clock base at once, then measure (Spec 6.5). */
function onVisibility(): void {
  log.add(document.visibilityState === 'visible' ? 'app.visible' : 'app.hidden')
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
      log.add('storage.persistence', persistent.value ? 'granted' : 'refused')
    }
  } catch {
    // Not granted counts as not permanent; the times are still saved.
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
  log.add('app.started', `${__APP_VERSION__}, ${nativeApp ? 'app' : 'browser'}, ${navigator.userAgent}`)
  window.addEventListener('error', onUncaught)
  window.addEventListener('unhandledrejection', onUncaught)
  // Before the database opens: the screen must stay on even if that is slow or fails.
  updateScreenState()
  screenLock?.start()
  if (nativeApp) {
    // Before the database opens, so that the first request already goes to the server of the link.
    ;(props.listenForLinks ?? listenForAppLinks)(onAppLink).then(
      (stop) => (disposed ? stop() : (stopLinks = stop)),
      (error: unknown) => log.add('app.linkFailed', describeError(error)),
    )
  }
  window.addEventListener('beforeunload', onBeforeUnload)
  // At once, so that it does not come up under a finger later.
  offerChoice()
  appCheck?.ask()
  await openStore()
})

/** Opens the database and starts everything that needs it. Tries again until it works, because no time can be saved without it. */
async function openStore(): Promise<void> {
  let opened: EventStore
  try {
    const backup = await resolveBackup()
    opened = await openEventStore(props.dbName, {
      backup,
      // Reading happens once at opening, writing with every event; the message says which one failed.
      onBackupError: (error) => {
        backupProblem.value = store ? 'write' : 'read'
        log.add('backup.failed', `${backupProblem.value}: ${describeError(error)}`)
      },
    })
  } catch (error) {
    if (disposed) return
    // Without a store no time can be saved; every tap now reports the error (Spec 6.2).
    if (openFailure === undefined) log.add('storage.failed', describeError(error))
    openFailure = error ?? new Error('The database could not be opened.')
    await storeTaps()
    openTimer = setTimeout(() => void openStore(), STORE_RETRY_MS)
    return
  }
  if (disposed) {
    // Unmounted while the database was opening.
    opened.close()
    return
  }
  store = opened
  openFailure = undefined
  startNetwork()
  window.addEventListener('online', onOnline)
  window.addEventListener('hashchange', joinFromAddress)
  document.addEventListener('visibilitychange', onVisibility)
  await storeTaps()
  await refresh()
  void requestPersistence()
}

onUnmounted(() => {
  disposed = true
  stopLinks?.()
  appCheck?.stop()
  screenLock?.stop()
  clearTimeout(flashTimer)
  clearTimeout(retryTimer)
  clearTimeout(openTimer)
  sender?.stop()
  sampler?.stop()
  logSender?.stop()
  access?.stop()
  window.removeEventListener('online', onOnline)
  window.removeEventListener('hashchange', joinFromAddress)
  document.removeEventListener('visibilitychange', onVisibility)
  window.removeEventListener('beforeunload', onBeforeUnload)
  window.removeEventListener('error', onUncaught)
  window.removeEventListener('unhandledrejection', onUncaught)
  log.close()
  store?.close()
})
</script>

<template>
  <main>
    <header>
      <div class="bar">
        <h1>{{ t('heading') }}</h1>
        <button type="button" class="open-about" :aria-label="t('about.title')" aria-haspopup="dialog" @click="about?.open()"><AppIcon name="info" /></button>
      </div>
      <p v-if="deviceName" class="device">{{ deviceName }}</p>
      <p class="connection">{{ connectionLine }} · {{ t('header.open', { count: waitingTaps }) }}</p>
      <p v-if="held && !held.ask" class="kept">{{ t('header.kept', held.taps.length) }}</p>
      <p v-if="rejectedTaps > 0" role="alert">{{ t('header.rejected', rejectedTaps) }}</p>
      <!-- Android app only: the time is saved, but its second copy outside the WebView is missing. -->
      <p v-if="backupProblem" role="alert">{{ t(`backup.${backupProblem}`) }}</p>
      <p>{{ clockLine }}</p>
      <p>{{ screenLine }}</p>
      <p>{{ nativeApp ? t('storage.app') : persistent ? t('storage.persistent') : t('storage.temporary') }}</p>
      <p>{{ offlineLine }}</p>
      <p v-if="pwaState.needRefresh">{{ t('header.newVersion') }}</p>
    </header>

    <!-- Android app only: the page is not served by the server, so the helper names it once (ADR 0018). -->
    <JoinForm
      v-if="editingAddress"
      :address="shownAddress"
      :wrong-code="false"
      :explanation="t('join.explainApp')"
      :focus="serverBase !== null"
      @join="joinByHand"
    />
    <p v-else-if="nativeApp" class="server">
      {{ t('server.current', { address: shownAddress }) }}
      <button type="button" class="change-server" @click="editingAddress = true">{{ t('server.change') }}</button>
    </p>

    <!-- Never disabled: fast repeated taps must all be stored. -->
    <button
      type="button"
      class="tap"
      :class="{ saved: savedFlash }"
      @pointerdown="onPress"
      @pointerup="onRelease"
      @pointercancel="onRelease"
      @click="onClick"
    >
      {{ t('tap.button') }}
    </button>
    <!-- With the times, so that the helper can write them down if it lasts. -->
    <p v-if="tapError" role="alert" class="unsaved">
      {{ t('tap.failed', { times: unsaved.map((e) => d(e.wallTs, 'clock')).join(', ') }, unsaved.length) }}
    </p>

    <!-- Below the button as well. New times go out meanwhile, so nobody has to answer in the middle of a race. -->
    <aside v-if="held?.ask" class="hint held" role="status">
      <p>
        {{ t('held.text', { from: d(held.ask.taps[0].wallTs, 'dayAndTime'), to: d(held.ask.taps.at(-1)!.wallTs, 'timeOfDay') }, held.ask.taps.length) }}
      </p>
      <button type="button" class="send-held" @click="decideHeld(true)">{{ t('held.send') }}</button>
      <button type="button" class="keep-held" @click="decideHeld(false)">{{ t('held.keep') }}</button>
      <p class="afterwards">{{ t('held.afterwards') }}</p>
    </aside>

    <!-- After the question, so that its buttons stay in their place as well. Times are taken and stored all the same. -->
    <aside v-if="outdated" class="hint outdated" role="status">
      <p>
        <strong>{{ t(`protocol.${outdated}Title`) }}</strong> {{ t(`protocol.${outdated}`) }}
      </p>
      <p>{{ t('protocol.goOn') }}</p>
    </aside>

    <!-- Below the button, so that a phone losing its access in the middle of a race does not move the button. -->
    <JoinForm
      v-if="accessRefused && !editingAddress"
      :address="nativeApp ? shownAddress : undefined"
      :wrong-code="accessState === 'wrongCode'"
      :explanation="t('join.explain')"
      @join="joinByHand"
    />

    <!-- Browser on Android only: the QR code always opens the browser first. For whoever has chosen the browser and changes their mind. -->
    <aside v-if="appLink || appMissing" class="hint">
      <p v-if="timesWait">{{ t('openApp.waiting') }}</p>
      <template v-else>
        <p v-if="appMissing" role="status">{{ t('openApp.missing') }}</p>
        <template v-else>
          <p>{{ t('openApp.text') }}</p>
          <a class="open-app" :href="appLink!">{{ t('openApp.button') }}</a>
        </template>
        <button v-if="canInstallApp" type="button" class="install-app" @click="choice?.open('install')">{{ t('choice.install') }}</button>
      </template>
    </aside>

    <!-- Android app only. Below the button like the hint after it; times are stored with or without the permission. -->
    <aside v-if="localAccessState === 'ask'" class="hint">
      <p>
        <strong>{{ t('localAccess.askTitle') }}</strong> {{ t('localAccess.askText') }}
      </p>
      <button type="button" class="allow-local" @click="localAccess.request()">{{ t('localAccess.continue') }}</button>
    </aside>
    <aside v-else-if="localAccessState !== 'ok'" class="hint">
      <p>
        <strong>{{ t('localAccess.refusedTitle') }}</strong> {{ t('localAccess.refusedText') }}
      </p>
      <button v-if="localAccessState === 'refused'" type="button" class="allow-local" @click="localAccess.request()">
        {{ t('localAccess.askAgain') }}
      </button>
      <template v-else>
        <p>{{ t('localAccess.settingsText') }}</p>
        <button type="button" class="open-settings" @click="localAccess.openSettings()">{{ t('localAccess.openSettings') }}</button>
      </template>
    </aside>

    <!-- Below the button, so that its disappearing never moves the button under a finger. -->
    <aside v-if="showHomeScreenHint" class="hint">
      <p>
        <strong>{{ t('homeScreen.title') }}</strong> {{ t('homeScreen.text') }}
      </p>
      <p>{{ t('homeScreen.afterwards') }}</p>
      <button type="button" @click="closeHomeScreenHint">{{ t('homeScreen.close') }}</button>
    </aside>

    <ul>
      <li v-for="row in rows" :key="row.id">#{{ row.seq }} {{ d(row.wallTs, 'clock') }} {{ t(`eventStatus.${row.status}`) }}</li>
    </ul>

    <!-- At the very end, so that it never moves the button and is not hit by accident. -->
    <button v-if="logText === null" type="button" class="open-log" @click="openLog">{{ t('log.open') }}</button>
    <section v-else class="hint log">
      <p>{{ t('log.about') }}</p>
      <textarea ref="logField" readonly rows="12" :aria-label="t('log.text')" :value="logText"></textarea>
      <button v-if="canShare" type="button" class="share-log" @click="shareLog">{{ t('log.share') }}</button>
      <button type="button" class="copy-log" @click="copyLog">{{ t('log.copy') }}</button>
      <button type="button" class="close-log" @click="logText = null">{{ t('log.close') }}</button>
      <p v-if="logCopied" role="status">{{ t(`log.${logCopied}`) }}</p>
    </section>

    <StartChoice v-if="onAndroid" ref="choice" :app-link="appLink" :can-install="canInstallApp === true" :app-missing="appMissing" @download="appMissing = false" @closed="onChoiceClosed" />
    <AboutDialog ref="about" :server-base="serverBase" />
  </main>
</template>

<style scoped>
main {
  padding: 1rem;
}

.bar {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 0.5rem;
}

.bar h1 {
  margin: 0 0 1rem;
}

.open-about {
  display: grid;
  flex: none;
  place-items: center;
  width: 44px;
  height: 44px;
  padding: 0;
  border: 0;
  border-radius: 8px;
  background: var(--surface);
  color: var(--text);
}

header p {
  margin: 0.25rem 0;
}

.device {
  font-weight: bold;
}

.tap {
  width: 100%;
  min-height: 8rem;
  margin: 1rem 0;
  font-size: 2.5rem;
  /* Two fast taps are two times, never a zoom. A slipping finger does not scroll the button away under the next one. */
  touch-action: none;
  /* A finger that rests on the button marks no text and opens no menu. */
  user-select: none;
  -webkit-user-select: none;
  -webkit-touch-callout: none;
}

/* Short flash after a time is stored; also visible where the phone cannot vibrate (iPhone browser). */
.tap.saved {
  background: #1b7f3b;
  color: #fff;
}

.unsaved {
  padding: 0.75rem 1rem;
  border-radius: 0.5rem;
  background: var(--warning-surface);
  color: var(--warning-text);
  font-weight: bold;
}

.hint {
  padding: 0.75rem 1rem;
  border: 1px solid currentColor;
  border-radius: 0.5rem;
}

.hint p {
  margin: 0 0 0.5rem;
}

/* Room between two buttons, also when they wrap. */
.held button,
.open-app,
.hint .install-app {
  margin: 0 0.5rem 0.5rem 0;
}

.held .afterwards {
  margin: 0;
}

.hint button {
  min-height: 2.75rem;
  padding: 0 1rem;
}

/* A link, because only a tap on one reliably opens another app; it looks like the buttons around it. */
.open-app {
  display: inline-block;
  padding: 0.5rem 1rem;
  border: 1px solid currentColor;
  border-radius: 0.25rem;
  color: inherit;
  text-decoration: none;
}

/* Long lines wrap; 16px or more keeps the iPhone from zooming in on a tap. */
.log textarea {
  box-sizing: border-box;
  width: 100%;
  font-size: 1rem;
}

.log button {
  margin: 0 0.5rem 0.5rem 0;
}

ul {
  list-style: none;
  padding: 0;
  font-variant-numeric: tabular-nums;
}
</style>
