<script setup lang="ts">
import { HubConnectionBuilder } from '@microsoft/signalr'
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { offsetSeconds } from './i18n'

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
  /** Server clock when the phone last sent something or joined. */
  lastContactAt: number
  /** Whether the phone may send times. */
  connected: boolean
}

/** Answer of GET /api/timing/events. */
interface TimingOverview {
  /** All stored taps, ordered by server time, newest first (Spec 6.1). */
  taps: TapView[]
  /** One entry per phone that has joined or sent events. */
  devices: DeviceView[]
  /** Server clock at the answer; the clock of this computer can differ from it. */
  now: number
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

const { t, d, n } = useI18n()

/** Minimum distance between two loads (Spec 6.4): many taps in a burst must not flood the server. */
const reloadIntervalMs = 1000
/** Delay before another start attempt; withAutomaticReconnect covers neither a failed first start nor a final close. */
const restartAfterMs = 5000

/** Real connection: keeps retrying forever with a delay of at most 5 s, so the list recovers when the server returns. */
function connectToServer(): HubLike {
  return new HubConnectionBuilder()
    .withUrl('/hubs/timing')
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (ctx) => Math.min(1000 * 2 ** ctx.previousRetryCount, 5000) })
    .build()
}

/** Last successfully loaded overview; kept while a later load fails. */
const overview = ref<TimingOverview | null>(null)
/** Clock of this page when {@link overview} arrived, and now; the difference ages the last contact of a phone that went silent. */
const loadedAt = ref(0)
const pageNow = ref(0)
/** How often the age is brought up to date. */
const ageIntervalMs = 10_000
let ageTimer: ReturnType<typeof setInterval> | undefined
/** True after disconnecting a phone failed, until the next attempt. */
const disconnectFailed = ref(false)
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
    loadedAt.value = pageNow.value = Date.now()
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
  hub.on('PhonesChanged', requestLoad)
  hub.onreconnected(requestLoad)
  // After a final close nothing reconnects by itself.
  hub.onclose(scheduleRestart)
  void startHub()
  ageTimer = setInterval(() => (pageNow.value = Date.now()), ageIntervalMs)
})

// Without this a closed page would keep the connection and timers alive.
onUnmounted(() => {
  disposed = true
  clearTimeout(reloadTimer)
  clearTimeout(restartTimer)
  clearInterval(ageTimer)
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

/** Server time column: the time, a hint when it is only estimated, or the reason it is missing. */
function formatServerTime(tap: TapView): string {
  if (tap.serverTime === null) return t('live.clockUnsynced')
  const time = d(tap.serverTime, 'clock')
  return tap.precision === 'Approximate' ? t('live.approximate', { time }) : time
}

/** Summary line of one device. */
function deviceLine(device: DeviceView): string {
  const clock =
    device.lastOffsetMs === null || device.lastRttMs === null
      ? t('live.clockUnsynced')
      : t('live.clock', {
          offset: n(offsetSeconds(device.lastOffsetMs), 'offset'),
          roundTrip: Math.round(device.lastRttMs),
        })
  return t('live.device', { device: shortDevice(device.deviceId), taps: t('live.taps', device.tapCount), clock })
}

const connectedPhones = computed(() => overview.value?.devices.filter((device) => device.connected) ?? [])

/** How long ago the phone was last heard of. A connected phone reports every 10 s, so minutes mean it is out of reach. */
function lastContact(device: DeviceView): string {
  const age = overview.value!.now - device.lastContactAt + (pageNow.value - loadedAt.value)
  const minutes = Math.floor(age / 60_000)
  if (minutes < 1) return t('phones.justNow')
  return minutes < 60 ? t('phones.minutesAgo', { count: minutes }) : t('phones.hoursAgo', { count: Math.floor(minutes / 60) })
}

/** Ends the access of a phone after asking, because a wrong click would stop its times until it scans again. */
async function disconnect(device: DeviceView): Promise<void> {
  if (!window.confirm(t('phones.confirm', { device: shortDevice(device.deviceId) }))) return
  disconnectFailed.value = false
  try {
    const response = await fetch(`/api/timing/phones/${device.deviceId}`, { method: 'DELETE' })
    // 404: somebody else was faster, and the phone is disconnected as wanted.
    if (!response.ok && response.status !== 404) throw new Error(`HTTP ${response.status}`)
    requestLoad()
  } catch {
    disconnectFailed.value = true
  }
}

const hasTaps = computed(() => (overview.value?.taps.length ?? 0) > 0)
</script>

<template>
  <section v-if="overview">
    <h2>{{ t('phones.heading') }}</h2>
    <p v-if="disconnectFailed" role="alert">{{ t('phones.disconnectFailed') }}</p>
    <ul v-if="connectedPhones.length" class="phones">
      <li v-for="device in connectedPhones" :key="device.deviceId">
        {{ t('phones.phone', { device: shortDevice(device.deviceId), taps: t('live.taps', device.tapCount), contact: lastContact(device) }) }}
        <button type="button" @click="disconnect(device)">{{ t('phones.disconnect') }}</button>
      </li>
    </ul>
    <p v-else>{{ t('phones.none') }}</p>
  </section>
  <section>
    <h2>{{ t('live.heading') }}</h2>
    <p v-if="loadFailed" role="alert">{{ t('live.loadFailed') }}</p>
    <ul v-if="overview?.devices.length">
      <li v-for="device in overview.devices" :key="device.deviceId">{{ deviceLine(device) }}</li>
    </ul>
    <table v-if="hasTaps">
      <thead>
        <tr>
          <th>{{ t('live.columns.device') }}</th>
          <th>{{ t('live.columns.number') }}</th>
          <th>{{ t('live.columns.time') }}</th>
          <th>{{ t('live.columns.phoneClock') }}</th>
          <th>{{ t('live.columns.received') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="tap in overview!.taps" :key="tap.id">
          <td>{{ shortDevice(tap.deviceId) }}</td>
          <td>{{ tap.seq }}</td>
          <td>{{ formatServerTime(tap) }}</td>
          <td>{{ d(tap.wallTs, 'clock') }}</td>
          <td>{{ d(tap.receivedAt, 'clock') }}</td>
        </tr>
      </tbody>
    </table>
    <p v-else-if="overview">{{ t('live.empty') }}</p>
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
