/**
 * What this device is called on the laptop. Shown here too, so that a helper can say "I am device 2".
 */

/** Number and name as the server tells them. */
export interface DeviceLabel {
  /** Number the device got on joining. */
  number: number
  /** Name given on the laptop; null while the device goes by its number. */
  name: string | null
}

/** localStorage key; kept so that the device knows what it is called after a start without the server. */
const STORAGE_KEY = 'runnersdesk.device'

/** Takes a label from an answer of the server, or null if it holds none. */
export function readDeviceLabel(value: unknown): DeviceLabel | null {
  const { number, name } = (value ?? {}) as Partial<DeviceLabel>
  if (!Number.isInteger(number)) return null
  return { number: number!, name: typeof name === 'string' && name ? name : null }
}

/** The label of the last visit, or null. */
export function loadDeviceLabel(storage: Pick<Storage, 'getItem'> = localStorage): DeviceLabel | null {
  try {
    return readDeviceLabel(JSON.parse(storage.getItem(STORAGE_KEY) ?? 'null'))
  } catch {
    // Not worth an error: the next answer of the server brings it again.
    return null
  }
}

/** Keeps the label for the next start. */
export function saveDeviceLabel(label: DeviceLabel, storage: Pick<Storage, 'setItem'> = localStorage): void {
  try {
    storage.setItem(STORAGE_KEY, JSON.stringify(label))
  } catch {
    // Full or blocked storage only costs the name after a start without the server.
  }
}

/** Forgets the label, because another server calls the device something else. */
export function clearDeviceLabel(storage: Pick<Storage, 'removeItem'> = localStorage): void {
  storage.removeItem(STORAGE_KEY)
}

/** Kind of device for the list on the laptop; the names are those of `DeviceKind` on the server. */
export type DeviceKind = 'Other' | 'Android' | 'IPhone' | 'IPad' | 'Windows' | 'Mac' | 'Linux'

/**
 * Guesses the kind of device from what the browser says.
 *
 * @remarks Not the model: iPhones never tell it, and Chrome on Android hides it unless the page comes over HTTPS.
 */
export function detectDeviceKind({ userAgent, maxTouchPoints }: Pick<Navigator, 'userAgent' | 'maxTouchPoints'>): DeviceKind {
  if (/Android/.test(userAgent)) return 'Android'
  if (/iPhone|iPod/.test(userAgent)) return 'IPhone'
  // An iPad pretends to be a Mac, but no Mac has a touch screen.
  if (/iPad/.test(userAgent) || (/Macintosh/.test(userAgent) && maxTouchPoints > 1)) return 'IPad'
  if (/Macintosh/.test(userAgent)) return 'Mac'
  if (/Windows/.test(userAgent)) return 'Windows'
  // Chrome on larger Android tablets asks for desktop pages and then calls itself Linux; computers with Linux rarely have
  // a touch screen (https://developer.chrome.com/blog/desktop-mode).
  if (/Linux/.test(userAgent)) return maxTouchPoints > 1 ? 'Android' : 'Linux'
  return 'Other'
}
