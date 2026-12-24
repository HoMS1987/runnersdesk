/**
 * Where the phone finds the server (spec of the Android prototype, ADR 0018).
 *
 * @remarks
 * In the browser the page itself comes from the server, so every call stays relative and needs no address. The
 * Android app carries the page inside it and is served from http://localhost, so there the helper enters the
 * server's address once and the app keeps it.
 */

/** Port the server listens on by default (setting `server:port`); added when the helper leaves it out. */
export const DEFAULT_SERVER_PORT = 5080

/** localStorage key of the saved server address. */
const STORAGE_KEY = 'runnersdesk.server'

/**
 * Turns what a helper typed into the address of the server, or `null` if it is not one.
 *
 * @param input For example `192.168.1.20:5080`, `192.168.1.20` or `http://laptop.local:6000/`.
 * @returns The origin, such as `http://192.168.1.20:5080`, without a trailing slash.
 * @remarks
 * Without a scheme, `http://` is assumed, because a server in the local network has no certificate
 * (ADR 0007), and a missing port becomes {@link DEFAULT_SERVER_PORT}. With an explicit scheme the port is left as
 * given, so a server behind a normal web address keeps its default port. `/t/` may follow, because the laptop shows the
 * address of the timing page next to the QR code. Any other path is refused rather than dropped, because silently
 * cutting it could hide a different mistake.
 */
export function normalizeServerAddress(input: string): string | null {
  const text = input.trim()
  if (!text) return null
  const hasScheme = /^[a-z][a-z0-9+.-]*:\/\//i.test(text)
  let url: URL
  try {
    url = new URL(hasScheme ? text : `http://${text}`)
  } catch {
    return null
  }
  if (url.protocol !== 'http:' && url.protocol !== 'https:') return null
  if (!url.hostname) return null
  if (!/^\/(t\/?)?$/.test(url.pathname) || url.search || url.hash || url.username || url.password) return null
  if (!hasScheme && !url.port) url.port = String(DEFAULT_SERVER_PORT)
  return url.origin
}

/**
 * Builds the URL of an API call.
 *
 * @param base Server address from {@link normalizeServerAddress}, or `''` in the browser.
 * @param path Absolute path such as `/api/clock`.
 */
export function apiUrl(base: string, path: string): string {
  return `${base}${path}`
}

/**
 * True when the page runs inside the Android app rather than in a browser.
 *
 * @param scope Object to look on; defaults to the global scope. Tests pass a plain object.
 * @remarks Capacitor puts its bridge on `window.Capacitor`. Reading the global instead of importing
 * `@capacitor/core` keeps the browser build free of Capacitor code.
 */
export function isNativeApp(scope: unknown = globalThis): boolean {
  const bridge = (scope as { Capacitor?: { isNativePlatform?: () => boolean } }).Capacitor
  return bridge?.isNativePlatform?.() === true
}

/**
 * The saved server address, or `null` if none is saved or the saved value is not a valid address.
 *
 * @param storage Defaults to `localStorage`; tests pass an in-memory stand-in.
 */
export function loadServerAddress(storage: Pick<Storage, 'getItem'> = localStorage): string | null {
  const stored = storage.getItem(STORAGE_KEY)
  return stored === null ? null : normalizeServerAddress(stored)
}

/**
 * Saves the server address for the next start of the app.
 *
 * @param address A value returned by {@link normalizeServerAddress}.
 * @param storage Defaults to `localStorage`; tests pass an in-memory stand-in.
 */
export function saveServerAddress(address: string, storage: Pick<Storage, 'setItem'> = localStorage): void {
  storage.setItem(STORAGE_KEY, address)
}
