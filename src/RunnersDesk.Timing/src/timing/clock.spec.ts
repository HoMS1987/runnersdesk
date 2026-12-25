import { afterEach, beforeEach, describe, expect, it, vi, type Mock } from 'vitest'
import { createClockSampler, createTimeBase, measure, monoNow, type ClockSampler } from './clock'
import { openEventStore, type EventStore } from './eventStore'
import type { Sender } from './sender'

/** Each test opens its own database, so tests never see each other's data. */
let counter = 0
const uniqueName = () => `clock-${Date.now()}-${counter++}`

/** Lets real asynchronous work run while fake timers stay frozen (only setTimeout/clearTimeout are faked). */
async function settle(): Promise<void> {
  const { setImmediate } = globalThis as unknown as { setImmediate: (callback: () => void) => void }
  for (let i = 0; i < 30; i++) await new Promise<void>((resolve) => setImmediate(resolve))
}

/** A clock the test moves by hand; mono and wall are independent so a stopped clock can be simulated. */
function fakeClock(mono = 1000, wall = 1_700_000_000_000) {
  const c = {
    mono: () => mono,
    wall: () => wall,
    advance(monoMs: number, wallMs = monoMs) {
      mono += monoMs
      wall += wallMs
    },
  }
  return c
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

/**
 * A fake server: answers with fixed t1/t2 and echoes t0. The phone clock moves 40 ms during the
 * request, so t3 - t0 = 40 and the server needed 10 ms (t2 - t1).
 */
function clockServer(clock: ReturnType<typeof fakeClock>, overrides: Record<string, unknown> = {}) {
  return vi.fn(async (_url: unknown, init?: RequestInit) => {
    const { t0 } = JSON.parse(init!.body as string) as { t0: number }
    clock.advance(40)
    return json({ t0, t1: 5000, t2: 5010, ...overrides })
  })
}

describe('monoNow', () => {
  // The monotonic clock is expressed as a Unix-scale number so it is comparable with server time.
  it('is on the Unix scale and does not run backwards', () => {
    const a = monoNow()
    const b = monoNow()
    expect(Math.abs(a - Date.now())).toBeLessThan(5000)
    expect(b).toBeGreaterThanOrEqual(a)
  })
})

describe('measure', () => {
  // Spec 6.5: the sample carries all four timestamps plus the wall clock at both phone-side points.
  it('sends t0 to /api/clock and returns t0..t3, w0 and w3', async () => {
    const clock = fakeClock(1000, 1_700_000_000_000)
    const fetchStub = clockServer(clock)

    const payload = await measure(fetchStub as unknown as typeof fetch, clock)

    expect(fetchStub).toHaveBeenCalledTimes(1)
    expect(fetchStub.mock.calls[0][0]).toBe('/api/clock')
    expect(payload).toEqual({ t0: 1000, t1: 5000, t2: 5010, t3: 1040, w0: 1_700_000_000_000, w3: 1_700_000_000_040 })
  })

  // The server joins its times with it after its clock has jumped, so it has to be stored with the measurement.
  it('keeps the stretch of the server clock', async () => {
    const clock = fakeClock()
    const answer = vi.fn(async (_url: unknown, init?: RequestInit) =>
      json({ ...(JSON.parse(init!.body as string) as object), t1: 5000, t2: 5010, serverBase: '019b0000-0000-7000-8000-000000000001' }))

    const payload = await measure(answer as unknown as typeof fetch, clock)

    expect(payload.serverBase).toBe('019b0000-0000-7000-8000-000000000001')
  })

  // In the Android app the page is not served by the server, so the call needs the server's address.
  it('puts the server address in front of the path when one is given', async () => {
    const clock = fakeClock()
    const fetchStub = clockServer(clock)

    await measure(fetchStub as unknown as typeof fetch, clock, 'http://192.168.1.20:5080')

    expect(fetchStub.mock.calls[0][0]).toBe('http://192.168.1.20:5080/api/clock')
  })

  it.each([
    ['a non-2xx status', () => json({ t0: 1000, t1: 1, t2: 2 }, 500)],
    ['a body of the wrong shape', () => json({ hello: 'world' })],
    ['a non-finite number', () => new Response('{"t0":1000,"t1":null,"t2":2}')],
    ['a t0 that is not echoed', () => json({ t0: 999, t1: 1, t2: 2 })],
  ])('throws on %s', async (_name, answer) => {
    const clock = fakeClock()
    const fetchStub = vi.fn(async () => answer())
    await expect(measure(fetchStub as unknown as typeof fetch, clock)).rejects.toThrow()
  })

  // A frozen monotonic clock inside one request makes t3 - t0 meaningless; the sample must not be stored.
  it('throws when the monotonic clock stood still during the request', async () => {
    const clock = fakeClock()
    const fetchStub = vi.fn(async (_url: unknown, init?: RequestInit) => {
      const { t0 } = JSON.parse(init!.body as string) as { t0: number }
      clock.advance(0, 60_000)
      return json({ t0, t1: 5000, t2: 5010 })
    })
    await expect(measure(fetchStub as unknown as typeof fetch, clock)).rejects.toThrow()
  })

  // A request that never answers must not block the sampler forever: abort after 5 s.
  // Fake timers are switched on inside the test, not in a nested describe, which Visual Studio cannot discover.
  it('aborts a hanging request after 5 seconds', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    try {
      const fetchStub = vi.fn(() => new Promise<Response>(() => {}))
      const result = measure(fetchStub as unknown as typeof fetch, fakeClock())
      const assertion = expect(result).rejects.toThrow()
      await vi.advanceTimersByTimeAsync(5000)
      await assertion
    } finally {
      vi.useRealTimers()
    }
  })
})

describe('createTimeBase', () => {
  // Spec 6.5: a stopped monotonic clock (suspended tab) shows up as a difference to the wall clock.
  it('keeps the id while both clocks move alike', () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    const id = base.id
    clock.advance(2000, 2000)
    expect(base.checkJump()).toBe(false)
    expect(base.id).toBe(id)
  })

  it('assigns a new id when the monotonic clock stood still while the wall clock moved', () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    const id = base.id
    clock.advance(0, 60_000)
    expect(base.checkJump()).toBe(true)
    expect(base.id).not.toBe(id)
  })

  // The reference point moves on every call, so one jump is reported once, not forever.
  it('reports a jump only once', () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    clock.advance(0, 60_000)
    expect(base.checkJump()).toBe(true)
    clock.advance(100, 100)
    expect(base.checkJump()).toBe(false)
  })

  it('tolerates a difference of exactly 1000 ms', () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    clock.advance(0, 1000)
    expect(base.checkJump()).toBe(false)
  })
})

describe('createClockSampler', () => {
  let store: EventStore
  let sampler: ClockSampler | undefined
  let trigger: Mock<() => void>
  let sender: Sender

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    store = await openEventStore(uniqueName())
    trigger = vi.fn<() => void>()
    sender = { trigger, stop: vi.fn(), lastError: null, connected: null, connectedAt: null }
  })

  afterEach(() => {
    sampler?.stop()
    sampler = undefined
    store.close()
    vi.useRealTimers()
  })

  const create = (clock: ReturnType<typeof fakeClock>, fetchStub: typeof fetch, baseUrl?: string) =>
    (sampler = createClockSampler({ store, timeBase: createTimeBase(clock), sender, fetch: fetchStub, clock, baseUrl }))

  // The sampler hands the server address of the Android app on to every measurement.
  it('measures against the given server address', async () => {
    const clock = fakeClock()
    const fetchStub = clockServer(clock)
    await create(clock, fetchStub as unknown as typeof fetch, 'http://192.168.1.20:5080').sampleNow()

    expect(fetchStub.mock.calls[0][0]).toBe('http://192.168.1.20:5080/api/clock')
  })

  // Spec 6.5: the event carries monoTs = t3 and wallTs = w3, and the current time base.
  it('stores a ClockSample, updates last and triggers the sender', async () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    sampler = createClockSampler({ store, timeBase: base, sender, clock, fetch: clockServer(clock) as unknown as typeof fetch })

    await sampler.sampleNow()

    const events = await store.list()
    expect(events).toHaveLength(1)
    expect(events[0]).toMatchObject({
      type: 'ClockSample',
      timeBase: base.id,
      monoTs: 1040,
      wallTs: 1_700_000_000_040,
      payload: { t0: 1000, t1: 5000, t2: 5010, t3: 1040, w0: 1_700_000_000_000, w3: 1_700_000_000_040 },
    })
    // offset ((5000-1000)+(5010-1040))/2 = 3985, round trip 40 - 10 = 30
    expect(sampler.last).toEqual({ offsetMs: 3985, rttMs: 30 })
    expect(trigger).toHaveBeenCalledTimes(1)
  })

  // Spec 6.8: the header's connection state also needs the outcome of the clock measurement, because the
  // outbox says nothing while nothing is pending.
  it('exposes the outcome and time of its last measurement and reports every change', async () => {
    const clock = fakeClock()
    const server = clockServer(clock)
    let fail = false
    const onChange = vi.fn()
    sampler = createClockSampler({
      store, timeBase: createTimeBase(clock), sender, clock, onChange,
      fetch: (async (...args: Parameters<typeof fetch>) => {
        if (fail) throw new TypeError('offline')
        return server(...args)
      }) as typeof fetch,
    })
    expect(sampler.lastOk).toBeNull()
    expect(sampler.lastAt).toBeNull()

    await sampler.sampleNow()
    expect(sampler.lastOk).toBe(true)
    expect(sampler.lastAt).toBe(1_700_000_000_040)
    expect(onChange).toHaveBeenCalledTimes(1)

    fail = true
    clock.advance(500)
    await sampler.sampleNow()
    expect(sampler.lastOk).toBe(false)
    expect(sampler.lastAt).toBe(1_700_000_000_540)
    expect(onChange).toHaveBeenCalledTimes(2)
  })

  // Spec 6.5: a timer may fire on wake before visibilitychange; the sample must not carry the frozen base.
  it('checks the time base before every measurement', async () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    const before = base.id
    sampler = createClockSampler({ store, timeBase: base, sender, clock, fetch: clockServer(clock) as unknown as typeof fetch })
    await sampler.sampleNow()
    clock.advance(0, 60_000) // frozen while the phone slept
    await sampler.sampleNow()
    expect(base.id).not.toBe(before)
    const events = await store.list()
    expect(events).toHaveLength(2)
    expect(events[0].timeBase).toBe(base.id)
    expect(events[1].timeBase).toBe(before)
  })

  it('stores nothing and does not throw when the network fails', async () => {
    const clock = fakeClock()
    create(clock, vi.fn(async () => { throw new TypeError('offline') }) as unknown as typeof fetch)
    await expect(sampler!.sampleNow()).resolves.toBeUndefined()
    expect(await store.list()).toHaveLength(0)
    expect(sampler!.last).toBeNull()
    expect(trigger).not.toHaveBeenCalled()
  })

  it('keeps the previous last value after a failed measurement', async () => {
    const clock = fakeClock()
    let fail = false
    const server = clockServer(clock)
    create(clock, (async (...args: Parameters<typeof fetch>) => {
      if (fail) throw new TypeError('offline')
      return server(...args)
    }) as typeof fetch)
    await sampler!.sampleNow()
    const before = sampler!.last
    fail = true
    await sampler!.sampleNow()
    expect(sampler!.last).toEqual(before)
    expect(await store.list()).toHaveLength(1)
  })

  // Only one request at a time: a second call joins the running measurement.
  it('runs only one measurement at a time', async () => {
    const clock = fakeClock()
    const fetchStub = clockServer(clock)
    create(clock, fetchStub as unknown as typeof fetch)
    const a = sampler!.sampleNow()
    const b = sampler!.sampleNow()
    expect(a).toBe(b)
    await a
    expect(fetchStub).toHaveBeenCalledTimes(1)
    expect(await store.list()).toHaveLength(1)
  })

  // A sample that spans a time base change would mix two bases, so it is dropped.
  it('discards a sample when the time base changed during the measurement', async () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    const server = clockServer(clock)
    const fetchStub = vi.fn(async (...args: Parameters<typeof fetch>) => {
      const response = await server(...args)
      clock.advance(0, 60_000) // the tab was frozen while the request ran
      base.checkJump()
      return response
    })
    sampler = createClockSampler({ store, timeBase: base, sender, clock, fetch: fetchStub as unknown as typeof fetch })
    await sampler.sampleNow()
    expect(await store.list()).toHaveLength(0)
    expect(sampler.last).toBeNull()
    expect(trigger).not.toHaveBeenCalled()
  })

  it('measures at once and then every 10 seconds', async () => {
    const clock = fakeClock()
    const fetchStub = clockServer(clock)
    create(clock, fetchStub as unknown as typeof fetch)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)

    await vi.advanceTimersByTimeAsync(9999)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)

    await vi.advanceTimersByTimeAsync(1)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(2)
  })

  it('takes no further samples after stop', async () => {
    const clock = fakeClock()
    const fetchStub = clockServer(clock)
    create(clock, fetchStub as unknown as typeof fetch)
    await settle()
    sampler!.stop()
    await vi.advanceTimersByTimeAsync(30_000)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)
    await sampler!.sampleNow()
    expect(fetchStub).toHaveBeenCalledTimes(1)
  })

  // Spec 6.5: after a time-base change the new base is measured at once, not at the next tick.
  it('measures again under the new time base when it changed during a running measurement', async () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    const server = clockServer(clock)
    let release!: () => void
    const gate = new Promise<void>((resolve) => (release = resolve))
    let calls = 0
    const fetchStub = vi.fn(async (...args: Parameters<typeof fetch>) => {
      if (++calls === 1) await gate
      return server(...args)
    })
    sampler = createClockSampler({ store, timeBase: base, sender, clock, fetch: fetchStub as unknown as typeof fetch })
    await settle()
    const oldId = base.id

    clock.advance(0, 60_000)
    expect(base.checkJump()).toBe(true)
    const second = sampler.sampleNow()
    release()
    await second

    expect(fetchStub).toHaveBeenCalledTimes(2)
    const events = await store.list()
    expect(events).toHaveLength(1)
    expect(events[0].timeBase).toBe(base.id)
    expect(events[0].timeBase).not.toBe(oldId)
  })

  // stop() while the request is pending: the late answer must change nothing.
  it('stores nothing, keeps last and leaves no timer when stopped during a request', async () => {
    const clock = fakeClock()
    const server = clockServer(clock)
    let release!: () => void
    const gate = new Promise<void>((resolve) => (release = resolve))
    const fetchStub = vi.fn(async (...args: Parameters<typeof fetch>) => {
      await gate
      return server(...args)
    })
    create(clock, fetchStub as unknown as typeof fetch)
    await settle()
    const running = sampler!.sampleNow()
    sampler!.stop()
    release()
    await running

    expect(await store.list()).toHaveLength(0)
    expect(sampler!.last).toBeNull()
    expect(trigger).not.toHaveBeenCalled()
    expect(vi.getTimerCount()).toBe(0)
  })

  // stop() lands while the event is being written: the event may land, last and trigger must not.
  it('does not update last or trigger when stopped during the store write', async () => {
    const clock = fakeClock()
    const base = createTimeBase(clock)
    let stopDuringRecord = () => {}
    const wrapped: EventStore = {
      ...store,
      record: async (e) => {
        stopDuringRecord()
        return store.record(e)
      },
    }
    sampler = createClockSampler({ store: wrapped, timeBase: base, sender, clock, fetch: clockServer(clock) as unknown as typeof fetch })
    stopDuringRecord = () => sampler!.stop()
    await sampler.sampleNow()
    await settle()

    expect(sampler.last).toBeNull()
    expect(trigger).not.toHaveBeenCalled()
    expect(vi.getTimerCount()).toBe(0)
  })
})
