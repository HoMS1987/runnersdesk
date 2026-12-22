import { describe, expect, it, vi } from 'vitest'
import { FAILED_PATTERN, SAVED_PATTERN, createTapFeedback, type HapticsLike } from './feedback'

/** Lets the dynamic loading of the plugin finish. */
const settle = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('tap feedback', () => {
  it('vibrates briefly in the browser when a time is saved', () => {
    const vibrate = vi.fn(() => true)
    createTapFeedback({ nativeApp: false, vibrate }).saved()
    expect(vibrate).toHaveBeenCalledWith(SAVED_PATTERN)
  })

  // A different pattern, so the helper notices without looking that this tap did not count.
  it('vibrates twice and longer when a time could not be saved', () => {
    const vibrate = vi.fn(() => true)
    createTapFeedback({ nativeApp: false, vibrate }).failed()
    expect(vibrate).toHaveBeenCalledWith(FAILED_PATTERN)
  })

  // Safari on the iPhone has no vibration; the visual flash still works there.
  it('does nothing when the browser cannot vibrate', () => {
    expect(() => createTapFeedback({ nativeApp: false, vibrate: undefined }).saved()).not.toThrow()
  })

  it('uses the haptics plugin in the Android app', async () => {
    const haptics: HapticsLike = { impact: vi.fn(async () => {}), notification: vi.fn(async () => {}) }
    const vibrate = vi.fn(() => true)
    const feedback = createTapFeedback({ nativeApp: true, vibrate, loadHaptics: async () => haptics })
    feedback.saved()
    feedback.failed()
    await settle()
    expect(haptics.impact).toHaveBeenCalledWith({ style: 'LIGHT' })
    expect(haptics.notification).toHaveBeenCalledWith({ type: 'ERROR' })
    expect(vibrate).not.toHaveBeenCalled()
  })

  // Feedback is a nicety; a broken vibration must never disturb recording a time.
  it('swallows errors of the vibration', async () => {
    const haptics: HapticsLike = {
      impact: vi.fn(async () => { throw new Error('no vibrator') }),
      notification: vi.fn(async () => { throw new Error('no vibrator') }),
    }
    const feedback = createTapFeedback({ nativeApp: true, vibrate: undefined, loadHaptics: async () => haptics })
    expect(() => feedback.saved()).not.toThrow()
    await settle()
    const throwing = createTapFeedback({ nativeApp: false, vibrate: () => { throw new Error('blocked') } })
    expect(() => throwing.saved()).not.toThrow()
  })
})
