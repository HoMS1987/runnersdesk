<script setup lang="ts">
import { HubConnectionBuilder } from '@microsoft/signalr'
import { computed, onMounted, onUnmounted, ref } from 'vue'

/** Precision of a server time (Spec 6.4): Exact = measured clock, Approximate = estimated, Unsynced = no clock sample. */
type Precision = 'Exact' | 'Approximate' | 'Unsynced'

/** One tap as delivered by GET /api/timing/events. All times are Unix ms. */
interface TapView {
  /** Event id (UUID); the list key. */
  id: string
  /** The phone that recorded the tap. */
  deviceId: string
  /** Per-device sequence number. */
  seq: number
  /** Phone clock at the tap. */
  wallTs: number
  /** Server clock when the tap was stored. */
  receivedAt: number
  /** Tap converted to server time; null when Unsynced. */
  serverTime: number | null
  /** How reliable {@link TapView.serverTime} is. */
  precision: Precision
}

/** Per-device summary delivered with the taps. */
interface DeviceView {
  /** The phone. */
  deviceId: string
  /** Number of taps received from it. */
  tapCount: number
  /** Server clock minus phone monotonic clock in ms from the last sample (add it to a phone time to get server time); null without a sample. */
  lastOffsetMs: number | null
  /** Round trip of the last clock sample in ms. */
  lastRttMs: number | null
}

/** Answer of GET /api/timing/events. */
interface TimingOverview {
  /** All stored taps, ordered by server time, newest first (Spec 6.1). */
  taps: TapView[]
  /** One entry per phone that sent events. */
  devices: DeviceView[]
}

/**
 * The part of a SignalR connection this component uses. A small interface lets tests pass a fake
 * instead of a real server connection.
 */
export interface HubLike {
  /** Registers a handler for a server message. */
  on(method: string, handler: (...args: any[]) => void): void
  /** Registers a handler called after an automatic reconnect succeeded. */
  onreconnected(handler: () => void): void
  /** Registers a handler called when the connection is closed for good (automatic reconnect gave up or stop was called). */
  onclose(handler: () => void): void
  /** Opens the connection; rejects when the server cannot be reached. */
  start(): Promise<void>
  /** Closes the connection for good. */
  stop(): Promise<void>
}

/** Component props. */
const props = defineProps<{
  /** Creates the hub connection; defaults to the real one. Tests inject a fake. */
  connect?: () => HubLike
}>()

/** Minimum distance between two loads (Spec 6.4): many taps in a burst must not flood the server. */
const reloadIntervalMs = 1000
/** Delay before another start attempt; withAutomaticReconnect covers neither a failed first start nor a final close. */
const restartAfterMs = 5000

/** Real connection: keeps retrying forever with a delay of at most 5 s, so the list recovers when the laptop returns. */
function connectToServer(): HubLike {
  return new HubConnectionBuilder()
    .withUrl('/hubs/timing')
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (ctx) => Math.min(1000 * 2 ** ctx.previousRetryCount, 5000) })
    .build()
}

/** Last successfully loaded overview; kept while a later load fails. */
const overview = ref<TimingOverview | null>(null)
/** True after a failed load until the next successful one. */
const loadFailed = ref(false)

/** The connection; created on mount, undefined before that. */
let hub: HubLike | undefined
/** Set on unmount so late answers and timers do nothing on a page that is gone. */
let disposed = false
/** Start time of the latest load; basis of the throttle. */
let lastLoadAt = -Infinity
/** Timer for the coalesced reload; at most one is pending. */
let reloadTimer: ReturnType<typeof setTimeout> | undefined
/** Timer of the pending start retry; at most one, see scheduleRestart. */
let restartTimer: ReturnType<typeof setTimeout> | undefined
/** Counts loads so a slow, older answer cannot overwrite a newer one. */
let loadGeneration = 0

/** Fetches the overview. A failure keeps the data on screen and only raises the hint. */
async function load(): Promise<void> {
  lastLoadAt = Date.now()
  const generation = ++loadGeneration
  try {
    const response = await fetch('/api/timing/events')
    // fetch only rejects on network errors; an error status must count as failure too.
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const body = (await response.json()) as TimingOverview
    if (disposed || generation !== loadGeneration) return
    overview.value = body
    loadFailed.value = false
  } catch {
    if (disposed || generation !== loadGeneration) return
    loadFailed.value = true
  }
}

/**
 * Loads now if the last load is at least a second ago; otherwise schedules one load for the end of that
 * second. Further requests meanwhile join the pending one, so nothing is dropped and nothing is sent twice.
 */
function requestLoad(): void {
  if (disposed || reloadTimer !== undefined) return
  const wait = lastLoadAt + reloadIntervalMs - Date.now()
  if (wait <= 0) {
    void load()
    return
  }
  reloadTimer = setTimeout(() => {
    reloadTimer = undefined
    if (!disposed) void load()
  }, wait)
}

/**
 * Plans the next start attempt in 5 s. Clears a pending one first: a close while a retry is waiting would
 * otherwise start a second retry chain that keeps calling start on a live connection.
 */
function scheduleRestart(): void {
  clearTimeout(restartTimer)
  if (!disposed) restartTimer = setTimeout(startHub, restartAfterMs)
}

/** Starts the connection and, if that fails, tries again in 5 s. */
async function startHub(): Promise<void> {
  if (disposed || !hub) return
  try {
    await hub.start()
    // The load on mount ran before the connection existed, so taps stored in between sent no signal. The
    // throttle turns this into a single catch-up load at most one second after the previous one.
    requestLoad()
  } catch {
    scheduleRestart()
  }
}

onMounted(() => {
  void load()
  hub = (props.connect ?? connectToServer)()
  // The message is only a signal; the data always comes from the GET so there is one source of truth.
  hub.on('EventsStored', requestLoad)
  hub.onreconnected(requestLoad)
  // After a final close nothing reconnects by itself.
  hub.onclose(scheduleRestart)
  void startHub()
})

// Without this a closed page would keep the connection and timers alive.
onUnmounted(() => {
  disposed = true
  clearTimeout(reloadTimer)
  clearTimeout(restartTimer)
  void hub?.stop()
})

/**
 * Last 8 characters of the device id, enough to tell phones apart.
 * @remarks The ids are UUID v7: their first characters are a timestamp, so phones set up within about a minute share
 * them. The end is random and differs between phones.
 */
function shortDevice(deviceId: string): string {
  return deviceId.slice(-8)
}

/** Formats a Unix time in ms as local HH:MM:SS,s with one decimal (tenths are cut, not rounded, so 59.96 s never shows 60,0). */
function formatTime(ms: number): string {
  const d = new Date(ms)
  const two = (n: number) => String(n).padStart(2, '0')
  return `${two(d.getHours())}:${two(d.getMinutes())}:${two(d.getSeconds())},${Math.floor(d.getMilliseconds() / 100)}`
}

/** Server time column: the time, a hint when it is only estimated, or the reason it is missing. */
function formatServerTime(tap: TapView): string {
  if (tap.serverTime === null) return 'Uhr nicht abgeglichen'
  return tap.precision === 'Approximate' ? `${formatTime(tap.serverTime)} (ungenauer)` : formatTime(tap.serverTime)
}

/** Formats the clock offset in seconds with sign and German comma, as the phone does, e.g. "+0,03". */
function formatOffset(offsetMs: number): string {
  const text = (offsetMs / 1000).toFixed(2)
  // A value that rounds to zero is shown as "+0,00" rather than "-0,00".
  const signed = Number(text) === 0 ? '+0.00' : offsetMs < 0 ? text : `+${text}`
  return signed.replace('.', ',')
}

/** Summary line of one device. */
function deviceLine(device: DeviceView): string {
  const clock =
    device.lastOffsetMs === null || device.lastRttMs === null
      ? 'Uhr nicht abgeglichen'
      : `Uhr ${formatOffset(device.lastOffsetMs)} s (Laufzeit ${Math.round(device.lastRttMs)} ms)`
  return `Gerät ${shortDevice(device.deviceId)}: ${device.tapCount} Zeiten, ${clock}`
}

const hasTaps = computed(() => (overview.value?.taps.length ?? 0) > 0)
</script>

<template>
  <section>
    <h2>Zeitnahme (Test)</h2>
    <p v-if="loadFailed" role="alert">Liste konnte nicht geladen werden</p>
    <ul v-if="overview?.devices.length">
      <li v-for="device in overview.devices" :key="device.deviceId">{{ deviceLine(device) }}</li>
    </ul>
    <table v-if="hasTaps">
      <thead>
        <tr>
          <th>Gerät</th>
          <th>Nr.</th>
          <th>Zeit</th>
          <th>Handyuhr</th>
          <th>Empfangen</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="tap in overview!.taps" :key="tap.id">
          <td>{{ shortDevice(tap.deviceId) }}</td>
          <td>{{ tap.seq }}</td>
          <td>{{ formatServerTime(tap) }}</td>
          <td>{{ formatTime(tap.wallTs) }}</td>
          <td>{{ formatTime(tap.receivedAt) }}</td>
        </tr>
      </tbody>
    </table>
    <p v-else-if="overview">Noch keine Zeiten</p>
  </section>
</template>

<style scoped>
section {
  padding: 1rem;
}
td,
th {
  padding: 0.25rem 0.75rem;
  text-align: left;
}
</style>
