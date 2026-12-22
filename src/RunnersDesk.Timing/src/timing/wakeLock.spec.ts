import { afterEach, describe, expect, it, vi } from 'vitest'
import { createScreenWakeLock, type ScreenWakeLock, type WakeLockLike } from './wakeLock'

/** Fake of one granted lock; `drop` releases it the way the browser does, e.g. when the page is hidden. */
class FakeLock extends EventTarget {
  released = false
  release = vi.fn(async () => this.drop())
  drop() {
    this.released = true
    this.dispatchEvent(new Event('release'))
  }
}

/** Fake `navigator.wakeLock`; `deny` makes requests fail like a browser that refuses. */
function fakeWakeLock() {
  const locks: FakeLock[] = []
  const fake = {
    deny: false,
    locks,
    request: vi.fn(async () => {
      if (fake.deny) throw new DOMException('refused', 'NotAllowedError')
      const lock = new FakeLock()
      locks.push(lock)
      return lock
    }),
  }
  return fake
}

/** Lets pending promises finish. */
const settle = () => new Promise((resolve) => setTimeout(resolve, 0))

function setVisibility(state: DocumentVisibilityState) {
  Object.defineProperty(document, 'visibilityState', { value: state, configurable: true })
  document.dispatchEvent(new Event('visibilitychange'))
}

describe('screen wake lock', () => {
  let screenLock: ScreenWakeLock | undefined

  afterEach(() => {
    screenLock?.stop()
    screenLock = undefined
    Reflect.deleteProperty(document, 'visibilityState')
  })

  function start(wakeLock: WakeLockLike | undefined) {
    const onChange = vi.fn()
    screenLock = createScreenWakeLock({ wakeLock, onChange })
    screenLock.start()
    return { lock: screenLock, onChange }
  }

  it('holds the screen from the start where the browser allows it without a tap', async () => {
    const fake = fakeWakeLock()
    const { lock, onChange } = start(fake)
    await settle()
    expect(fake.request).toHaveBeenCalledWith('screen')
    expect(lock.state).toBe('held')
    expect(onChange).toHaveBeenCalled()
  })

  // Plain HTTP in the local network: the browser does not offer the API at all.
  it('is unavailable without the API', async () => {
    const { lock } = start(undefined)
    document.dispatchEvent(new Event('click'))
    await settle()
    expect(lock.state).toBe('unavailable')
  })

  // A refusal without a tap may only mean that the browser wants one first, so it is no reason to warn yet.
  it('waits for a tap when the request at the start is refused, then holds the screen', async () => {
    const fake = fakeWakeLock()
    fake.deny = true
    const { lock } = start(fake)
    await settle()
    expect(lock.state).toBe('waiting')

    fake.deny = false
    document.dispatchEvent(new Event('click'))
    await settle()
    expect(lock.state).toBe('held')
  })

  // For example in battery saver mode. Later taps try again, because the mode can be switched off.
  it('is unavailable when refused even after a tap, and recovers with a later tap', async () => {
    const fake = fakeWakeLock()
    fake.deny = true
    const { lock } = start(fake)
    await settle()
    document.dispatchEvent(new Event('click'))
    await settle()
    expect(lock.state).toBe('unavailable')

    fake.deny = false
    document.dispatchEvent(new Event('click'))
    await settle()
    expect(lock.state).toBe('held')
  })

  // The browser releases the lock whenever the page is hidden and never gives it back by itself.
  it('requests the lock again when the helper returns to the page', async () => {
    const fake = fakeWakeLock()
    const { lock } = start(fake)
    await settle()
    setVisibility('hidden')
    fake.locks[0]!.drop()
    await settle()
    expect(lock.state).toBe('waiting')
    expect(fake.request).toHaveBeenCalledTimes(1)

    setVisibility('visible')
    await settle()
    expect(lock.state).toBe('held')
    expect(fake.request).toHaveBeenCalledTimes(2)
  })

  // Every "Zeit" tap is a click; fast taps must not pile up locks nobody releases.
  it('keeps a single lock during fast taps', async () => {
    const fake = fakeWakeLock()
    start(fake)
    for (let i = 0; i < 5; i++) document.dispatchEvent(new Event('click'))
    await settle()
    document.dispatchEvent(new Event('click'))
    await settle()
    expect(fake.request).toHaveBeenCalledTimes(1)
  })

  it('releases the lock and reacts to nothing after stop', async () => {
    const fake = fakeWakeLock()
    const { lock } = start(fake)
    await settle()
    lock.stop()
    await settle()
    expect(fake.locks[0]!.release).toHaveBeenCalledOnce()

    document.dispatchEvent(new Event('click'))
    setVisibility('visible')
    await settle()
    expect(fake.request).toHaveBeenCalledTimes(1)
  })

  // Otherwise a page that is gone would keep the screen on.
  it('releases a lock that is granted only after stop', async () => {
    const fake = fakeWakeLock()
    const { lock } = start(fake)
    lock.stop()
    await settle()
    expect(fake.locks[0]!.release).toHaveBeenCalledOnce()
    expect(lock.state).not.toBe('held')
  })
})
