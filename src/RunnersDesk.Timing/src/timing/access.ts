/**
 * Access of this phone to the server (design "Handy per QR-Code verbinden"): the phone sends the code from the QR code
 * once and gets a key of its own. In the browser the key is a cookie that no script can read, so this file never sees it.
 */
import { readDeviceLabel, type DeviceKind, type DeviceLabel } from './deviceLabel'
import { apiUrl } from './serverAddress'

/** Path for joining. */
const JOIN_URL = '/api/timing/join'

/** Longest time one attempt to join may take. */
const REQUEST_TIMEOUT_MS = 10_000

/** Wait before the next attempt while the server is out of reach. */
const RETRY_MS = 5000

/**
 * Reads the code from the address the QR code opened, such as `http://192.168.1.20:5080/t/#c=K7QF2M9XPT`.
 *
 * @param hash `location.hash`.
 * @returns The code, or null if there is none.
 */
export function readJoinCode(hash: string): string | null {
  return new URLSearchParams(hash.replace(/^#/, '')).get('c')?.trim() || null
}

/**
 * State of the access.
 *
 * - `unknown`: nothing heard from the server yet.
 * - `joining`: a code waits for an answer; without a connection it is sent again until there is one.
 * - `wrongCode`: the server refused the code.
 * - `missing`: the server refused the phone, because it never joined or was disconnected.
 * - `ok`: the server took a request of this phone.
 */
export type AccessState = 'unknown' | 'joining' | 'wrongCode' | 'missing' | 'ok'

/** Options of {@link createAccess}. */
export interface AccessOptions {
  /** Id of this phone. */
  deviceId: string
  /** Kind of this device, shown on the laptop. */
  kind: DeviceKind
  /** Server address in the Android app; omitted in the browser. */
  baseUrl?: string
  /** Called after every change of {@link Access.state}. */
  onChange?: () => void
  /** Called when joining told what the phone is called. */
  onLabel?: (label: DeviceLabel) => void
}

/** Joins the server and watches whether it still accepts the phone. */
export interface Access {
  readonly state: AccessState
  /** Joins with a code; replaces a code that is still waiting. */
  join(code: string): void
  /** `fetch` for everything the phone sends; notices from the answers whether the phone has access. */
  readonly fetch: typeof fetch
  /** Ends all attempts. */
  stop(): void
}

/** Creates the access for one server. */
export function createAccess({ deviceId, kind, baseUrl = '', onChange, onLabel }: AccessOptions): Access {
  let state: AccessState = 'unknown'
  let timer: ReturnType<typeof setTimeout> | undefined
  let request: AbortController | undefined
  /** Counts codes, so that the answer to a replaced code changes nothing. */
  let generation = 0

  function set(next: AccessState): void {
    if (state === next) return
    state = next
    onChange?.()
  }

  async function attempt(code: string, current: number): Promise<void> {
    const controller = (request = new AbortController())
    const timeout = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS)
    let status = 0
    let label: DeviceLabel | null = null
    try {
      const response = await globalThis.fetch(apiUrl(baseUrl, JOIN_URL), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ code, deviceId, keyInBody: false, kind }),
        signal: controller.signal,
      })
      status = response.status
      if (response.ok) label = readDeviceLabel(((await response.json().catch(() => null)) as { device?: unknown } | null)?.device)
    } catch {
      // Out of reach: normal while the phone is not in the right Wi-Fi yet.
    } finally {
      clearTimeout(timeout)
    }
    if (current !== generation) return
    if (status >= 200 && status < 300) {
      if (label) onLabel?.(label)
      set('ok')
    }
    else if (status === 403) set('wrongCode')
    else timer = setTimeout(() => void attempt(code, current), RETRY_MS)
  }

  /** Forgets a waiting code. */
  function cancel(): void {
    generation++
    clearTimeout(timer)
    request?.abort()
  }

  return {
    get state() {
      return state
    },
    join(code) {
      cancel()
      set('joining')
      void attempt(code, generation)
    },
    async fetch(input, init) {
      const response = await globalThis.fetch(input, init)
      // While a code is waiting or was refused, that message matters more than a request that failed for the same reason.
      if (response.status === 401) {
        if (state === 'unknown' || state === 'ok') set('missing')
      } else if (response.ok && state !== 'joining') {
        set('ok')
      }
      return response
    },
    stop: cancel,
  }
}
