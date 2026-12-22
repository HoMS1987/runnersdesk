/**
 * Feedback for the helper that a tap was stored, felt rather than seen (hand test 2026-12-21: one tap did not
 * register and nobody noticed). Meant to stay for the final timing screens, not only for the spike.
 *
 * The signals follow the store, not the finger: `saved` only after the event is durable, `failed` when it is not.
 */
export interface TapFeedback {
  /** The time is stored: one short vibration. */
  saved(): void
  /** The time could not be stored: a different, longer pattern, so it is noticed without looking. */
  failed(): void
}

/** Vibration of a saved tap in the browser, in ms. Short, so fast taps in a row stay distinct. */
export const SAVED_PATTERN = 40

/** Vibration of a failed tap in the browser: long, pause, long. */
export const FAILED_PATTERN = [150, 100, 150]

/** The part of `@capacitor/haptics` used here; injected in tests. */
export interface HapticsLike {
  /** Short physical tap. */
  impact(options: { style: 'LIGHT' }): Promise<void>
  /** System pattern for a notification; ERROR is the most noticeable one. */
  notification(options: { type: 'ERROR' }): Promise<void>
}

/** Where the feedback goes; App passes the real environment, tests fakes. */
export interface FeedbackEnvironment {
  /** True inside the Android app, where the haptics plugin vibrates reliably. */
  nativeApp: boolean
  /** `navigator.vibrate`, bound; undefined where the browser has none (Safari on the iPhone). */
  vibrate: ((pattern: number | number[]) => boolean) | undefined
  /** Loads the haptics plugin; only called inside the app. */
  loadHaptics?: () => Promise<HapticsLike>
}

/**
 * Loads `@capacitor/haptics` on first use, so the page in the browser never loads it.
 *
 * @remarks The plugin's own enum values are the strings used here ('LIGHT', 'ERROR').
 */
async function loadCapacitorHaptics(): Promise<HapticsLike> {
  const { Haptics } = await import('@capacitor/haptics')
  return Haptics as unknown as HapticsLike
}

/** Builds the feedback for the given environment. Never throws: feedback must not disturb recording. */
export function createTapFeedback(env: FeedbackEnvironment): TapFeedback {
  let haptics: Promise<HapticsLike> | undefined

  /** Runs one haptics call; loading or vibration errors are ignored, the time is stored either way. */
  function native(use: (h: HapticsLike) => Promise<void>): void {
    haptics ??= (env.loadHaptics ?? loadCapacitorHaptics)()
    haptics.then(use).catch(() => {})
  }

  function vibrate(pattern: number | number[]): void {
    try {
      env.vibrate?.(pattern)
    } catch {
      // Some browsers throw instead of returning false, e.g. without a user gesture; nothing to do.
    }
  }

  return {
    saved: () => (env.nativeApp ? native((h) => h.impact({ style: 'LIGHT' })) : vibrate(SAVED_PATTERN)),
    failed: () => (env.nativeApp ? native((h) => h.notification({ type: 'ERROR' })) : vibrate(FAILED_PATTERN)),
  }
}
