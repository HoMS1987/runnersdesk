import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ANDROID_APP_URL, ASK_AGAIN_MS, createAndroidAppCheck } from './androidApp'

beforeEach(() => vi.useFakeTimers())
afterEach(() => vi.useRealTimers())

/** A check whose server gives these answers one after the other; an error stands for a lost connection. */
function check(...answers: (number | Error)[]) {
  const told: boolean[] = []
  const fetchFn = vi.fn(async (_url: unknown, _init?: RequestInit) => {
    const answer = answers.shift()!
    if (answer instanceof Error) throw answer
    return new Response(null, { status: answer })
  })
  return { told, fetchFn, ...createAndroidAppCheck((has) => told.push(has), fetchFn) }
}

describe('createAndroidAppCheck', () => {
  it.each([
    [200, true],
    [404, false],
  ])('takes %i as the answer and asks no more', async (status, has) => {
    const c = check(status)
    c.ask()
    await vi.advanceTimersByTimeAsync(3 * ASK_AGAIN_MS)
    expect(c.told).toEqual([has])
    expect(c.fetchFn.mock.calls).toEqual([[ANDROID_APP_URL, { method: 'HEAD' }]])
  })

  // Otherwise a dropout of the Wi-Fi right after scanning would hide the app for the whole visit.
  it('takes neither a lost connection nor a server in trouble as "no app", but asks again', async () => {
    const c = check(new TypeError('Failed to fetch'), 503, 200)
    c.ask()
    await vi.advanceTimersByTimeAsync(ASK_AGAIN_MS)
    expect(c.told).toEqual([])
    await vi.advanceTimersByTimeAsync(ASK_AGAIN_MS)
    expect(c.told).toEqual([true])
  })

  it('asks no more after the page is gone', async () => {
    const c = check(new TypeError('Failed to fetch'), 200)
    c.ask()
    c.stop()
    await vi.advanceTimersByTimeAsync(3 * ASK_AGAIN_MS)
    expect(c.fetchFn).toHaveBeenCalledTimes(1)
  })
})
