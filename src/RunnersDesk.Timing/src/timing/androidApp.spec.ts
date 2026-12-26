import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ANDROID_APP_URL, ASK_AGAIN_MS, createAndroidAppCheck, REQUEST_TIMEOUT_MS } from './androidApp'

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
    expect(c.fetchFn.mock.calls).toEqual([[ANDROID_APP_URL, { method: 'HEAD', signal: expect.any(AbortSignal) }]])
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

  // At the edge of the Wi-Fi a request can hang without an error, and the browser itself waits for minutes.
  it('gives up a request that hangs and asks again', async () => {
    const told: boolean[] = []
    const fetchFn = vi
      .fn<typeof fetch>()
      .mockImplementationOnce((_url, init) => new Promise((_resolve, reject) => init!.signal!.addEventListener('abort', () => reject(new Error('Aborted.')))))
      .mockResolvedValueOnce(new Response(null, { status: 200 }))
    createAndroidAppCheck((has) => told.push(has), fetchFn).ask()
    await vi.advanceTimersByTimeAsync(REQUEST_TIMEOUT_MS)
    expect(told).toEqual([])
    await vi.advanceTimersByTimeAsync(ASK_AGAIN_MS)
    expect(told).toEqual([true])
  })

  it('takes only the answer to the last question', async () => {
    const told: boolean[] = []
    let answerFirst!: (response: Response) => void
    const fetchFn = vi
      .fn<typeof fetch>()
      .mockImplementationOnce(() => new Promise((resolve) => (answerFirst = resolve)))
      .mockResolvedValueOnce(new Response(null, { status: 200 }))
    const c = createAndroidAppCheck((has) => told.push(has), fetchFn)
    c.ask()
    c.ask()
    await vi.advanceTimersByTimeAsync(0)
    answerFirst(new Response(null, { status: 404 }))
    await vi.advanceTimersByTimeAsync(3 * ASK_AGAIN_MS)
    expect(told).toEqual([true])
    expect(fetchFn).toHaveBeenCalledTimes(2)
  })

  it('asks no more after the page is gone', async () => {
    const c = check(new TypeError('Failed to fetch'), 200)
    c.ask()
    c.stop()
    await vi.advanceTimersByTimeAsync(3 * ASK_AGAIN_MS)
    expect(c.fetchFn).toHaveBeenCalledTimes(1)
  })
})
