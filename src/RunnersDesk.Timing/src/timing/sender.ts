import type { EventType, ServerState, UploadRequest, UploadResponse } from './contract'
import type { EventStore } from './eventStore'
import { readDeviceLabel, type DeviceLabel } from './deviceLabel'
import { createProtocolCheck, PROTOCOL_VERSION, type ProtocolCheck } from './protocol'
import { apiUrl } from './serverAddress'

/** Largest number of events in one upload request (Spec 6.2). */
const BATCH_SIZE = 100

/** Wait between two requests while events are pending and the last attempt succeeded (Spec 6.2). */
const POLL_MS = 5000

/** Wait after the 1st, 2nd, ... failed attempt in a row; the last value repeats (Spec 6.2). */
const BACKOFF_MS = [1000, 2000, 4000, 8000, 16000, 30000]

/**
 * Longest time one upload request may take. A request that hangs (no answer, no error) would block
 * the outbox forever, so after this time it is aborted and handled as an ordinary failure.
 */
const REQUEST_TIMEOUT_MS = 10_000

/** Path of the upload endpoint; relative in the browser, prefixed with the server address in the Android app. */
const UPLOAD_URL = '/api/timing/events'

/** Options of {@link createSender}. */
export interface SenderOptions {
  /** Event storage that supplies the pending events and receives their upload state. */
  store: EventStore
  /** HTTP function; defaults to `globalThis.fetch`. Tests inject a stub. */
  fetch?: typeof fetch
  /** Called after every attempt and every store change the sender makes, so the UI can refresh. */
  onChange?: () => void
  /** Called after the server answered a batch, with what became of it. For the log on the phone. */
  onBatch?: (result: BatchResult) => void
  /** Called after every failed attempt with its reason, also when it is the same as before. For the log on the phone. */
  onFailure?: (reason: string) => void
  /** Server address in the Android app; omitted in the browser, where calls stay relative to the page. */
  baseUrl?: string
  /** Gets the version of the server from every answer. While it differs, the events stay as they are and are sent again. */
  protocol?: ProtocolCheck
}

/** The server answered, but speaks another version of the protocol. */
class OtherProtocolError extends Error {}

/** What became of one uploaded batch. */
export interface BatchResult {
  /** Seq numbers of the taps the server stored. */
  storedTaps: number[]
  /** Events the server refused, with its reason. */
  rejected: { seq: number; type: EventType; reason: string }[]
  /** What the laptop calls this phone; null if the answer does not say. */
  label: DeviceLabel | null
  /** How many events go out again because the server restored a backup; usually 0. */
  sentAgain: number
  /** How many events got a new number, because the server had theirs already; usually 0. */
  renumbered: number
}

/** Takes the state of the server from an answer, or null if it holds none (server before version 0.1.0-alpha03). */
function readServerState(value: unknown): ServerState | null {
  const { id, restore } = (value ?? {}) as Partial<ServerState>
  return typeof id === 'string' && typeof restore === 'string' ? { id, restore } : null
}

/** The outbox of the phone: uploads saved events until the server confirms them (Spec 6.2). */
export interface Sender {
  /** Starts a pass now, or schedules one more pass if a request is already running. Does nothing after `stop`. */
  trigger(): void
  /** Cancels the pending timer and prevents all further requests. A request in flight is aborted. */
  stop(): void
  /** Message of the last failed attempt; null before the first attempt and after a success. */
  readonly lastError: string | null
  /** null before the first attempt, true after a success or if only the versions differ, false after a failure. */
  readonly connected: boolean | null
  /**
   * Wall time (ms) at which {@link Sender.connected} was last set by an attempt; null before the first one.
   * The app compares it with the clock sampler's timestamp to show whichever result is newer.
   */
  readonly connectedAt: number | null
}

/**
 * Creates the outbox that uploads `saved` events in batches and retries until they are confirmed.
 *
 * @remarks
 * Rules (Spec 6.2): at most 100 events per request, only one request at a time, a poll every 5 s
 * while something is pending, and after a failure a wait of 1, 2, 4, 8, 16, 30, 30 ... s. The
 * sender never listens to window events; the app calls {@link Sender.trigger} for those.
 * Nothing is deleted or changed locally unless the server answered with a valid response.
 */
export function createSender(options: SenderOptions): Sender {
  const { store, onChange, protocol = createProtocolCheck() } = options
  // Resolved at call time rather than here, so a test that replaces globalThis.fetch later still works.
  const doFetch: typeof fetch = options.fetch ?? ((...args) => globalThis.fetch(...args))

  let lastError: string | null = null
  let connected: boolean | null = null
  let connectedAt: number | null = null
  let stopped = false
  let running = false
  /** Set by a trigger that arrived during a request; leads to one more pass so it is not lost. */
  let rerun = false
  let failures = 0
  let timer: ReturnType<typeof setTimeout> | null = null
  /** Controller of the request in flight, so `stop` can abort it. */
  let inFlight: AbortController | null = null

  /** Calls onChange; an error in the UI refresh must never stop the outbox, so it is swallowed. */
  function notify(): void {
    try {
      onChange?.()
    } catch {
      // Intentionally ignored: sending timing events matters more than a failed screen refresh.
    }
  }

  /** Cancels the armed retry/poll timer, if any. */
  function clearTimer(): void {
    if (timer !== null) {
      clearTimeout(timer)
      timer = null
    }
  }

  /** Arms the single retry/poll timer; never after `stop`, so a stopped sender holds no timer. */
  function schedule(ms: number): void {
    clearTimer()
    if (stopped) return
    timer = setTimeout(() => {
      timer = null
      void run()
    }, ms)
  }

  /** Accepts only the documented response shape; anything else counts as a failed attempt. */
  function parseResponse(body: unknown): UploadResponse {
    const b = body as Partial<UploadResponse> | null
    const stored = b?.stored
    const rejected = b?.rejected
    if (!Array.isArray(stored) || !stored.every((id) => typeof id === 'string') || !Array.isArray(rejected)) {
      throw new Error('The server answered with an unexpected body.')
    }
    // A rejected entry without a string id cannot be matched to an event. Skip just that entry: throwing
    // would discard the valid `stored` ids as well, and the phone would resend events the server already has.
    return { stored, rejected: rejected.filter((r) => r && typeof r.id === 'string'), device: b?.device, server: b?.server }
  }

  /**
   * Sends one batch. Resolves with `sent: false` if nothing was pending, and with `progress: true`
   * if at least one event was confirmed or rejected, or if it is known now which server this is; throws on any failure, leaving the store untouched.
   */
  async function sendBatch(): Promise<{ sent: boolean; progress: boolean }> {
    const batch = await store.pending(BATCH_SIZE)
    // stop() may have run while pending() was awaited; no controller exists yet to abort, so check here.
    // After joining it can be another server than before, and what is for a certain one waits until its answer says which it is.
    // So with nothing else to send, an empty upload asks.
    const asks = batch.length === 0 && (await store.counts()).saved > 0
    if ((batch.length === 0 && !asks) || stopped) return { sent: false, progress: false }

    // The local upload status and the server are not part of the wire contract.
    const events = batch.map(({ status: _status, server: _server, ...dto }) => dto)

    // One controller covers both the timeout and stop(); aborting it turns a hang into a failure.
    const controller = new AbortController()
    inFlight = controller
    const timeout = setTimeout(() => controller.abort(new Error('The request timed out.')), REQUEST_TIMEOUT_MS)
    // Racing against the abort also frees us from a fetch that ignores its signal.
    const aborted = new Promise<never>((_, reject) => {
      controller.signal.addEventListener('abort', () => reject(controller.signal.reason ?? new Error('Aborted.')))
    })
    aborted.catch(() => {})
    let result: UploadResponse
    try {
      result = await Promise.race([
        (async () => {
          const response = await doFetch(apiUrl(options.baseUrl ?? '', UPLOAD_URL), {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ events, renumbers: true, protocol: PROTOCOL_VERSION } satisfies UploadRequest),
            signal: controller.signal,
          })
          if (!response.ok && response.status !== 409) throw new Error(`The server answered with HTTP ${response.status}.`)
          const body: unknown = await response.json()
          // First, because a server of another version may have refused events for good that it only did not understand.
          if (!protocol.note(body)) throw new OtherProtocolError('The server speaks another version of the protocol.')
          if (!response.ok) throw new Error(`The server answered with HTTP ${response.status}.`)
          return parseResponse(body)
        })(),
        aborted,
      ])
    } finally {
      clearTimeout(timeout)
      if (inFlight === controller) inFlight = null
    }

    // Ids that were not in this batch are ignored: they must never change other events.
    const inBatch = new Set(batch.map((e) => e.id))
    const stored = result.stored.filter((id) => inBatch.has(id))
    const refused = result.rejected.filter((r) => inBatch.has(r.id))
    const taken = refused.filter((r) => Number.isInteger(r.nextSeq))
    const rejected = refused.filter((r) => !taken.includes(r))
    // First, so that the events of this answer, which the restored database has, are confirmed and not sent again.
    // One that does not say who it is counts as another one. Otherwise what is for a certain server would wait without a question.
    const server = readServerState(result.server) ?? (asks ? { id: '', restore: '' } : null)
    const sentAgain = server ? await store.noteServer(server) : 0
    await store.markConfirmed(stored)
    await store.markRejected(rejected.map((r) => r.id))
    if (taken.length > 0) await store.renumber(taken.map((r) => r.id), Math.max(...taken.map((r) => r.nextSeq!)))
    try {
      const byId = new Map(batch.map((e) => [e.id, e]))
      options.onBatch?.({
        storedTaps: stored.flatMap((id) => (byId.get(id)!.type === 'Tap' ? [byId.get(id)!.seq] : [])),
        rejected: rejected.map(({ id, reason }) => ({ seq: byId.get(id)!.seq, type: byId.get(id)!.type, reason: String(reason) })),
        label: readDeviceLabel(result.device),
        sentAgain,
        renumbered: taken.length,
      })
    } catch {
      // Intentionally ignored: a failing listener must not turn a stored batch into a failed one.
    }
    return { sent: true, progress: stored.length + rejected.length > 0 || asks }
  }

  /**
   * One pass: sends batches back to back until nothing is pending, a failure occurs or the sender stops.
   *
   * @remarks Every exit leaves the sender either idle with nothing pending, or with a timer armed
   * (poll after success, backoff after failure), or stopped. Any error, including one from the store
   * after the request, is handled as a failure so no `saved` event is left without a retry.
   */
  async function run(): Promise<void> {
    if (stopped) return
    if (running) {
      rerun = true
      return
    }
    running = true
    clearTimer()
    try {
      while (!stopped) {
        rerun = false
        let progress: boolean
        let stillPending: boolean
        try {
          const result = await sendBatch()
          progress = result.progress
          // Inside the try: a failing store read is a failure with backoff, not a silent stop.
          stillPending = (await store.counts()).saved > 0
          if (result.sent) {
            failures = 0
            lastError = null
            connected = true
            connectedAt = Date.now()
          }
        } catch (error) {
          if (stopped) return
          failures++
          lastError = error instanceof Error ? error.message : String(error)
          // It is in reach, and the clock sampler says so as well; otherwise the state would go back and forth.
          connected = error instanceof OtherProtocolError
          connectedAt = Date.now()
          notify()
          try {
            options.onFailure?.(lastError)
          } catch {
            // Intentionally ignored: a failing listener must not keep the retry below from being armed.
          }
          schedule(BACKOFF_MS[Math.min(failures - 1, BACKOFF_MS.length - 1)])
          return
        }
        notify()
        if (stopped) return
        if (stillPending && progress) continue // the server is taking events: next batch without waiting
        if (rerun) continue // a trigger arrived during this pass; any such trigger forces another pass
        if (stillPending) schedule(POLL_MS) // pending but no progress: poll instead of looping hot
        return
      }
    } finally {
      running = false
    }
  }

  return {
    trigger() {
      if (stopped) return
      if (running) rerun = true
      else void run()
    },
    stop() {
      stopped = true
      clearTimer()
      inFlight?.abort(new Error('The sender was stopped.'))
    },
    get lastError() {
      return lastError
    },
    get connected() {
      return connected
    },
    get connectedAt() {
      return connectedAt
    },
  }
}
