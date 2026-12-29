import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { TimingEventDto, UploadRequest, UploadResponse } from './contract'
import { openEventStore, type EventStore } from './eventStore'
import { createProtocolCheck } from './protocol'
import { createSender, type Sender } from './sender'

/** Each test opens its own database, so tests never see each other's data. */
let counter = 0
const uniqueName = () => `sender-${Date.now()}-${counter++}`

const TIME_BASE = '00000000-0000-7000-8000-000000000001'
const tap = () => ({ type: 'Tap' as const, timeBase: TIME_BASE, monoTs: 1, wallTs: 2, payload: null })

/**
 * Lets real asynchronous work (IndexedDB, promise chains) run while fake timers stay frozen.
 * Only setTimeout and clearTimeout are faked, so setImmediate still yields to the event loop.
 */
async function settle(): Promise<void> {
  // The test runs on Node, but the app's tsconfig has no Node types, hence the cast.
  const { setImmediate } = globalThis as unknown as { setImmediate: (callback: () => void) => void }
  for (let i = 0; i < 30; i++) await new Promise<void>((resolve) => setImmediate(resolve))
}

/** Builds a Response with a JSON body. */
const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

/** A fake server that stores every id it receives and answers like the real endpoint. */
function okServer() {
  const requests: UploadRequest[] = []
  const stored = new Set<string>()
  const fetchStub = vi.fn(async (_url: unknown, init?: RequestInit) => {
    const body = JSON.parse(init!.body as string) as UploadRequest
    requests.push(body)
    body.events.forEach((e) => stored.add(e.id))
    return json({ stored: body.events.map((e) => e.id), rejected: [] } satisfies UploadResponse)
  })
  return { requests, stored, fetchStub }
}

describe('sender', () => {
  let store: EventStore
  let sender: Sender | undefined

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    store = await openEventStore(uniqueName())
  })

  afterEach(() => {
    sender?.stop()
    sender = undefined
    store.close()
    vi.useRealTimers()
  })

  const start = (fetchStub: typeof fetch, onChange?: () => void, baseUrl?: string) =>
    (sender = createSender({ store, fetch: fetchStub, onChange, baseUrl }))

  // In the Android app the page is not served by the server, so the upload needs the server's address.
  it('sends to the given server address', async () => {
    const server = okServer()
    await store.record(tap())
    start(server.fetchStub as unknown as typeof fetch, undefined, 'http://192.168.1.20:5080').trigger()
    await settle()

    expect(server.fetchStub.mock.calls[0][0]).toBe('http://192.168.1.20:5080/api/timing/events')
  })

  // The laptop was set back to a backup: everything it confirmed before goes out once more, in the same pass.
  it('sends everything again when the server restored a backup', async () => {
    let restore = 'r1'
    const received: string[][] = []
    const fetchStub = vi.fn(async (_url: unknown, init?: RequestInit) => {
      const ids = (JSON.parse(init!.body as string) as UploadRequest).events.map((e) => e.id)
      received.push(ids)
      return json({ stored: ids, rejected: [], server: { id: 'laptop', restore } })
    })
    const batches: number[] = []
    const old = [await store.record(tap()), await store.record(tap())].map((e) => e.id)
    sender = createSender({ store, fetch: fetchStub as unknown as typeof fetch, onBatch: (b) => batches.push(b.sentAgain) })
    sender.trigger()
    await settle()

    restore = 'r2'
    const next = await store.record(tap())
    sender.trigger()
    await settle()

    expect(received).toEqual([old, [next.id], old])
    expect(batches).toEqual([0, 2, 0])
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 3, rejected: 0 })
  })

  /** Server that says who it is and stores everything. */
  function namedServer(id: string) {
    const received: string[][] = []
    const fetchStub = vi.fn(async (_url: unknown, init?: RequestInit) => {
      const { events } = JSON.parse(init!.body as string) as UploadRequest
      expect(events.every((e) => !('server' in e) && !('status' in e))).toBe(true)
      received.push(events.map((e) => e.id))
      return json({ stored: events.map((e) => e.id), rejected: [], server: { id, restore: 'r1' } })
    })
    return { received, start: () => start(fetchStub as unknown as typeof fetch).trigger() }
  }

  // The phone has scanned the code of another club. An empty upload finds that out; the waiting time stays.
  it('asks which server it is before it sends what is for a certain one', async () => {
    const waiting = await store.record(tap())
    await store.noteServer({ id: 'laptop', restore: 'r1' })

    await store.leaveServer()
    const other = namedServer('other')
    other.start()
    await settle()
    expect(other.received).toEqual([[]])
    expect((await store.held()).taps.map((e) => e.id)).toEqual([waiting.id])
    sender!.stop()

    // Back at the first one: nobody has to do anything, and it does not take another round.
    await store.leaveServer()
    const laptop = namedServer('laptop')
    laptop.start()
    await settle()
    expect(laptop.received).toEqual([[], [waiting.id]])
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 1, rejected: 0 })
  })

  // A server that does not say who it is must not leave the times on the phone without a question.
  it('holds times for a certain server when the answer does not say which one it is', async () => {
    const waiting = await store.record(tap())
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.leaveServer()
    const server = okServer()
    start(server.fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect((await store.held()).ask?.taps.map((e) => e.id)).toEqual([waiting.id])
    expect(server.requests.map((r) => r.events)).toEqual([[]])
  })

  // Basic path: everything open goes out in one request, without the local status field.
  it('sends all pending events in one request and confirms them', async () => {
    const server = okServer()
    await store.record(tap())
    await store.record(tap())
    start(server.fetchStub as unknown as typeof fetch).trigger()
    await settle()

    expect(server.fetchStub).toHaveBeenCalledTimes(1)
    expect(server.fetchStub.mock.calls[0][0]).toBe('/api/timing/events')
    const init = server.fetchStub.mock.calls[0][1]!
    expect(init.method).toBe('POST')
    expect(server.requests[0].events).toHaveLength(2)
    expect(server.requests[0].events[0]).not.toHaveProperty('status')
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 2, rejected: 0 })
    expect(sender!.connected).toBe(true)
    expect(sender!.lastError).toBeNull()
  })

  // Lost response: the server stored the batch but the phone never heard back, so it resends.
  it('resends the same ids after a lost response and then confirms them', async () => {
    const server = okServer()
    await store.record(tap())
    await store.record(tap())
    let first = true
    const flaky = vi.fn(async (url: unknown, init?: RequestInit) => {
      const response = await server.fetchStub(url, init)
      if (first) {
        first = false
        throw new TypeError('connection lost')
      }
      return response
    })
    start(flaky as unknown as typeof fetch).trigger()
    await settle()
    expect(await store.counts()).toEqual({ saved: 2, confirmed: 0, rejected: 0 })
    expect(sender!.lastError).not.toBeNull()
    expect(sender!.connected).toBe(false)

    await vi.advanceTimersByTimeAsync(1000)
    await settle()
    expect(server.requests[1].events.map((e) => e.id)).toEqual(server.requests[0].events.map((e) => e.id))
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 2, rejected: 0 })
    expect(sender!.lastError).toBeNull()
  })

  // Review focus 2: every kind of failure leaves the events saved and retries after 1 s, then 2 s.
  const failures: [string, () => Promise<Response>][] = [
    ['an HTTP 500', async () => json({ error: 'boom' }, 500)],
    ['a broken JSON body', async () => new Response('{not json', { status: 200 })],
    ['a wrong-shaped body', async () => json({ stored: 'nope' })],
    ['a network error', async () => { throw new TypeError('offline') }],
  ]
  it.each(failures)('keeps events saved and backs off 1 s, then 2 s after %s', async (_name, answer) => {
    await store.record(tap())
    const fetchStub = vi.fn(answer)
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)
    expect((await store.counts()).saved).toBe(1)
    expect(sender!.lastError).not.toBeNull()

    await vi.advanceTimersByTimeAsync(999)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(1)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(2)

    await vi.advanceTimersByTimeAsync(1999)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(2)
    await vi.advanceTimersByTimeAsync(1)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(3)
    expect((await store.counts()).saved).toBe(1)
  })

  // The wait grows 1, 2, 4, 8, 16, 30, 30 s and falls back to 1 s after a success.
  it('follows the backoff sequence and resets it after a success', async () => {
    await store.record(tap())
    let failing = true
    const fetchStub = vi.fn(async (_u: unknown, init?: RequestInit) => {
      if (failing) throw new TypeError('offline')
      const body = JSON.parse(init!.body as string) as UploadRequest
      return json({ stored: body.events.map((e) => e.id), rejected: [] })
    })
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    for (const wait of [1, 2, 4, 8, 16, 30, 30]) {
      const before = fetchStub.mock.calls.length
      await vi.advanceTimersByTimeAsync(wait * 1000 - 1)
      await settle()
      expect(fetchStub.mock.calls.length).toBe(before)
      await vi.advanceTimersByTimeAsync(1)
      await settle()
      expect(fetchStub.mock.calls.length).toBe(before + 1)
    }
    // Succeed once, fail again with a new event: the wait is 1 s again.
    failing = false
    await vi.advanceTimersByTimeAsync(30_000)
    await settle()
    expect((await store.counts()).saved).toBe(0)
    failing = true
    await store.record(tap())
    sender!.trigger()
    await settle()
    const before = fetchStub.mock.calls.length
    await vi.advanceTimersByTimeAsync(1000)
    await settle()
    expect(fetchStub.mock.calls.length).toBe(before + 1)
  })

  // Review focus 3: batches of at most 100, in seq order, sent one after the other without waiting.
  it('sends 250 pending events as 100, 100 and 50 in seq order', async () => {
    const server = okServer()
    for (let i = 0; i < 250; i++) await store.record(tap())
    start(server.fetchStub as unknown as typeof fetch).trigger()
    // 250 confirmations in IndexedDB take many event-loop turns; wait until all batches are through.
    for (let i = 0; i < 50 && (await store.counts()).saved > 0; i++) await settle()

    expect(server.requests.map((r) => r.events.length)).toEqual([100, 100, 50])
    const seqs = server.requests.flatMap((r) => r.events.map((e: TimingEventDto) => e.seq))
    expect(seqs).toEqual([...seqs].sort((a, b) => a - b))
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 250, rejected: 0 })
  })

  // Permanent refusals are final: the event is not offered again.
  it('marks rejected events and does not send them again', async () => {
    const [a, b] = [await store.record(tap()), await store.record(tap())]
    const fetchStub = vi.fn(async (_u: unknown, init?: RequestInit) => {
      const body = JSON.parse(init!.body as string) as UploadRequest
      const ids = body.events.map((e) => e.id)
      return json({ stored: ids.filter((id) => id === a.id), rejected: [{ id: b.id, reason: 'invalid' }] })
    })
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 1, rejected: 1 })
    await store.record(tap())
    sender!.trigger()
    await settle()
    const second = JSON.parse(fetchStub.mock.calls[1][1]!.body as string) as UploadRequest
    expect(second.events.map((e) => e.id)).not.toContain(b.id)
  })

  // The storage of the phone fell back to an earlier state, so it gave out numbers again that the server already has.
  it('sends an event with a new number when only the number was taken', async () => {
    const [a, b] = [await store.record(tap()), await store.record(tap())]
    const seqs: Record<string, number>[] = []
    const fetchStub = vi.fn(async (_u: unknown, init?: RequestInit) => {
      const { events, renumbers } = JSON.parse(init!.body as string) as UploadRequest
      expect(renumbers).toBe(true)
      seqs.push(Object.fromEntries(events.map((e) => [e.id, e.seq])))
      return seqs.length === 1
        ? json({ stored: [], rejected: [{ id: a.id, reason: 'conflict', nextSeq: 8 }, { id: b.id, reason: 'conflict', nextSeq: null }] })
        : json({ stored: events.map((e) => e.id), rejected: [] })
    })
    const onBatch = vi.fn()
    sender = createSender({ store, fetch: fetchStub as unknown as typeof fetch, onBatch })
    sender.trigger()
    await settle()
    await vi.advanceTimersByTimeAsync(5000)
    await settle()

    expect(seqs).toEqual([{ [a.id]: 1, [b.id]: 2 }, { [a.id]: 8 }])
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 1, rejected: 1 })
    expect(onBatch.mock.calls[0][0]).toMatchObject({ renumbered: 1, rejected: [{ seq: 2, reason: 'conflict' }] })
  })

  // A malformed entry in `rejected` (null or non-string id) must not throw away the valid part of the answer:
  // the stored ids were really stored, and discarding them would make the phone resend them forever.
  it('skips rejected entries without a string id and still applies the rest', async () => {
    const [a, b] = [await store.record(tap()), await store.record(tap())]
    const fetchStub = vi.fn(async () =>
      json({ stored: [a.id], rejected: [{ id: null, reason: 'x' }, { reason: 'y' }, { id: b.id, reason: 'invalid' }, 7] }))
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 1, rejected: 1 })
    expect(sender!.connected).toBe(true)
  })

  // The app compares this moment with the clock sampler's to show the newer connection result (Spec 6.8).
  it('records when the connection state last changed by an attempt', async () => {
    await store.record(tap())
    const failing = vi.fn(async () => { throw new TypeError('offline') })
    start(failing as unknown as typeof fetch)
    expect(sender!.connectedAt).toBeNull()
    const before = Date.now()
    sender!.trigger()
    await settle()
    expect(sender!.connected).toBe(false)
    expect(sender!.connectedAt).toBeGreaterThanOrEqual(before)
  })

  // The server may answer with ids this batch did not contain; they must not touch other events.
  it('ignores ids in the response that were not in the batch', async () => {
    const early = await store.record(tap())
    const fetchStub = vi.fn(async () => json({ stored: ['unknown-id'], rejected: [{ id: 'other', reason: 'invalid' }] }))
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect(early.status).toBe('saved')
    expect(await store.counts()).toEqual({ saved: 1, confirmed: 0, rejected: 0 })
  })

  // Only one request at a time, but a trigger during a request must not be lost.
  it('does not start a second request while one is running, but runs one more pass afterwards', async () => {
    await store.record(tap())
    let release!: () => void
    const gate = new Promise<void>((resolve) => (release = resolve))
    const requests: UploadRequest[] = []
    const fetchStub = vi.fn(async (_u: unknown, init?: RequestInit) => {
      const body = JSON.parse(init!.body as string) as UploadRequest
      requests.push(body)
      if (requests.length === 1) await gate
      return json({ stored: body.events.map((e) => e.id), rejected: [] })
    })
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)

    await store.record(tap())
    sender!.trigger()
    sender!.trigger()
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)

    release()
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(2)
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 2, rejected: 0 })
  })

  // While something stays pending after a successful answer, the sender asks again every 5 s.
  it('polls every 5 s while events stay pending and stops when nothing is pending', async () => {
    await store.record(tap())
    // Answers success but stores nothing, so the event stays pending.
    const fetchStub = vi.fn(async () => json({ stored: [], rejected: [] }))
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(4999)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(1)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(2)

    // Nothing pending any more: the next poll finds nothing to send, and polling then stops.
    await store.markConfirmed((await store.pending(10)).map((e) => e.id))
    await vi.advanceTimersByTimeAsync(5000)
    await settle()
    await vi.advanceTimersByTimeAsync(60_000)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(2)
  })

  // connected is null until the first attempt; onChange fires after attempts.
  it('reports connected and calls onChange after every attempt', async () => {
    await store.record(tap())
    const onChange = vi.fn()
    let fail = true
    const fetchStub = vi.fn(async (_u: unknown, init?: RequestInit) => {
      if (fail) throw new TypeError('offline')
      const body = JSON.parse(init!.body as string) as UploadRequest
      return json({ stored: body.events.map((e) => e.id), rejected: [] })
    })
    start(fetchStub as unknown as typeof fetch, onChange)
    expect(sender!.connected).toBeNull()
    sender!.trigger()
    await settle()
    expect(sender!.connected).toBe(false)
    expect(onChange).toHaveBeenCalled()
    const calls = onChange.mock.calls.length
    fail = false
    await vi.advanceTimersByTimeAsync(1000)
    await settle()
    expect(sender!.connected).toBe(true)
    expect(onChange.mock.calls.length).toBeGreaterThan(calls)
  })

  // After stop, nothing may run: not a pending timer, not a trigger.
  it('sends nothing after stop', async () => {
    await store.record(tap())
    const fetchStub = vi.fn(async () => {
      throw new TypeError('offline')
    })
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)
    sender!.stop()
    await vi.advanceTimersByTimeAsync(60_000)
    sender!.trigger()
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)
  })

  // Fix round 1, finding 1: a throwing UI callback must not strand events.
  it('keeps sending and retrying when onChange throws', async () => {
    await store.record(tap())
    let fail = true
    const fetchStub = vi.fn(async (_u: unknown, init?: RequestInit) => {
      if (fail) throw new TypeError('offline')
      const body = JSON.parse(init!.body as string) as UploadRequest
      return json({ stored: body.events.map((e) => e.id), rejected: [] })
    })
    start(fetchStub as unknown as typeof fetch, () => {
      throw new Error('refresh failed')
    }).trigger()
    await settle()
    expect(vi.getTimerCount()).toBe(1)
    fail = false
    await vi.advanceTimersByTimeAsync(1000)
    await settle()
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 1, rejected: 0 })
  })

  it('reports every failed attempt with its reason, and goes on when the listener throws', async () => {
    await store.record(tap())
    const answers = [new TypeError('offline'), new TypeError('offline'), json({}, 500), null]
    const fetchStub = vi.fn(async (_u: unknown, init?: RequestInit) => {
      const answer = answers.shift()
      if (answer instanceof Error) throw answer
      const body = JSON.parse(init!.body as string) as UploadRequest
      return answer ?? json({ stored: body.events.map((e) => e.id), rejected: [] })
    })
    const reasons: string[] = []
    const onFailure = (reason: string) => {
      reasons.push(reason)
      throw new Error('log failed')
    }
    sender = createSender({ store, fetch: fetchStub as unknown as typeof fetch, onFailure })
    sender.trigger()
    await settle()
    for (const wait of [1, 2, 4]) {
      await vi.advanceTimersByTimeAsync(wait * 1000)
      await settle()
    }
    expect(reasons).toEqual(['offline', 'offline', 'The server answered with HTTP 500.'])
    expect((await store.counts()).confirmed).toBe(1)
  })

  // Finding 1: a failing store read after the request is a failure with a scheduled retry.
  it('schedules a retry when counts() fails after a request', async () => {
    await store.record(tap())
    const server = okServer()
    let failCounts = true
    const flakyStore: EventStore = {
      ...store,
      counts: async () => {
        if (failCounts) throw new Error('IndexedDB failed')
        return store.counts()
      },
    }
    sender = createSender({ store: flakyStore, fetch: server.fetchStub as unknown as typeof fetch })
    sender.trigger()
    await settle()
    expect(sender.lastError).toBe('IndexedDB failed')
    expect(sender.connected).toBe(false)
    expect(vi.getTimerCount()).toBe(1)
    failCounts = false
    await store.record(tap())
    await vi.advanceTimersByTimeAsync(1000)
    await settle()
    expect((await store.counts()).saved).toBe(0)
  })

  // Finding 2: a hanging request becomes a failure after 10 s, then the normal backoff applies.
  it('aborts a hanging request after 10 s and retries after the backoff', async () => {
    await store.record(tap())
    const fetchStub = vi.fn(
      (_u: unknown, init?: RequestInit) =>
        new Promise<Response>((_resolve, reject) => {
          init!.signal!.addEventListener('abort', () => reject(new Error('aborted')))
        }),
    )
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(1)
    await vi.advanceTimersByTimeAsync(9999)
    await settle()
    expect(sender!.connected).toBeNull()
    await vi.advanceTimersByTimeAsync(1)
    await settle()
    expect(sender!.connected).toBe(false)
    expect(sender!.lastError).not.toBeNull()
    expect((await store.counts()).saved).toBe(1)
    await vi.advanceTimersByTimeAsync(1000)
    await settle()
    expect(fetchStub).toHaveBeenCalledTimes(2)
  })

  // Finding 3: a trigger landing while counts() runs must still cause another pass.
  it('does not lose a trigger that arrives while counts() runs', async () => {
    await store.record(tap())
    const server = okServer()
    let once = true
    const hookedStore: EventStore = {
      ...store,
      counts: async () => {
        if (once) {
          once = false
          await store.record(tap())
          sender!.trigger()
          // Reports nothing pending, as if the new event had not been visible yet.
          return { saved: 0, confirmed: 0, rejected: 0 }
        }
        return store.counts()
      },
    }
    sender = createSender({ store: hookedStore, fetch: server.fetchStub as unknown as typeof fetch })
    sender.trigger()
    await settle()
    expect(server.fetchStub).toHaveBeenCalledTimes(2)
    expect((await store.counts()).saved).toBe(0)
  })

  // Finding 4: stop during a request aborts it and leaves no timer behind.
  it('aborts the request on stop and arms no timer afterwards', async () => {
    await store.record(tap())
    const fetchStub = vi.fn(
      (_u: unknown, init?: RequestInit) =>
        new Promise<Response>((_resolve, reject) => {
          init!.signal!.addEventListener('abort', () => reject(new Error('aborted')))
        }),
    )
    start(fetchStub as unknown as typeof fetch).trigger()
    await settle()
    sender!.stop()
    await settle()
    expect(vi.getTimerCount()).toBe(0)
    await vi.advanceTimersByTimeAsync(60_000)
    expect(fetchStub).toHaveBeenCalledTimes(1)
    expect((await store.counts()).saved).toBe(1)
  })

  // Hard requirement of ADR 0018: no time may be lost because the laptop has been updated and the phone has not, or the other way
  // round. A server from before this check answers 200 and refuses what it does not understand.
  it.each([
    ['newer server refuses the upload', 1, 409, { protocol: 2 }, 'phoneOlder'],
    ['older server refuses the upload', 2, 409, { protocol: 1 }, 'serverOlder'],
    ['older server misunderstands the events', 2, 200, undefined, 'serverOlder'],
  ])('%s: the times stay and go out once the versions fit', async (_case, own, status, body, expected) => {
    const { id } = await store.record(tap())
    const protocol = createProtocolCheck(undefined, own)
    let fits = false
    const fetchStub = vi.fn(async (_url: unknown, _init?: RequestInit) => fits
      ? json({ stored: [id], rejected: [], protocol: own })
      : json(body ?? { stored: [], rejected: [{ id, reason: 'invalid' }] }, status))
    sender = createSender({ store, protocol, fetch: fetchStub as unknown as typeof fetch })
    sender.trigger()
    await settle()

    expect(JSON.parse(fetchStub.mock.calls[0][1]!.body as string)).toHaveProperty('protocol', 1)
    expect(protocol.state).toBe(expected)
    expect((await store.list()).map((e) => e.status)).toEqual(['saved'])
    expect(sender.connected).toBe(true)

    fits = true
    await vi.advanceTimersByTimeAsync(1000)
    await settle()
    expect((await store.list()).map((e) => e.status)).toEqual(['confirmed'])
    expect(protocol.state).toBe('ok')
  })

  // Round 2: stop() while pending() is awaited must prevent the request completely.
  it('sends nothing when stop is called while pending() is being read', async () => {
    await store.record(tap())
    let release!: () => void
    const gate = new Promise<void>((resolve) => (release = resolve))
    const slowStore: EventStore = {
      ...store,
      pending: async (limit) => {
        await gate
        return store.pending(limit)
      },
    }
    const fetchStub = vi.fn(async () => json({ stored: [], rejected: [] }))
    sender = createSender({ store: slowStore, fetch: fetchStub as unknown as typeof fetch })
    sender.trigger()
    await settle()
    sender.stop()
    release()
    await settle()
    expect(fetchStub).not.toHaveBeenCalled()
    expect(vi.getTimerCount()).toBe(0)
  })
})
