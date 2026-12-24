/**
 * The way from the page in the browser into the Android app (ADR 0040): the QR code opens the browser, and a button there
 * hands address and code to the app. The app has a storage of its own and keeps its key and a waiting code there.
 */
import { normalizeServerAddress } from './serverAddress'

/** Own scheme of the app and also its package name; the intent filter in `AndroidManifest.xml` uses the same. */
const APP_ID = 'com.runnersdesk'

/** Part of the page address that tells that the button found no app. */
const APP_MISSING_HASH = '#app-missing'

/** Form of a device id. */
const UUID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i

/** Everything the app needs to join. */
export interface JoinOrder {
  /** Origin of the server, as in {@link normalizeServerAddress}. */
  server: string
  /** Code of the laptop. */
  code: string
  /** Id under which the browser on the same phone has joined, so that the laptop shows the phone once. */
  sameDeviceAs?: string
}

/**
 * Address of the button that opens the app.
 *
 * @param order What the app gets.
 * @param page Address of this page without its hash; the browser returns there if the app is not installed.
 * @remarks The intent syntax and not `com.runnersdesk://`, because only it has a way back without the app
 * (https://developer.chrome.com/docs/android/intents).
 */
export function buildAppLink({ server, code, sameDeviceAs }: JoinOrder, page: string): string {
  const query = new URLSearchParams({ server, code, ...(sameDeviceAs && { device: sameDeviceAs }) })
  const fallback = encodeURIComponent(page + APP_MISSING_HASH)
  return `intent://join?${query}#Intent;scheme=${APP_ID};package=${APP_ID};S.browser_fallback_url=${fallback};end`
}

/** Whether the browser came back because it found no app. */
export function isAppMissing(hash: string): boolean {
  return hash === APP_MISSING_HASH
}

/**
 * Reads the link the app was opened with.
 *
 * @returns The order, or null if the link holds none. Any page can open the app, so nothing in it is taken for granted.
 */
export function readAppLink(link: string): JoinOrder | null {
  let url: URL
  try {
    url = new URL(link)
  } catch {
    return null
  }
  if (url.protocol !== `${APP_ID}:`) return null
  const server = normalizeServerAddress(url.searchParams.get('server') ?? '')
  const code = url.searchParams.get('code')?.trim()
  if (!server || !code) return null
  const device = url.searchParams.get('device') ?? ''
  // The server refuses the whole request for anything else than an id, and joining matters more than the shared number.
  return { server, code, ...(UUID.test(device) && { sameDeviceAs: device }) }
}

/**
 * Calls back with every link that opens the app, also with the one that started it.
 *
 * @returns Ends listening.
 * @remarks `@capacitor/app` is imported only here and thus only inside the app. The plugin keeps the link that started the
 * app until somebody listens, so `getLaunchUrl` is not needed and no link comes twice.
 */
export async function listenForAppLinks(onLink: (link: string) => void): Promise<() => void> {
  const { App } = await import('@capacitor/app')
  const handle = await App.addListener('appUrlOpen', ({ url }) => onLink(url))
  return () => void handle.remove()
}

/** Storage the app uses; tests pass an in-memory stand-in. */
type AppStorage = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>

/** localStorage key of the key for the server. */
const KEY_STORAGE = 'runnersdesk.access'

/** localStorage key of the order that still waits for the laptop. */
const ORDER_STORAGE = 'runnersdesk.join'

/** Reads an object from the storage; anything broken counts as missing. */
function read<T>(name: string, storage: AppStorage): Partial<T> | null {
  try {
    return JSON.parse(storage.getItem(name) ?? 'null') as Partial<T> | null
  } catch {
    return null
  }
}

/** The key for a server, or null. A key never goes to another server than the one that gave it. */
export function loadKey(server: string, storage: AppStorage = localStorage): string | null {
  const stored = read<{ server: string; key: string }>(KEY_STORAGE, storage)
  return stored?.server === server && stored.key ? stored.key : null
}

/** Keeps the key for a server, in place of one for another server. */
export function saveKey(server: string, key: string, storage: AppStorage = localStorage): void {
  storage.setItem(KEY_STORAGE, JSON.stringify({ server, key }))
}

/** The order that waits for the laptop, or null. */
export function loadOrder(storage: AppStorage = localStorage): JoinOrder | null {
  const stored = read<JoinOrder>(ORDER_STORAGE, storage)
  return stored?.server && stored.code ? (stored as JoinOrder) : null
}

/** Keeps an order until the laptop has answered it, also if the app is closed before. */
export function saveOrder(order: JoinOrder, storage: AppStorage = localStorage): void {
  storage.setItem(ORDER_STORAGE, JSON.stringify(order))
}

/** Forgets the order once the laptop has answered it. */
export function removeOrder(storage: AppStorage = localStorage): void {
  storage.removeItem(ORDER_STORAGE)
}
