import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { provideTiming } from './timing'
import TimingLive from './TimingLive.vue'

// Test data only; no real club or runner data.
// Realistic UUID v7 ids: the first characters are a timestamp, so two phones set up in the same minute share them
// and only the random end tells them apart.
const deviceA = '01a29992-1111-7000-8000-0000aaaaaaaa'
const deviceB = '01a29992-2222-7000-8000-0000bbbbbbbb'

/** Local-time Unix ms for 2026-12-21 hh:mm:ss.mmm, so expected texts do not depend on the time zone. */
function at(h: number, m: number, s: number, ms = 0): number {
  return new Date(2026, 11, 21, h, m, s, ms).getTime()
}

/** Overview with two taps (newest first) and one device; extra fields can be overridden per test. */
function overview(over: Record<string, unknown> = {}) {
  return {
    taps: [
      { id: 't2', deviceId: deviceA, seq: 2, wallTs: at(10, 0, 5, 340), receivedAt: at(10, 0, 6, 120), serverTime: at(10, 0, 5, 380), precision: 'Exact' },
      { id: 't1', deviceId: deviceA, seq: 1, wallTs: at(10, 0, 1, 990), receivedAt: at(10, 0, 3, 0), serverTime: at(10, 0, 2, 20), precision: 'Exact' },
    ],
    devices: [{ deviceId: deviceA, tapCount: 2, lastOffsetMs: 30, lastRttMs: 41.6, lastContactAt: at(10, 0, 6), connected: true, number: null, name: null, kind: 'Other' }],
    now: at(10, 0, 7),
    ...over,
  }
}

/** Wraps a JSON body in a resolved fetch result; a 4xx/5xx init makes `response.ok` false. */
function answer(body: unknown, init?: ResponseInit) {
  return Promise.resolve(new Response(JSON.stringify(body), init))
}

/**
 * Fake hub connection that records the handlers the component registers.
 * @returns the fake `hub` to inject plus triggers: `signal` sends EventsStored, `reconnect` simulates a successful
 * automatic reconnect, `close` simulates a final close.
 */
function fakeHub() {
  const handlers = new Map<string, (...args: unknown[]) => void>()
  let reconnected: () => void = () => {}
  let closed: () => void = () => {}
  const hub = {
    on: vi.fn((name: string, cb: (...args: unknown[]) => void) => void handlers.set(name, cb)),
    onreconnecting: vi.fn(),
    onreconnected: vi.fn((cb: () => void) => void (reconnected = cb)),
    onclose: vi.fn((cb: () => void) => void (closed = cb)),
    start: vi.fn(() => Promise.resolve()),
    stop: vi.fn(() => Promise.resolve()),
  }
  return {
    hub,
    signal: () => handlers.get('EventsStored')?.(1),
    devicesChanged: () => handlers.get('DevicesChanged')?.(),
    reconnect: () => reconnected(),
    close: () => closed(),
  }
}

/** Mounts the list inside the connection the frame provides, with a fake hub (the only test hook, Spec 6.4). */
function mountLive(fake = fakeHub()) {
  const frame = defineComponent(() => {
    provideTiming(() => fake.hub)
    return () => h(TimingLive)
  })
  const wrapper = mount(frame)
  return { wrapper, fake }
}

// Proves the raw live list (Spec 6.4): loading, push-triggered reload with throttle, reconnect, hints, failures.
describe('TimingLive', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  /**
   * Lets the initial load and the catch-up load after start() (see startHub) happen and the second pass, so a
   * following signal starts from a quiet baseline: the next load is allowed immediately.
   */
  async function settle() {
    await flushPromises()
    await vi.advanceTimersByTimeAsync(2100)
    await flushPromises()
  }

  it('loads on open and shows the newest tap first with formatted times', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer(overview())))

    const { wrapper } = mountLive()
    await flushPromises()

    const rows = wrapper.findAll('tbody tr')
    expect(rows).toHaveLength(2)
    expect(rows[0].text()).toContain('aaaaaaaa')
    expect(rows[0].text()).toContain('10:00:05,3')
    expect(rows[0].text()).toContain('10:00:06,1')
    expect(rows[1].text()).toContain('10:00:02,0')
    expect(wrapper.text()).toContain('Eingegangene Zeiten')
    for (const head of ['Gerät', 'Nr.', 'Zeit', 'Geräteuhr', 'Empfangen']) expect(wrapper.text()).toContain(head)
    expect(wrapper.text()).toContain('Gerät aaaaaaaa: 2 Zeiten, Uhr +0,03 s (Laufzeit 42 ms)')
  })

  // Found in the hand test: two phones set up a few minutes apart showed 01a29992 and 01a29997.
  it('tells apart two phones whose ids share the timestamp prefix', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer({
      taps: [
        { id: 'x', deviceId: deviceA, seq: 1, wallTs: at(9, 0, 0), receivedAt: at(9, 0, 1), serverTime: at(9, 0, 0), precision: 'Exact' },
        { id: 'y', deviceId: deviceB, seq: 1, wallTs: at(9, 0, 0), receivedAt: at(9, 0, 1), serverTime: at(9, 0, 0), precision: 'Exact' },
      ],
      devices: [
        { deviceId: deviceA, tapCount: 1, lastOffsetMs: 0, lastRttMs: 10 },
        { deviceId: deviceB, tapCount: 1, lastOffsetMs: 0, lastRttMs: 10 },
      ],
    })))

    const { wrapper } = mountLive()
    await flushPromises()

    const labels = wrapper.findAll('tbody tr').map((row) => row.find('td').text())
    expect(new Set(labels).size).toBe(2)
    expect(wrapper.text()).toContain('Gerät aaaaaaaa: 1 Zeit,')
    expect(wrapper.text()).toContain('Gerät bbbbbbbb: 1 Zeit,')
  })

  it('lists connected phones only, with their last contact, which ages without a new answer', async () => {
    const phone = (deviceId: string, minutes: number, connected: boolean) =>
      ({ deviceId, tapCount: 1, lastOffsetMs: null, lastRttMs: null, lastContactAt: at(12, 0, 0) - minutes * 60_000, connected, number: null, name: null, kind: 'Other' })
    const third = '01a29992-3333-7000-8000-0000cccccccc'
    // The clock of the server differs from the one of this computer on purpose.
    vi.stubGlobal('fetch', vi.fn(() => answer({
      taps: [], devices: [phone(deviceA, 0, true), phone(deviceB, 5, false), phone(third, 125, true)], now: at(12, 0, 0),
    })))
    const { wrapper } = mountLive()
    await settle()

    const phones = () => wrapper.findAll('.devices li').map((li) => li.text())
    expect(phones()).toEqual([
      expect.stringContaining('aaaaaaaa Art unbekannt, 1 Zeit, gerade eben'),
      expect.stringContaining('cccccccc Art unbekannt, 1 Zeit, zuletzt vor 2 Std.'),
    ])
    // The page brings the age up to date every 10 s.
    await vi.advanceTimersByTimeAsync(3 * 60_000 + 10_000)
    expect(phones()[0]).toContain('zuletzt vor 3 Min.')
  })

  // The number alone would not say whose times these are once a phone has a name.
  it('calls a phone the same in the list of times, also after it was disconnected', async () => {
    const phone = (deviceId: string, number: number, name: string | null) =>
      ({ deviceId, tapCount: 1, lastOffsetMs: null, lastRttMs: null, lastContactAt: 0, connected: false, number, name, kind: 'Android' })
    const tap = (id: string, deviceId: string) =>
      ({ id, deviceId, seq: 1, wallTs: at(9, 0, 0), receivedAt: at(9, 0, 1), serverTime: null, precision: 'Unsynced' })
    vi.stubGlobal('fetch', vi.fn(() => answer({
      taps: [tap('x', deviceA), tap('y', deviceB)], devices: [phone(deviceA, 1, null), phone(deviceB, 2, 'Ziel links')], now: 0,
    })))
    const { wrapper } = mountLive()
    await flushPromises()
    expect(wrapper.findAll('tbody tr').map((row) => row.find('td').text())).toEqual(['Gerät 1', 'Ziel links'])
    expect(wrapper.text()).toContain('Ziel links: 1 Zeit, Uhr nicht abgeglichen')
  })

  it('says when no phone is connected and shows one as soon as it joins', async () => {
    let devices: unknown[] = []
    vi.stubGlobal('fetch', vi.fn(() => answer({ taps: [], devices, now: at(9, 0, 0) })))
    const { wrapper, fake } = mountLive()
    await settle()
    expect(wrapper.text()).toContain('Noch kein Gerät verbunden')

    devices = [{ deviceId: deviceA, tapCount: 0, lastOffsetMs: null, lastRttMs: null, lastContactAt: at(9, 0, 0), connected: true, number: 1, name: null, kind: 'Android' }]
    fake.devicesChanged()
    await flushPromises()

    expect(wrapper.get('.devices li').text()).toContain('Gerät 1 Android, 0 Zeiten, gerade eben')
  })

  it('disconnects a phone only after the question was answered with yes', async () => {
    const fetch = vi.fn((_url: string, init?: RequestInit) =>
      init?.method === 'DELETE' ? Promise.resolve(new Response(null, { status: 204 })) : answer(overview()))
    vi.stubGlobal('fetch', fetch)
    const deleted = () => fetch.mock.calls.filter(([, init]) => init?.method === 'DELETE').map(([url]) => url)
    const confirm = vi.fn((_question: string) => false)
    vi.stubGlobal('confirm', confirm)
    const { wrapper } = mountLive()
    await settle()

    await wrapper.get('.devices .disconnect').trigger('click')
    expect(confirm.mock.calls[0][0]).toContain('aaaaaaaa')
    expect(deleted()).toEqual([])

    confirm.mockReturnValue(true)
    const before = fetch.mock.calls.length
    await wrapper.get('.devices .disconnect').trigger('click')
    await flushPromises()
    expect(deleted()).toEqual([`/api/timing/devices/${deviceA}`])
    expect(fetch.mock.calls.length).toBe(before + 2)
  })

  it.each([[500, true], [404, false]])('after status %i on disconnecting shows an error: %s', async (status, shown) => {
    vi.stubGlobal('fetch', vi.fn((_url: string, init?: RequestInit) =>
      init?.method === 'DELETE' ? answer({}, { status }) : answer(overview())))
    vi.stubGlobal('confirm', () => true)
    const { wrapper } = mountLive()
    await settle()
    await wrapper.get('.devices .disconnect').trigger('click')
    await flushPromises()
    expect(wrapper.text().includes('konnte nicht getrennt werden')).toBe(shown)
  })

  it('shows an empty state', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer({ taps: [], devices: [] })))
    const { wrapper } = mountLive()
    await flushPromises()
    expect(wrapper.text()).toContain('Noch keine Zeiten')
  })

  it('marks approximate and unsynced taps', async () => {
    const body = overview({
      taps: [
        { id: 'a', deviceId: deviceB, seq: 1, wallTs: at(9, 0, 0), receivedAt: at(9, 0, 1), serverTime: at(9, 0, 0, 500), precision: 'Approximate' },
        { id: 'b', deviceId: deviceB, seq: 2, wallTs: at(9, 0, 2), receivedAt: at(9, 0, 3), serverTime: null, precision: 'Unsynced' },
      ],
      devices: [{ deviceId: deviceB, tapCount: 2, lastOffsetMs: null, lastRttMs: null }],
    })
    vi.stubGlobal('fetch', vi.fn(() => answer(body)))

    const { wrapper } = mountLive()
    await flushPromises()

    const rows = wrapper.findAll('tbody tr')
    expect(rows[0].text()).toContain('09:00:00,5 (ungenauer)')
    expect(rows[1].text()).toContain('Uhr nicht abgeglichen')
    expect(wrapper.text()).toContain('Gerät bbbbbbbb: 2 Zeiten, Uhr nicht abgeglichen')
  })

  // The count must rise right after the signal, with no timer advanced: proves the push reloads at once.
  it('reloads immediately on EventsStored when the last load is over a second ago', async () => {
    const fetch = vi.fn(() => answer(overview()))
    vi.stubGlobal('fetch', fetch)
    const { fake } = mountLive()
    await settle()
    const baseline = fetch.mock.calls.length

    fake.signal()
    await flushPromises()

    expect(fetch).toHaveBeenCalledTimes(baseline + 1)
  })

  // Throttle: first signal immediately, the rest coalesced into one reload at the end of the second, never dropped.
  it('coalesces signals within one second into one trailing load at the end of that second', async () => {
    const fetch = vi.fn(() => answer(overview()))
    vi.stubGlobal('fetch', fetch)
    const { fake } = mountLive()
    await settle()
    const baseline = fetch.mock.calls.length

    fake.signal()
    await vi.advanceTimersByTimeAsync(100)
    fake.signal()
    await vi.advanceTimersByTimeAsync(100)
    fake.signal()
    await flushPromises()
    expect(fetch).toHaveBeenCalledTimes(baseline + 1)

    // 1 s after the first load is at 1000 ms; 200 ms are gone, so 799 ms later it is still waiting.
    await vi.advanceTimersByTimeAsync(799)
    expect(fetch).toHaveBeenCalledTimes(baseline + 1)
    await vi.advanceTimersByTimeAsync(1)
    await flushPromises()
    expect(fetch).toHaveBeenCalledTimes(baseline + 2)

    await vi.advanceTimersByTimeAsync(5000)
    expect(fetch).toHaveBeenCalledTimes(baseline + 2)
  })

  it('reloads after the connection is re-established and joins a signal in the same second', async () => {
    const fetch = vi.fn(() => answer(overview()))
    vi.stubGlobal('fetch', fetch)
    const { fake } = mountLive()
    await settle()
    const baseline = fetch.mock.calls.length

    fake.reconnect()
    await flushPromises()
    expect(fetch).toHaveBeenCalledTimes(baseline + 1)

    // A signal right after the reconnect load is throttled into one trailing load, not an immediate second one.
    fake.signal()
    fake.signal()
    await flushPromises()
    expect(fetch).toHaveBeenCalledTimes(baseline + 1)
    await vi.advanceTimersByTimeAsync(1000)
    await flushPromises()
    expect(fetch).toHaveBeenCalledTimes(baseline + 2)
  })

  // A failed GET must not blank the list the operator is looking at.
  it('keeps the last data and shows an alert when a signal-triggered load fails, until the next success', async () => {
    let failing = false
    const fetch = vi.fn(() => (failing ? answer({}, { status: 500 }) : answer(overview())))
    vi.stubGlobal('fetch', fetch)
    const { wrapper, fake } = mountLive()
    await settle()
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)

    failing = true
    fake.signal()
    await flushPromises()
    expect(wrapper.get('[role="alert"]').text()).toContain('Liste konnte nicht geladen werden')
    expect(wrapper.findAll('tbody tr')).toHaveLength(2)

    failing = false
    await vi.advanceTimersByTimeAsync(1000)
    fake.signal()
    await flushPromises()
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
  })

  // withAutomaticReconnect does not cover a failed first start or a final close.
  /** Starts three loads, one a second, whose answers the test gives in any order. */
  async function threeLoads() {
    vi.stubGlobal('fetch', vi.fn(() => answer(overview())))
    const { wrapper, fake } = mountLive()
    await settle()
    const answers: ((response: Response) => void)[] = []
    vi.mocked(fetch).mockImplementation(() => new Promise((resolve) => answers.push(resolve)))
    for (let i = 0; i < 3; i++) {
      fake.signal()
      await vi.advanceTimersByTimeAsync(1000)
    }
    expect(answers).toHaveLength(3)
    /** Answers a load with this many times of the device. */
    const give = async (load: number, taps: number, status = 200) => {
      answers[load](new Response(JSON.stringify(overview({ devices: [{ ...overview().devices[0], tapCount: taps }] })), { status }))
      await flushPromises()
    }
    return { wrapper, give }
  }

  // While runners arrive, there is a signal every second. With a server that takes longer, every answer would be too late.
  it('shows answers also while newer ones are on their way', async () => {
    const { wrapper, give } = await threeLoads()
    await give(0, 11)
    expect(wrapper.text()).toContain('11 Zeiten')
    await give(1, 12)
    expect(wrapper.text()).toContain('12 Zeiten')
  })

  it('drops an answer that is older than the one shown', async () => {
    const { wrapper, give } = await threeLoads()
    await give(2, 13)
    await give(0, 11)
    await give(1, 12, 500)
    expect(wrapper.text()).toContain('13 Zeiten')
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
  })

  it('retries start every 5 s after a failed first start and after a final close', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer(overview())))
    const fake = fakeHub()
    fake.hub.start.mockRejectedValueOnce(new Error('down'))
    mountLive(fake)
    await flushPromises()
    expect(fake.hub.start).toHaveBeenCalledTimes(1)

    await vi.advanceTimersByTimeAsync(5000)
    expect(fake.hub.start).toHaveBeenCalledTimes(2)

    fake.close()
    await vi.advanceTimersByTimeAsync(5000)
    expect(fake.hub.start).toHaveBeenCalledTimes(3)
  })

  // Two retry chains would keep calling start() on a live connection for ever.
  it('keeps a single retry chain when the connection closes while a retry is pending', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer(overview())))
    const fake = fakeHub()
    fake.hub.start.mockRejectedValueOnce(new Error('down'))
    mountLive(fake)
    await flushPromises()

    await vi.advanceTimersByTimeAsync(2000)
    fake.close()
    await vi.advanceTimersByTimeAsync(500)
    fake.close()
    // The original retry (at 5 s) was replaced by the latest one (at 7.5 s).
    await vi.advanceTimersByTimeAsync(4999)
    expect(fake.hub.start).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(1)
    expect(fake.hub.start).toHaveBeenCalledTimes(2)

    // That start succeeds, so nothing may start again.
    await vi.advanceTimersByTimeAsync(30_000)
    expect(fake.hub.start).toHaveBeenCalledTimes(2)
  })

  it('stops the connection and all timers on unmount', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer(overview())))
    const fake = fakeHub()
    fake.hub.start.mockRejectedValue(new Error('down'))
    const { wrapper } = mountLive(fake)
    await flushPromises()

    wrapper.unmount()
    await vi.advanceTimersByTimeAsync(20_000)

    expect(fake.hub.stop).toHaveBeenCalled()
    expect(fake.hub.start).toHaveBeenCalledTimes(1)
  })
})
