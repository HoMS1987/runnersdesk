import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createAccess, readJoinCode } from './access'
import { createProtocolCheck } from './protocol'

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
    expect(JSON.parse(fetch.mock.calls[0][1]!.body as string)).toEqual({ code, deviceId: 'phone', keyInBody: false, kind: 'Android', protocol: 1 })
  })

  it('keeps the key in the app and sends it with every request, also after the next start', async () => {
    const saved: string[] = []
    const fetch = vi.fn(async (_url: unknown, _init?: RequestInit) => new Response(JSON.stringify({ key: 'secret' })))
    vi.stubGlobal('fetch', fetch)
    const authorization = (call: number) => new Headers(fetch.mock.calls[call][1]?.headers).get('Authorization')
    const access = createAccess({ deviceId: 'app', kind: 'Android', appKey: { current: null, save: (key) => saved.push(key) } })
    await access.fetch('/api/clock')
    expect(authorization(0)).toBeNull()

    access.join(code, 'browser-id')
    await vi.advanceTimersByTimeAsync(0)
    expect(JSON.parse(fetch.mock.calls[1][1]!.body as string))
      .toEqual({ code, deviceId: 'app', keyInBody: true, kind: 'Android', sameDeviceAs: 'browser-id', protocol: 1 })
    expect(saved).toEqual(['secret'])
    await access.fetch('/api/clock', { method: 'POST', headers: { 'Content-Type': 'application/json' } })
    expect(authorization(2)).toBe('Bearer secret')
    expect(new Headers(fetch.mock.calls[2][1]?.headers).get('Content-Type')).toBe('application/json')

    const next = createAccess({ deviceId: 'app', kind: 'Android', appKey: { current: 'kept', save: () => {} } })
    await next.fetch('/api/clock')
    expect(authorization(3)).toBe('Bearer kept')
  })

  // Scanning again while connected ends the old key, and a request may still be on its way with it.
  it.each([
    ['app', { current: 'old', save: () => {} }],
    // The browser keeps its key in a cookie, which the page cannot see.
    ['browser', undefined],
  ])('takes a late refusal of the old key not for a missing access (%s)', async (_where, appKey) => {
    let answerOld: (r: Response) => void = () => {}
    vi.stubGlobal('fetch', vi.fn((url: string) => url.endsWith('/join')
      ? Promise.resolve(new Response(JSON.stringify({ key: 'new' })))
      : new Promise<Response>((resolve) => (answerOld = resolve))))
    const access = createAccess({ deviceId: 'app', kind: 'Android', appKey })
    const late = access.fetch('/api/clock')
    access.join(code)
    await vi.advanceTimersByTimeAsync(0)
    answerOld(status(401))
    await late
    expect(access.state).toBe('ok')
    // One that began with the new access counts.
    const refused = access.fetch('/api/clock')
    answerOld(status(401))
    await refused
    expect(access.state).toBe('missing')
  })

  // Without the key the app would believe that it is connected while the server refuses all its times.
  it('asks again when the answer with the key breaks off', async () => {
    const answers = [new Response('{'), new Response(JSON.stringify({ key: 'secret' }))]
    vi.stubGlobal('fetch', vi.fn(async () => answers.shift()!))
    const save = vi.fn()
    const access = createAccess({ deviceId: 'app', kind: 'Android', appKey: { current: null, save } })
    access.join(code)
    await vi.advanceTimersByTimeAsync(0)
    expect(access.state).toBe('joining')
    await vi.advanceTimersByTimeAsync(5000)
    expect(access.state).toBe('ok')
    expect(save.mock.calls).toEqual([['secret']])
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

  // The code must survive the update of the laptop, so that nobody has to scan again.
  it('keeps the code while the server speaks another version, and joins once it fits', async () => {
    let version = 2
    vi.stubGlobal('fetch', vi.fn(async () =>
      new Response(JSON.stringify({ protocol: version }), { status: version === 1 ? 200 : 409 })))
    const protocol = createProtocolCheck()
    const access = createAccess({ deviceId: 'phone', kind: 'Android', protocol })
    access.join(code)
    await vi.advanceTimersByTimeAsync(0)
    expect([access.state, protocol.state]).toEqual(['joining', 'phoneOlder'])
    version = 1
    await vi.advanceTimersByTimeAsync(5000)
    expect([access.state, protocol.state]).toEqual(['ok', 'ok'])
  })

  it.each(['request', 'join'])('forgets the version of the server once a %s does not reach it', async (kind) => {
    stubFetch(new TypeError('Failed to fetch'))
    const protocol = createProtocolCheck()
    protocol.note({ protocol: 2 })
    const access = createAccess({ deviceId: 'phone', kind: 'Android', protocol })
    if (kind === 'join') access.join(code)
    else await access.fetch('/api/clock').catch(() => {})
    await vi.advanceTimersByTimeAsync(0)
    expect(protocol.state).toBe('ok')
    access.stop()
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
