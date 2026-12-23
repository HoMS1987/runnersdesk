/**
 * Whether the screen stays on.
 *
 * - `held`: the browser keeps it on.
 * - `waiting`: not held at the moment; the next tap or return to the page tries again.
 * - `unavailable`: the browser has no Wake Lock (plain HTTP) or refused it even after a tap (e.g. battery saver).
 */
export type WakeLockState = 'held' | 'waiting' | 'unavailable'

/** The part of a granted lock (`WakeLockSentinel`) used here. */
export interface WakeLockSentinelLike {
  /** Gives the lock back. */
  release(): Promise<void>
  /** `release` also fires when the browser takes the lock away. */
  addEventListener(type: 'release', listener: () => void): void
}

/** The part of `navigator.wakeLock` used here; injected in tests. */
export interface WakeLockLike {
  /** Asks to keep the screen on; rejects when the browser refuses. */
  request(type: 'screen'): Promise<WakeLockSentinelLike>
}

/** What {@link createScreenWakeLock} needs. */
export interface ScreenWakeLockOptions {
  /** `navigator.wakeLock`; undefined outside a secure context. */
  wakeLock: WakeLockLike | undefined
  /** Called after every change of the state. */
  onChange: () => void
}

/** Keeps the screen on while the page is visible. */
export interface ScreenWakeLock {
  /** Current state, for display. */
  readonly state: WakeLockState
  /** Requests the lock and starts listening for taps and returns to the page. */
  start(): void
  /** Releases the lock and stops listening. */
  stop(): void
}

/**
 * Builds the wake lock. Nothing in it throws: keeping the screen on must not disturb recording.
 *
 * @remarks The browser takes the lock away whenever the page is hidden and never gives it back by itself, so it is
 * requested again on every return. Some browsers may want a tap first; therefore every tap anywhere on the page
 * tries again while the lock is not held.
 */
export function createScreenWakeLock({ wakeLock, onChange }: ScreenWakeLockOptions): ScreenWakeLock {
  let state: WakeLockState = wakeLock ? 'waiting' : 'unavailable'
  let sentinel: WakeLockSentinelLike | undefined
  /** True while a request runs, so fast taps do not collect several locks. */
  let requesting = false
  let stopped = false

  function setState(next: WakeLockState): void {
    if (state === next) return
    state = next
    onChange()
  }

  /** Gives a lock back; an error only means that the browser has already released it. */
  function giveBack(lock: WakeLockSentinelLike): void {
    lock.release().catch(() => {})
  }

  async function request(fromTap: boolean): Promise<void> {
    if (!wakeLock || stopped || requesting || sentinel) return
    requesting = true
    try {
      const granted = await wakeLock.request('screen')
      if (stopped) {
        giveBack(granted)
        return
      }
      sentinel = granted
      granted.addEventListener('release', () => {
        sentinel = undefined
        if (!stopped) setState('waiting')
      })
      setState('held')
    } catch {
      // Refused without a tap says little; refused after one means this phone will not do it for now.
      if (!stopped && fromTap) setState('unavailable')
    } finally {
      requesting = false
    }
  }

  const onClick = () => void request(true)
  const onVisibility = () => {
    if (document.visibilityState === 'visible') void request(false)
  }

  return {
    get state() {
      return state
    },
    start() {
      document.addEventListener('click', onClick)
      document.addEventListener('visibilitychange', onVisibility)
      void request(false)
    },
    stop() {
      stopped = true
      document.removeEventListener('click', onClick)
      document.removeEventListener('visibilitychange', onVisibility)
      if (sentinel) giveBack(sentinel)
      sentinel = undefined
    },
  }
}
