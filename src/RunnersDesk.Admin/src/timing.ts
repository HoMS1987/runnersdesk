/**
 * The devices and their times, kept up to date for the whole interface: the frame shows how many devices are connected on
 * every page, so the connection to the server belongs to the frame and not to a single page.
 */
import { HubConnectionBuilder } from '@microsoft/signalr'
import { inject, onMounted, onUnmounted, provide, ref, type InjectionKey, type Ref } from 'vue'
import type { DeviceView } from './devices'

/** Precision of a server time (Spec 6.4): Exact = measured clock, Approximate = estimated, Unsynced = no clock sample. */
export type Precision = 'Exact' | 'Approximate' | 'Unsynced'

/** One tap as delivered by GET /api/timing/events. All times are Unix ms. */
export interface TapView {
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

/** Answer of GET /api/timing/events. */
export interface TimingOverview {
  /** All stored taps, ordered by server time, newest first (Spec 6.1). */
  taps: TapView[]
  /** One entry per phone that has joined or sent events. */
  devices: DeviceView[]
  /** Server clock at the answer; the clock of this computer can differ from it. */
  now: number
}

/**
 * The part of a SignalR connection used here. A small interface lets tests pass a fake
 * instead of a real server connection.
 */
export interface HubLike {
  /** Registers a handler for a server message. */
  on(method: string, handler: (...args: any[]) => void): void
  /** Registers a handler called when the connection is lost and is about to be tried again. */
  onreconnecting(handler: () => void): void
  /** Registers a handler called after an automatic reconnect succeeded. */
  onreconnected(handler: () => void): void
  /** Registers a handler called when the connection is closed for good (automatic reconnect gave up or stop was called). */
  onclose(handler: () => void): void
  /** Opens the connection; rejects when the server cannot be reached. */
  start(): Promise<void>
  /** Closes the connection for good. */
  stop(): Promise<void>
}

/** What the pages get from {@link useTiming}. */
export interface Timing {
  /** Last successfully loaded overview; kept while a later load fails, null before the first one. */
  overview: Readonly<Ref<TimingOverview | null>>
  /** True after a failed load until the next successful one. */
  loadFailed: Readonly<Ref<boolean>>
  /** Server clock minus the clock of this computer in ms. */
  clockAhead: Readonly<Ref<number>>
  /** True while the server tells no news. What is shown may be old then. */
  disconnected: Readonly<Ref<boolean>>
  /** Asks for a new load, for example after a change; many calls in a row become one load. */
  reload: () => void
}

const timingKey: InjectionKey<Timing> = Symbol('timing')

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

/**
 * Opens the connection while the calling component is mounted and offers the data to everything inside it.
 * @param connect Creates the hub connection. Tests pass a fake.
 * @param onSession Called when this browser may be allowed something else than before.
 */
export function provideTiming(connect: () => HubLike = connectToServer, onSession: () => void = () => {}): Timing {
  /** Last successfully loaded overview; kept while a later load fails. */
  const overview = ref<TimingOverview | null>(null)
  /** True after a failed load until the next successful one. */
  const loadFailed = ref(false)

  /** Server clock minus the clock of this computer in ms; they differ when the page is open on another computer. */
  const clockAhead = ref(0)
  /** See {@link Timing.disconnected}. */
  const disconnected = ref(false)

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
  /** Counts loads. */
  let loadGeneration = 0
  /** The load whose answer counts now. Later ones may still be on their way: at the finish line a new one starts every second, and
   * if only the last one counted, a slow server would never get to show anything. */
  let shownGeneration = 0

  /** Fetches the overview. A failure keeps the data on screen and only raises the hint. */
  async function load(): Promise<void> {
    lastLoadAt = Date.now()
    const generation = ++loadGeneration
    try {
      const response = await fetch('/api/timing/events')
      if (response.status === 401) onSession()
      // fetch only rejects on network errors; an error status must count as failure too.
      if (!response.ok) throw new Error(`HTTP ${response.status}`)
      const body = (await response.json()) as TimingOverview
      if (disposed || generation < shownGeneration) return
      shownGeneration = generation
      overview.value = body
      clockAhead.value = body.now - Date.now()
      loadFailed.value = false
    } catch {
      if (disposed || generation < shownGeneration) return
      shownGeneration = generation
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
    if (!disposed) restartTimer = setTimeout(() => startHub(true), restartAfterMs)
  }

  /**
   * Starts the connection and, if that fails, tries again in 5 s.
   * @param again Whether there was no connection for a while. The server may have been restarted then.
   */
  async function startHub(again = false): Promise<void> {
    if (disposed || !hub) return
    try {
      await hub.start()
      disconnected.value = false
      // The load on mount ran before the connection existed, so taps stored in between sent no signal. The
      // throttle turns this into a single catch-up load at most one second after the previous one.
      requestLoad()
      // A restarted server has forgotten who was signed in.
      if (again) onSession()
    } catch {
      disconnected.value = true
      scheduleRestart()
    }
  }

  onMounted(() => {
    void load()
    hub = connect()
    // The message is only a signal; the data always comes from the GET so there is one source of truth.
    hub.on('EventsStored', requestLoad)
    hub.on('DevicesChanged', requestLoad)
    hub.on('SessionChanged', onSession)
    hub.onreconnecting(() => (disconnected.value = true))
    hub.onreconnected(() => {
      disconnected.value = false
      requestLoad()
      onSession()
    })
    // After a final close nothing reconnects by itself.
    hub.onclose(() => {
      disconnected.value = true
      scheduleRestart()
    })
    void startHub()
  })

  // Without this a closed page would keep the connection and timers alive.
  onUnmounted(() => {
    disposed = true
    clearTimeout(reloadTimer)
    clearTimeout(restartTimer)
    void hub?.stop()
  })

  const timing: Timing = { overview, loadFailed, clockAhead, disconnected, reload: requestLoad }
  provide(timingKey, timing)
  return timing
}

/** The data of the surrounding {@link provideTiming}. */
export function useTiming(): Timing {
  const timing = inject(timingKey)
  if (!timing) throw new Error('useTiming needs provideTiming in a component around it')
  return timing
}
