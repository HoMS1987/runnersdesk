/** The Android app that the server hands out, also without internet (ADR 0018). */

/** Address of the file on the server. */
export const ANDROID_APP_URL = '/api/android-app'

/** How long to wait before asking again after a lost connection. */
export const ASK_AGAIN_MS = 5000

/** Requests are aborted after this time; without it a hanging connection would keep the page from asking again for minutes. */
export const REQUEST_TIMEOUT_MS = 10_000

const CODE_STORAGE = 'runnersdesk.usedCode'
const TAKEN_STORAGE = 'runnersdesk.timesTaken'

/** Asks the server whether it has the app. */
export interface AndroidAppCheck {
  /** Asks now, and again until the server has answered. */
  ask(): void
  /** Ends asking. */
  stop(): void
}

/**
 * Creates the question whether the server has the app; the server of a developer has none.
 * @param onAnswer Gets every answer. A lost connection is none, so that a dropout of the Wi-Fi does not hide the app.
 * @param fetchFn Replaceable for tests.
 */
export function createAndroidAppCheck(onAnswer: (has: boolean) => void, fetchFn: typeof fetch = (...args) => fetch(...args)): AndroidAppCheck {
  let timer: ReturnType<typeof setTimeout> | undefined
  /** The running request. A newer one takes its place, and stop() removes it. */
  let request: AbortController | undefined
  async function ask(): Promise<void> {
    stop()
    const controller = (request = new AbortController())
    const timeout = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS)
    let status = 0
    try {
      status = (await fetchFn(ANDROID_APP_URL, { method: 'HEAD', signal: controller.signal })).status
    } catch {
      // No connection; asked again below.
    }
    clearTimeout(timeout)
    if (request !== controller) return
    if (status === 200 || status === 404) return onAnswer(status === 200)
    timer = setTimeout(() => void ask(), ASK_AGAIN_MS)
  }
  function stop(): void {
    clearTimeout(timer)
    request?.abort()
    request = undefined
  }
  return { ask: () => void ask(), stop }
}

/**
 * What the page in the browser has to know after Android has closed and loaded it again, which often happens while the helper
 * installs the app. It ends with the tab. A browser that refuses to store it only loses that.
 */
export const visit = {
  /** The code this tab joined with, for the button that opens the app. */
  get code(): string | null {
    return read(CODE_STORAGE)
  },
  set code(code: string | null) {
    write(CODE_STORAGE, code)
  },
  /** Whether times were taken in this tab, so that nothing may cover the button. */
  get timesTaken(): boolean {
    return read(TAKEN_STORAGE) !== null
  },
  /** Remembers that times were taken in this tab. */
  noteTime(): void {
    write(TAKEN_STORAGE, '1')
  },
}

/** Reads a value of this tab; null if there is none or the browser refuses. */
function read(key: string): string | null {
  try {
    return sessionStorage.getItem(key)
  } catch {
    return null
  }
}

/** Keeps a value for this tab, or removes it with null. */
function write(key: string, value: string | null): void {
  try {
    if (value === null) sessionStorage.removeItem(key)
    else sessionStorage.setItem(key, value)
  } catch {
    // See above: only the way back after a reload is lost.
  }
}
