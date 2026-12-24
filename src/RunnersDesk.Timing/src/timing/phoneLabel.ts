/**
 * What this phone is called on the laptop. Shown here too, so that a helper can say "I am phone 2".
 */

/** Number and name as the server tells them. */
export interface PhoneLabel {
  /** Number the phone got on joining. */
  number: number
  /** Name given on the laptop; null while the phone goes by its number. */
  name: string | null
}

/** localStorage key; kept so that the phone knows what it is called after a start without the server. */
const STORAGE_KEY = 'runnersdesk.phone'

/** Takes a label from an answer of the server, or null if it holds none. */
export function readPhoneLabel(value: unknown): PhoneLabel | null {
  const { number, name } = (value ?? {}) as Partial<PhoneLabel>
  if (!Number.isInteger(number)) return null
  return { number: number!, name: typeof name === 'string' && name ? name : null }
}

/** The label of the last visit, or null. */
export function loadPhoneLabel(storage: Pick<Storage, 'getItem'> = localStorage): PhoneLabel | null {
  try {
    return readPhoneLabel(JSON.parse(storage.getItem(STORAGE_KEY) ?? 'null'))
  } catch {
    // Not worth an error: the next answer of the server brings it again.
    return null
  }
}

/** Keeps the label for the next start. */
export function savePhoneLabel(label: PhoneLabel, storage: Pick<Storage, 'setItem'> = localStorage): void {
  try {
    storage.setItem(STORAGE_KEY, JSON.stringify(label))
  } catch {
    // Full or blocked storage only costs the name after a start without the server.
  }
}

/** Kind of device for the list on the laptop; the names are those of `PhoneKind` on the server. */
export type PhoneKind = 'Other' | 'Android' | 'IPhone' | 'IPad' | 'Windows' | 'Mac'

/**
 * Guesses the kind of device from what the browser says.
 *
 * @remarks Not the model: iPhones never tell it, and Chrome on Android hides it unless the page comes over HTTPS.
 */
export function detectPhoneKind({ userAgent, maxTouchPoints }: Pick<Navigator, 'userAgent' | 'maxTouchPoints'>): PhoneKind {
  if (/Android/.test(userAgent)) return 'Android'
  if (/iPhone|iPod/.test(userAgent)) return 'IPhone'
  // An iPad pretends to be a Mac, but no Mac has a touch screen.
  if (/iPad/.test(userAgent) || (/Macintosh/.test(userAgent) && maxTouchPoints > 1)) return 'IPad'
  if (/Macintosh/.test(userAgent)) return 'Mac'
  if (/Windows/.test(userAgent)) return 'Windows'
  return 'Other'
}
