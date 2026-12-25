import type { ClockSamplePayload } from './contract'
import type { EventStore } from './eventStore'
import { newUuid } from './ids'
import type { Sender } from './sender'
import { apiUrl } from './serverAddress'

/** Path of the clock endpoint; relative in the browser, prefixed with the server address in the Android app. */
const CLOCK_URL = '/api/clock'

/**
 * Longest time one clock request may take. A request that hangs would block the sampler, so after
 * this time it is aborted and counts as a failed measurement.
 */
const REQUEST_TIMEOUT_MS = 5000

/** Time between two measurements while the page runs (Spec 6.5). */
const SAMPLE_INTERVAL_MS = 10_000

/**
 * The monotonic and the wall clock may differ by at most this much between two checks before the
 * time base is regarded as broken (Spec 6.5). Normal drift over a few seconds is far below it.
 * The same limit applies inside one measurement request, see {@link measure}.
 */
const JUMP_THRESHOLD_MS = 1000

/** The two phone clocks; injectable so tests can move them by hand. */
export interface Clock {
  /** Monotonic time in ms on the Unix scale; never runs backwards, may stand still while the tab sleeps. */
  mono(): number
  /** Wall clock time in ms (`Date.now()`); follows the system clock and can jump. */
  wall(): number
}

/**
 * Monotonic phone time in ms, shifted to the Unix scale.
 *
 * @remarks `performance.now()` alone starts at 0 on page load; adding `timeOrigin` makes values
 * comparable in size with `Date.now()` and with the server's Unix times (Spec 6.5).
 */
export function monoNow(): number {
  return performance.timeOrigin + performance.now()
}

/** The default clocks of the browser. */
const systemClock: Clock = { mono: monoNow, wall: () => Date.now() }

/** Identity of one stretch of the monotonic clock (Spec 6.1, 6.5). */
export interface TimeBase {
  /** UUID of the current time base; changes when {@link TimeBase.checkJump} detects a stopped clock. */
  readonly id: string
  /**
   * Compares how far the monotonic and the wall clock moved since the previous call (or creation).
   *
   * @returns true if they differ by more than 1000 ms; then a new `id` has been assigned, because
   * `monoTs` values before and after are no longer comparable.
   */
  checkJump(): boolean
}

/**
 * Creates the time base of this page load.
 *
 * @remarks
 * Browsers may freeze the monotonic clock while the tab is in the background or the phone sleeps,
 * while the wall clock keeps running. The app calls `checkJump` on `visibilitychange`, and the clock
 * sampler calls it before every measurement, so a timer that fires on wake before `visibilitychange`
 * cannot carry a pre-freeze base. This module never listens to window events itself (Spec 6.5).
 * @param clock Clocks to read; defaults to the browser's.
 */
export function createTimeBase(clock: Clock = systemClock): TimeBase {
  let id = newUuid()
  // Reference point: both clocks read at the same moment, moved forward on every check.
  let lastMono = clock.mono()
  let lastWall = clock.wall()

  return {
    get id() {
      return id
    },
    checkJump() {
      const mono = clock.mono()
      const wall = clock.wall()
      const drift = Math.abs(mono - lastMono - (wall - lastWall))
      // Always move the reference, so one jump is reported once and not on every later check.
      lastMono = mono
      lastWall = wall
      if (drift > JUMP_THRESHOLD_MS) {
        id = newUuid()
        return true
      }
      return false
    },
  }
}

/** True for a finite number; NaN, Infinity and non-numbers are refused. */
const isFiniteNumber = (value: unknown): value is number => typeof value === 'number' && Number.isFinite(value)

/**
 * Measures the clock of the server with one round trip (Spec 6.5).
 *
 * @remarks
 * `t0` and `w0` are read right before the request, `t3` and `w3` right after the response body was
 * read, so they bracket as little unrelated work as possible. The server echoes `t0`; a different
 * value means the answer belongs to another request and is refused.
 * @param fetchFn HTTP function; defaults to `globalThis.fetch`. Tests inject a stub.
 * @param clock Clocks to read; defaults to the browser's.
 * @param baseUrl Server address in the Android app; `''` (the default) keeps the call relative to the page.
 * If the monotonic clock stood still (or the wall clock jumped) during the request, the two clocks
 * differ by more than 1000 ms between t0 and t3; the sample is refused because its round trip is
 * meaningless.
 * @throws If the request fails or times out, the status is not 2xx, the body is malformed, or the
 * clocks moved apart during the request.
 */
export async function measure(
  fetchFn?: typeof fetch,
  clock: Clock = systemClock,
  baseUrl = '',
): Promise<ClockSamplePayload> {
  // Resolved at call time so a test that replaces globalThis.fetch later still works.
  const doFetch: typeof fetch = fetchFn ?? ((...args) => globalThis.fetch(...args))

  const controller = new AbortController()
  const timeout = setTimeout(() => controller.abort(new Error('The clock request timed out.')), REQUEST_TIMEOUT_MS)
  // Racing against the abort also frees us from a fetch that ignores its signal.
  const aborted = new Promise<never>((_, reject) => {
    controller.signal.addEventListener('abort', () => reject(controller.signal.reason ?? new Error('Aborted.')))
  })
  aborted.catch(() => {})

  try {
    return await Promise.race([
      (async () => {
        const t0 = clock.mono()
        const w0 = clock.wall()
        const response = await doFetch(apiUrl(baseUrl, CLOCK_URL), {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ t0 }),
          signal: controller.signal,
        })
        if (!response.ok) throw new Error(`The server answered with HTTP ${response.status}.`)
        const body = (await response.json()) as { t0?: unknown; t1?: unknown; t2?: unknown; serverBase?: unknown } | null
        // Take t3/w3 straight after the body is read: later work must not count as network time.
        const t3 = clock.mono()
        const w3 = clock.wall()
        if (!body || !isFiniteNumber(body.t0) || !isFiniteNumber(body.t1) || !isFiniteNumber(body.t2)) {
          throw new Error('The server answered with an unexpected body.')
        }
        if (body.t0 !== t0) throw new Error('The server answered a different request.')
        // Freeze inside one request: if the clocks moved apart meanwhile, t3 - t0 is no network time.
        if (Math.abs(w3 - w0 - (t3 - t0)) > JUMP_THRESHOLD_MS) {
          throw new Error('The clocks moved apart during the request.')
        }
        const payload: ClockSamplePayload = { t0, t1: body.t1, t2: body.t2, t3, w0, w3 }
        // A server of an earlier version sends none; the measurement is good all the same.
        if (typeof body.serverBase === 'string') payload.serverBase = body.serverBase
        return payload
      })(),
      aborted,
    ])
  } finally {
    clearTimeout(timeout)
  }
}

/** Options of {@link createClockSampler}. */
export interface ClockSamplerOptions {
  /** Where samples are stored as `ClockSample` events. */
  store: EventStore
  /** Time base of this page; its id is stored with each sample. */
  timeBase: TimeBase
  /** Outbox that is triggered after each stored sample so it goes to the server. */
  sender: Sender
  /** HTTP function; defaults to `globalThis.fetch`. */
  fetch?: typeof fetch
  /** Clocks to read; defaults to the browser's. */
  clock?: Clock
  /** Called after every finished measurement, successful or failed, so the screen can refresh. */
  onChange?: () => void
  /** Server address in the Android app; omitted in the browser, where calls stay relative to the page. */
  baseUrl?: string
}

/** Latest measurement result. */
export interface ClockOffset {
  /** Server time minus phone monotonic time, in ms (add it to a phone `monoTs` to get server time). */
  offsetMs: number
  /** Network time of the round trip without the server's own processing, in ms. */
  rttMs: number
}

/** Takes clock measurements regularly and records them as events (Spec 6.5). */
export interface ClockSampler {
  /**
   * Measures now, stores the sample and triggers the sender. Never throws.
   *
   * @remarks A call while a measurement runs under the same time base returns that measurement's
   * promise. Under a different time base (after `checkJump` returned true) the running result will
   * be discarded, so a new measurement is chained after it; still only one request runs at a time
   * (Spec 6.5: a new time base is measured at once).
   */
  sampleNow(): Promise<void>
  /**
   * Stops the schedule and takes no further samples.
   *
   * @remarks A measurement in flight is not aborted but its result is dropped: nothing is stored,
   * `last` stays and the sender is not triggered. The one exception is an event whose write to the
   * store had already begun when `stop` was called; that event still lands, but `last` and the
   * sender trigger are skipped.
   */
  stop(): void
  /** Result of the last successful measurement; null before the first one. */
  readonly last: ClockOffset | null
  /**
   * Whether the server answered the last finished measurement (true) or not (false); null before the first.
   * A measurement dropped by `stop` or a time base change does not count.
   */
  readonly lastOk: boolean | null
  /** Phone wall time (ms) at which {@link ClockSampler.lastOk} was set; null before the first. */
  readonly lastAt: number | null
}

/**
 * Creates the sampler: one measurement at once, then one every 10 s.
 *
 * @remarks
 * Offset and round trip use the same formulas as the server (Spec 6.5):
 * offset = ((t1 − t0) + (t2 − t3)) / 2, round trip = (t3 − t0) − (t2 − t1).
 * The app wires `online` and `visibilitychange` to `sampleNow`; the time base is checked at the start of every measurement.
 */
export function createClockSampler(options: ClockSamplerOptions): ClockSampler {
  const { store, timeBase, sender } = options
  const clock = options.clock ?? systemClock

  let last: ClockOffset | null = null
  let lastOk: boolean | null = null
  let lastAt: number | null = null
  let stopped = false
  /** Newest queued or running measurement and the time base it was requested for. */
  let tail: { baseId: string; promise: Promise<void> } | null = null
  let timer: ReturnType<typeof setTimeout> | null = null

  async function sample(): Promise<void> {
    // A timer may fire on wake before visibilitychange; check here so the sample never carries a pre-freeze base.
    timeBase.checkJump()
    // A change of the time base during the request would make t0 and t3 belong to different bases.
    const baseId = timeBase.id
    let payload: ClockSamplePayload
    try {
      payload = await measure(options.fetch, clock, options.baseUrl)
    } catch {
      // Intentionally ignored: offline is normal at the finish line, and a missing sample only
      // makes the next one more important. No event, `last` stays as it was.
      if (!stopped) {
        lastOk = false
        lastAt = clock.wall()
        notify()
      }
      return
    }
    if (stopped || timeBase.id !== baseId) return
    try {
      await store.record({ type: 'ClockSample', timeBase: baseId, monoTs: payload.t3, wallTs: payload.w3, payload })
      // stop() may have run while the event was being written; stay quiet from then on.
      if (stopped) return
      last = {
        offsetMs: (payload.t1 - payload.t0 + (payload.t2 - payload.t3)) / 2,
        rttMs: payload.t3 - payload.t0 - (payload.t2 - payload.t1),
      }
      lastOk = true
      lastAt = clock.wall()
      sender.trigger()
      notify()
    } catch {
      // Intentionally ignored: a failing store write is not a network problem and must not look like one.
    }
  }

  /** Calls onChange; an error in the UI refresh must never stop the sampler, so it is swallowed. */
  function notify(): void {
    try {
      options.onChange?.()
    } catch {
      // Intentionally ignored: measuring matters more than a failed screen refresh.
    }
  }

  function sampleNow(): Promise<void> {
    if (stopped) return Promise.resolve()
    const baseId = timeBase.id
    // Same time base: share the running or queued measurement.
    if (tail && tail.baseId === baseId) return tail.promise
    // Only one request at a time. A measurement still running under an older time base will be
    // discarded, so the new one waits for it (sample never rejects) instead of joining it.
    const previous = tail?.promise ?? Promise.resolve()
    const entry: { baseId: string; promise: Promise<void> } = {
      baseId,
      promise: previous.then(sample).finally(() => {
        if (tail === entry) tail = null
      }),
    }
    tail = entry
    return entry.promise
  }

  /** One schedule step; re-armed before measuring so a slow request does not stretch the interval. */
  function tick(): void {
    if (stopped) return
    timer = setTimeout(tick, SAMPLE_INTERVAL_MS)
    void sampleNow()
  }

  tick()

  return {
    sampleNow,
    stop() {
      stopped = true
      if (timer !== null) {
        clearTimeout(timer)
        timer = null
      }
    },
    get last() {
      return last
    },
    get lastOk() {
      return lastOk
    },
    get lastAt() {
      return lastAt
    },
  }
}
