/** What decides whether the hint makes sense; App passes the real values, tests their own. */
export interface HomeScreenEnvironment {
  /** True inside the Android app. */
  nativeApp: boolean
  /** `window.isSecureContext`; without it the web app has no offline start and no lasting storage. */
  secureContext: boolean
  /** `navigator.standalone`: true in a web app on the home screen, false in a tab, undefined outside iOS. */
  standalone: boolean | undefined
  /** `navigator.userAgent`. */
  userAgent: string
  /** `navigator.maxTouchPoints`; tells an iPad from a Mac. */
  maxTouchPoints: number
}

/** Other browsers on iOS; they use the same engine, but their menus differ from the steps in the hint. */
const OTHER_IOS_BROWSER = /CriOS|FxiOS|EdgiOS|OPiOS|OPT\/|DuckDuckGo|GSA\//

/**
 * Tells whether to suggest putting the page on the home screen: only in a Safari tab on iPhone or iPad over HTTPS.
 *
 * @remarks Only the web app on the home screen gets lasting storage there. It has its own storage, so times taken in
 * the tab are not visible in it (hand test 2026-12-22). The caller must therefore show the hint before the first time
 * only.
 */
export function shouldOfferHomeScreen(env: HomeScreenEnvironment): boolean {
  if (env.nativeApp || !env.secureContext || env.standalone !== false) return false
  if (OTHER_IOS_BROWSER.test(env.userAgent)) return false
  // Safari on the iPad reports itself as a Mac, but no Mac has a touch screen.
  return /iPhone|iPad|iPod/.test(env.userAgent) || (/Macintosh/.test(env.userAgent) && env.maxTouchPoints > 1)
}

/** Where a closed hint is remembered. */
const STORAGE_KEY = 'runnersdesk.homeScreenHint'

/** True when the helper has closed the hint on this phone before. */
export function isHomeScreenHintClosed(): boolean {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'closed'
  } catch {
    return false
  }
}

/** Remembers that the hint was closed; without storage it only stays away until the page is opened again. */
export function rememberHomeScreenHintClosed(): void {
  try {
    localStorage.setItem(STORAGE_KEY, 'closed')
  } catch {
    // Storage can be blocked, e.g. in private windows; the hint is closed for this visit either way.
  }
}
