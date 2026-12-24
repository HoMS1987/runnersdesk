import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createAccess, readJoinCode } from './access'

const code = 'K7QF2M9XPT'
const status = (value: number) => new Response(null, { status: value })

// Proves joining with the code of the laptop and noticing that the server no longer accepts the phone.
describe('access', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  /** Stubs fetch with one answer per call; the last one repeats. An Error means "out of reach". */
  function stubFetch(...answers: (number | Error)[]) {
    const stub = vi.fn(async (_url: unknown, _init?: RequestInit) => {
      const next = answers.length > 1 ? answers.shift()! : answers[0]
      if (next instanceof Error) throw next
      return status(next)
    })
    vi.stubGlobal('fetch', stub)
    return stub
  }

  it.each([
    [`#c=${code}`, code],
    [`#c=%20${code}%20`, code],
    [`#x=1&c=${code}`, code],
    ['', null],
    ['#', null],
    ['#c=', null],
    ['#main', null],
  ])('reads from %j the code %j', (hash, expected) => {
    expect(readJoinCode(hash)).toBe(expected)
  })

  it('sends code and device once and then has access', async () => {
    const fetch = stubFetch(200)
    const onChange = vi.fn()
    const access = createAccess({ deviceId: 'phone', kind: 'Android', baseUrl: 'http://192.0.2.10:5080', onChange })
    expect(access.state).toBe('unknown')

    access.join(code)
    expect(access.state).toBe('joining')
    await vi.advanceTimersByTimeAsync(60_000)

    expect(access.state).toBe('ok')
    expect(onChange).toHaveBeenCalledTimes(2)
    expect(fetch).toHaveBeenCalledTimes(1)
    expect(fetch.mock.calls[0][0]).toBe('http://192.0.2.10:5080/api/timing/join')
    expect(JSON.parse(fetch.mock.calls[0][1]!.body as string)).toEqual({ code, deviceId: 'phone', keyInBody: false, kind: 'Android' })
  })

  it('passes on what the laptop calls the phone, and joins even if the answer does not say', async () => {
    const answers = [new Response(JSON.stringify({ key: null, device: { number: 2, name: 'Ziel links' } })), new Response('{')]
    vi.stubGlobal('fetch', vi.fn(async () => answers.shift()!))
    const onLabel = vi.fn()
    const access = createAccess({ deviceId: 'phone', kind: 'Android', onLabel })
    for (let i = 0; i < 2; i++) {
      access.join(code)
      await vi.advanceTimersByTimeAsync(0)
      expect(access.state).toBe('ok')
    }
    expect(onLabel.mock.calls).toEqual([[{ number: 2, name: 'Ziel links' }]])
  })

  it('keeps trying while the server is out of reach or broken', async () => {
    const fetch = stubFetch(new TypeError('Failed to fetch'), 502, 200)
    const access = createAccess({ deviceId: 'phone', kind: 'Android' })
    access.join(code)
    await vi.advanceTimersByTimeAsync(4999)
    expect(fetch).toHaveBeenCalledTimes(1)
    expect(access.state).toBe('joining')
    await vi.advanceTimersByTimeAsync(5001)
    expect(fetch).toHaveBeenCalledTimes(3)
    expect(access.state).toBe('ok')
  })

  it('gives up on a wrong code and does not repeat it', async () => {
    const fetch = stubFetch(403)
    const access = createAccess({ deviceId: 'phone', kind: 'Android' })
    access.join(code)
    await vi.advanceTimersByTimeAsync(60_000)
    expect(access.state).toBe('wrongCode')
    expect(fetch).toHaveBeenCalledTimes(1)
  })

  it('ignores the answer to a code that was replaced', async () => {
    let answerFirst: (r: Response) => void = () => {}
    const fetch = vi.fn()
      .mockImplementationOnce(() => new Promise<Response>((resolve) => (answerFirst = resolve)))
      .mockImplementationOnce(async () => status(200))
    vi.stubGlobal('fetch', fetch)
    const access = createAccess({ deviceId: 'phone', kind: 'Android' })
    access.join('AAAAAAAAAA')
    access.join(code)
    await vi.advanceTimersByTimeAsync(0)
    answerFirst(status(403))
    await vi.advanceTimersByTimeAsync(0)
    expect(access.state).toBe('ok')
  })

  it('stops trying after stop', async () => {
    const fetch = stubFetch(new TypeError('Failed to fetch'))
    const access = createAccess({ deviceId: 'phone', kind: 'Android' })
    access.join(code)
    await vi.advanceTimersByTimeAsync(0)
    access.stop()
    await vi.advanceTimersByTimeAsync(60_000)
    expect(fetch).toHaveBeenCalledTimes(1)
  })

  it('notices from the answers whether the phone has access', async () => {
    stubFetch(200, 401, new TypeError('Failed to fetch'), 500, 200)
    const access = createAccess({ deviceId: 'phone', kind: 'Android' })
    const send = () => access.fetch('/api/clock').catch(() => {})
    const seen = []
    for (let i = 0; i < 5; i++) {
      await send()
      seen.push(access.state)
    }
    // Neither a missing connection nor a server error says anything about the access.
    expect(seen).toEqual(['ok', 'missing', 'missing', 'missing', 'ok'])
  })

  it.each([[403, 'wrongCode'], [502, 'joining']])('after answer %i to the code a refused request keeps the state %s', async (answer, expected) => {
    stubFetch(answer, 401)
    const access = createAccess({ deviceId: 'phone', kind: 'Android' })
    access.join(code)
    await vi.advanceTimersByTimeAsync(0)
    await access.fetch('/api/clock')
    expect(access.state).toBe(expected)
    access.stop()
  })
})
