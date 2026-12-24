import type { DeviceLog } from './deviceLog'
import { apiUrl } from './serverAddress'

/** Path of the log endpoint; relative in the browser, prefixed with the server address in the Android app. */
const LOG_URL = '/api/timing/log'

/** Lines per request. */
const BATCH_SIZE = 100

/** Time between two looks for new lines. Nobody waits for the log, so it stays rare. */
const INTERVAL_MS = 30_000

/** Longest time one request may take. */
const REQUEST_TIMEOUT_MS = 10_000

/** Options of {@link createLogSender}. */
export interface LogSenderOptions {
  /** Log whose lines are sent. */
  log: DeviceLog
  /** Id of this phone. */
  deviceId: string
  /** Asked before every request: false while the server is out of reach or times still wait for it. */
  maySend: () => Promise<boolean>
  /** Server address in the Android app; omitted in the browser. */
  baseUrl?: string
  /** HTTP function that knows the access of the phone; defaults to `globalThis.fetch`. */
  fetch?: typeof fetch
}

/** Sends the log to the laptop in the background. */
export interface LogSender {
  /** Sends nothing any more; a request in flight is aborted. */
  stop(): void
}

/**
 * Creates the sender for the log (design 6.13): every 30 s, and only when no time is waiting.
 *
 * @remarks A failure is neither shown nor logged: the next round tries again, and a line about it would be a new line
 * to send. If only the answer is lost, the laptop gets the same lines twice; their numbers show it.
 */
export function createLogSender({ log, deviceId, maySend, baseUrl = '', ...options }: LogSenderOptions): LogSender {
  const doFetch: typeof fetch = options.fetch ?? ((...args) => globalThis.fetch(...args))
  const stopped = new AbortController()
  let timer: ReturnType<typeof setTimeout> | undefined

  /** Sends batches until nothing is left, a time comes in or something fails. */
  async function send(): Promise<void> {
    while (!stopped.signal.aborted && (await maySend())) {
      const entries = await log.unsent(BATCH_SIZE)
      if (entries.length === 0 || stopped.signal.aborted) return
      const request = new AbortController()
      const abort = () => request.abort()
      const timeout = setTimeout(abort, REQUEST_TIMEOUT_MS)
      stopped.signal.addEventListener('abort', abort)
      try {
        const response = await doFetch(apiUrl(baseUrl, LOG_URL), {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ deviceId, entries }),
          signal: request.signal,
        })
        if (!response.ok) return
      } finally {
        clearTimeout(timeout)
        stopped.signal.removeEventListener('abort', abort)
      }
      await log.markSent(entries[entries.length - 1].number)
      if (entries.length < BATCH_SIZE) return
    }
  }

  /** One round; the next is scheduled only after it, so two never overlap. */
  function schedule(): void {
    timer = setTimeout(() => {
      send()
        .catch(() => {})
        .finally(() => {
          if (!stopped.signal.aborted) schedule()
        })
    }, INTERVAL_MS)
  }

  schedule()

  return {
    stop() {
      stopped.abort()
      clearTimeout(timer)
    },
  }
}
