import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createLogSender, type LogSender } from './logSender'
import type { DeviceLog, UnsentEntry } from './deviceLog'

/** A log with `count` lines that remembers what was marked as sent. */
function fakeLog(count: number) {
  let sent = 0
  const lines: UnsentEntry[] = Array.from({ length: count }, (_, i) => ({
    number: i + 1, at: 1, code: 'app.visible', detail: '', count: 1, lastAt: 1,
  }))
  const log: DeviceLog = {
    add: () => {},
    text: () => Promise.resolve(''),
    close: () => {},
    unsent: (limit) => Promise.resolve(lines.filter((l) => l.number > sent).slice(0, limit)),
    markSent: (number) => {
      sent = number
      return Promise.resolve()
    },
  }
  return { log, sent: () => sent }
}

// Proves that the log goes to the laptop after the times and never gets lost or in the way (design 6.13).
describe('logSender', () => {
  let sender: LogSender | undefined

  beforeEach(() => vi.useFakeTimers())
  afterEach(() => {
    sender?.stop()
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  /** Replaces fetch and returns the numbers of the lines in every request. */
  function stubFetch(respond: () => Promise<Response>) {
    const requests: { url: string; deviceId: string; numbers: number[] }[] = []
    vi.stubGlobal('fetch', (url: string, init: RequestInit) => {
      const body = JSON.parse(init.body as string) as { deviceId: string; entries: UnsentEntry[] }
      requests.push({ url, deviceId: body.deviceId, numbers: body.entries.map((e) => e.number) })
      return respond()
    })
    return requests
  }
  const ok = () => Promise.resolve(new Response(null, { status: 204 }))
  const yes = () => Promise.resolve(true)

  it('sends all lines in batches and then nothing more', async () => {
    const requests = stubFetch(ok)
    const { log, sent } = fakeLog(150)
    sender = createLogSender({ log, deviceId: 'phone', maySend: yes, baseUrl: 'http://10.0.0.5:5080', fetch: (...args) => globalThis.fetch(...args) })
    await vi.advanceTimersByTimeAsync(90_000)
    expect(requests.map((r) => r.numbers.length)).toEqual([100, 50])
    expect(requests[0]).toMatchObject({ url: 'http://10.0.0.5:5080/api/timing/log', deviceId: 'phone' })
    expect(sent()).toBe(150)
  })

  // In the Android app the key travels with this function; without it the server refuses the log.
  it('sends through the given function', async () => {
    const requests = stubFetch(ok)
    const own = vi.fn(ok)
    const { log, sent } = fakeLog(1)
    sender = createLogSender({ log, deviceId: 'phone', maySend: yes, fetch: own })
    await vi.advanceTimersByTimeAsync(30_000)
    expect(own).toHaveBeenCalledTimes(1)
    expect(requests).toEqual([])
    expect(sent()).toBe(1)
  })

  it('waits while times are open, also between two batches', async () => {
    const requests = stubFetch(ok)
    const { log } = fakeLog(150)
    const answers = [false, true, false]
    sender = createLogSender({ log, deviceId: 'phone', maySend: () => Promise.resolve(answers.shift() ?? false), fetch: (...args) => globalThis.fetch(...args) })
    await vi.advanceTimersByTimeAsync(30_000)
    expect(requests).toHaveLength(0)
    await vi.advanceTimersByTimeAsync(60_000)
    expect(requests).toHaveLength(1)
  })

  it('keeps the lines when the server fails and sends them in the next round', async () => {
    const answers = [
      () => Promise.reject(new TypeError('Failed to fetch')),
      () => Promise.resolve(new Response(null, { status: 500 })),
      ok,
    ]
    const requests = stubFetch(() => answers.shift()!())
    const { log, sent } = fakeLog(2)
    sender = createLogSender({ log, deviceId: 'phone', maySend: yes, fetch: (...args) => globalThis.fetch(...args) })
    await vi.advanceTimersByTimeAsync(60_000)
    expect(sent()).toBe(0)
    await vi.advanceTimersByTimeAsync(30_000)
    expect(requests.map((r) => r.numbers)).toEqual([[1, 2], [1, 2], [1, 2]])
    expect(sent()).toBe(2)
  })

  it('sends nothing after stop', async () => {
    const requests = stubFetch(ok)
    sender = createLogSender({ log: fakeLog(1).log, deviceId: 'phone', maySend: yes, fetch: (...args) => globalThis.fetch(...args) })
    sender.stop()
    await vi.advanceTimersByTimeAsync(60_000)
    expect(requests).toHaveLength(0)
  })
})
