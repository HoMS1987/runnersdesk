import type { UploadResponse } from './contract'
import type { EventStore } from './eventStore'

/** Largest number of events in one upload request (Spec 6.2). */
const BATCH_SIZE = 100

/** Wait between two requests while events are pending and the last attempt succeeded (Spec 6.2). */
const POLL_MS = 5000

/** Wait after the 1st, 2nd, ... failed attempt in a row; the last value repeats (Spec 6.2). */
const BACKOFF_MS = [1000, 2000, 4000, 8000, 16000, 30000]

/** Relative URL of the upload endpoint; relative so it works on any host the page is served from. */
const UPLOAD_URL = '/api/timing/events'

/** Options of {@link createSender}. */
export interface SenderOptions {
  /** Event storage that supplies the pending events and receives their upload state. */
  store: EventStore
  /** HTTP function; defaults to `globalThis.fetch`. Tests inject a stub. */
  fetch?: typeof fetch
  /** Called after every attempt and every store change the sender makes, so the UI can refresh. */
  onChange?: () => void
}

/** The outbox of the phone: uploads saved events until the laptop confirms them (Spec 6.2). */
export interface Sender {
  /** Starts a pass now, or schedules one more pass if a request is already running. Does nothing after `stop`. */
  trigger(): void
  /** Cancels the pending timer and prevents all further requests. A request in flight is not aborted. */
  stop(): void
  /** Message of the last failed attempt; null before the first attempt and after a success. */
  readonly lastError: string | null
  /** null before the first attempt, true after a success, false after a failure. */
  readonly connected: boolean | null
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
  const { store, onChange } = options
  // Resolved at call time rather than here, so a test that replaces globalThis.fetch later still works.
  const doFetch: typeof fetch = options.fetch ?? ((...args) => globalThis.fetch(...args))

  let lastError: string | null = null
  let connected: boolean | null = null
  let stopped = false
  let running = false
  /** Set by a trigger that arrived during a request; leads to one more pass so it is not lost. */
  let rerun = false
  let failures = 0
  let timer: ReturnType<typeof setTimeout> | null = null

  function notify(): void {
    onChange?.()
  }

  function clearTimer(): void {
    if (timer !== null) {
      clearTimeout(timer)
      timer = null
    }
  }

  function schedule(ms: number): void {
    clearTimer()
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
    if (
      !Array.isArray(stored) ||
      !stored.every((id) => typeof id === 'string') ||
      !Array.isArray(rejected) ||
      !rejected.every((r) => r && typeof r.id === 'string')
    ) {
      throw new Error('The server answered with an unexpected body.')
    }
    return { stored, rejected }
  }

  /**
   * Sends one batch. Resolves with true if the batch made progress (at least one event was
   * confirmed or rejected); throws on any failure, leaving the store untouched.
   */
  async function sendBatch(): Promise<{ sent: boolean; progress: boolean }> {
    const batch = await store.pending(BATCH_SIZE)
    if (batch.length === 0) return { sent: false, progress: false }

    // The local upload status is not part of the wire contract.
    const events = batch.map(({ status: _status, ...dto }) => dto)
    const response = await doFetch(UPLOAD_URL, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ events }),
    })
    if (!response.ok) throw new Error(`The server answered with HTTP ${response.status}.`)
    const result = parseResponse(await response.json())

    // Ids that were not in this batch are ignored: they must never change other events.
    const inBatch = new Set(batch.map((e) => e.id))
    const stored = result.stored.filter((id) => inBatch.has(id))
    const rejected = result.rejected.map((r) => r.id).filter((id) => inBatch.has(id))
    await store.markConfirmed(stored)
    await store.markRejected(rejected)
    return { sent: true, progress: stored.length + rejected.length > 0 }
  }

  /** One pass: sends batches back to back until nothing is pending, a failure occurs or the sender stops. */
  async function run(): Promise<void> {
    if (stopped) return
    if (running) {
      rerun = true
      return
    }
    running = true
    clearTimer()
    try {
      let again = true
      while (again && !stopped) {
        again = false
        rerun = false
        let progress = false
        try {
          const result = await sendBatch()
          if (result.sent) {
            failures = 0
            lastError = null
            connected = true
          }
          progress = result.progress
        } catch (error) {
          failures++
          lastError = error instanceof Error ? error.message : String(error)
          connected = false
          notify()
          if (!stopped) schedule(BACKOFF_MS[Math.min(failures - 1, BACKOFF_MS.length - 1)])
          return
        }
        notify()
        if (stopped) return
        const stillPending = (await store.counts()).saved > 0
        if (stillPending && progress) {
          // More events waiting and the server is taking them: next batch without waiting.
          again = true
        } else if (rerun) {
          // A trigger arrived during the request; look again for events recorded since.
          again = stillPending
        } else if (stillPending) {
          // Pending but no progress (server stored nothing): poll instead of looping hot.
          schedule(POLL_MS)
        }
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
    },
    get lastError() {
      return lastError
    },
    get connected() {
      return connected
    },
  }
}
