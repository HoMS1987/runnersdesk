/**
 * Access of this phone to the server (design "Handy per QR-Code verbinden"): the phone sends the code from the QR code
 * once and gets a key of its own. In the browser the key is a cookie that no script can read, so this file never sees it.
 * The page of the Android app does not come from the server and has no such cookie, so there the key goes with every request.
 */
import { readDeviceLabel, type DeviceKind, type DeviceLabel } from './deviceLabel'
import { createProtocolCheck, PROTOCOL_VERSION, type ProtocolCheck } from './protocol'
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
 * - `joining`: a code waits for an answer; without a connection, or while the server speaks another version of the protocol,
 *   it is sent again until it is taken.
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
  /** Only in the Android app: the key kept there, and where a new one is kept. Omitted in the browser. */
  appKey?: { current: string | null; save: (key: string) => void }
  /** Gets the version of the server when joining, and is told when the server is out of reach. */
  protocol?: ProtocolCheck
}

/** Joins the server and watches whether it still accepts the phone. */
export interface Access {
  readonly state: AccessState
  /**
   * Joins with a code; replaces a code that is still waiting.
   *
   * @param sameDeviceAs Id under which the browser on the same phone has joined, so that both count as one device.
   */
  join(code: string, sameDeviceAs?: string): void
  /** `fetch` for everything the phone sends; notices from the answers whether the phone has access. */
  readonly fetch: typeof fetch
  /** Ends all attempts. */
  stop(): void
}

/** Creates the access for one server. */
export function createAccess({ deviceId, kind, baseUrl = '', onChange, onLabel, appKey, protocol = createProtocolCheck() }: AccessOptions): Access {
  let state: AccessState = 'unknown'
  let timer: ReturnType<typeof setTimeout> | undefined
  let request: AbortController | undefined
  /** Counts codes, so that the answer to a replaced code changes nothing. */
  let generation = 0
  /** Counts successful joins. Each one ends the key before, also in the browser, where the page cannot see it. */
  let joins = 0
  let key = appKey?.current ?? null

  function set(next: AccessState): void {
    if (state === next) return
    state = next
    onChange?.()
  }

  async function attempt(code: string, sameDeviceAs: string | undefined, current: number): Promise<void> {
    const controller = (request = new AbortController())
    const timeout = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS)
    let status = 0
    let label: DeviceLabel | null = null
    let newKey: string | null = null
    /** Body of an answer that tells the version; undefined without one. */
    let answer: { key?: string | null; device?: unknown } | null | undefined
    try {
      const response = await globalThis.fetch(apiUrl(baseUrl, JOIN_URL), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ code, deviceId, keyInBody: appKey !== undefined, kind, sameDeviceAs, protocol: PROTOCOL_VERSION }),
        signal: controller.signal,
      })
      status = response.status
      if (response.ok || status === 409) answer = (await response.json().catch(() => null)) as typeof answer
      if (response.ok) {
        label = readDeviceLabel(answer?.device)
        newKey = answer?.key ?? null
        // The connection broke in the middle of the answer: without the key the app has no access, so it asks again.
        if (appKey && !newKey) status = 0
      }
    } catch {
      // Out of reach: normal while the phone is not in the right Wi-Fi yet.
    } finally {
      clearTimeout(timeout)
    }
    if (current !== generation) return
    if (answer !== undefined) protocol.note(answer)
    else if (status === 0) protocol.lost()
    if (status >= 200 && status < 300) {
      if (appKey && newKey) {
        key = newKey
        appKey.save(newKey)
      }
      if (label) onLabel?.(label)
      joins++
      set('ok')
    }
    else if (status === 403) set('wrongCode')
    else timer = setTimeout(() => void attempt(code, sameDeviceAs, current), RETRY_MS)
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
    join(code, sameDeviceAs) {
      cancel()
      set('joining')
      void attempt(code, sameDeviceAs, generation)
    },
    async fetch(input, init) {
      const headers = new Headers(init?.headers)
      const joinsBefore = joins
      if (key) headers.set('Authorization', `Bearer ${key}`)
      let response: Response
      try {
        response = await globalThis.fetch(input, { ...init, headers })
      } catch (error) {
        protocol.lost()
        throw error
      }
      // While a code is waiting or was refused, that message matters more than a request that failed for the same reason.
      if (response.status === 401) {
        // A late answer to the key before says nothing about the new one.
        if ((state === 'unknown' || state === 'ok') && joinsBefore === joins) set('missing')
      } else if (response.ok && state !== 'joining') {
        set('ok')
      }
      return response
    },
    stop: cancel,
  }
}
