import { describe, expect, it, vi } from 'vitest'
import { openEventStore } from './eventStore'
import { parseBackupLines, toBackupLine, type BackedUpEvent, type EventBackup } from './eventBackup'
import type { TimingEventDto } from './contract'

/** Each test opens its own database, so tests never see each other's data. */
let counter = 0
const uniqueName = () => `test-${Date.now()}-${counter++}`

const ids = (events: { id: string }[]) => events.map((e) => e.id)

const tap = () => ({ type: 'Tap' as const, timeBase: '00000000-0000-7000-8000-000000000001', monoTs: 1, wallTs: 2, payload: null })

describe('eventStore', () => {
  // The device id identifies the phone on the server, so it must survive reopening.
  it('keeps the device id when the database is opened again', async () => {
    const name = uniqueName()
    const first = await openEventStore(name)
    const firstId = first.deviceId
    first.close()
    const second = await openEventStore(name)
    expect(second.deviceId).toBe(firstId)
    second.close()
  })

  // Two concurrent first opens must not create two device ids.
  it('creates one device id for concurrent first opens', async () => {
    const name = uniqueName()
    const [a, b] = await Promise.all([openEventStore(name), openEventStore(name)])
    expect(a.deviceId).toBe(b.deviceId)
    a.close()
    b.close()
  })

  it('assigns seq 1, 2, 3 in order', async () => {
    const store = await openEventStore(uniqueName())
    const seqs = [(await store.record(tap())).seq, (await store.record(tap())).seq, (await store.record(tap())).seq]
    expect(seqs).toEqual([1, 2, 3])
    store.close()
  })

  // Review focus 1: read-increment-write must be atomic, else two taps could share a seq.
  it('assigns distinct seq to concurrent records', async () => {
    const store = await openEventStore(uniqueName())
    const [a, b] = await Promise.all([store.record(tap()), store.record(tap())])
    expect([a.seq, b.seq].sort()).toEqual([1, 2])
    store.close()
  })

  it('returns the stored event with status saved and the device id', async () => {
    const store = await openEventStore(uniqueName())
    const e = await store.record(tap())
    expect(e.status).toBe('saved')
    expect(e.deviceId).toBe(store.deviceId)
    expect(e.type).toBe('Tap')
    store.close()
  })

  // No recorded time may be lost when the page is closed or reloaded.
  it('keeps events and the seq counter across close and reopen', async () => {
    const name = uniqueName()
    const first = await openEventStore(name)
    await first.record(tap())
    await first.record(tap())
    first.close()
    const second = await openEventStore(name)
    expect((await second.list()).map((e) => e.seq)).toEqual([2, 1])
    expect((await second.record(tap())).seq).toBe(3)
    second.close()
  })

  it('lists pending events oldest first, limited, and drops confirmed and rejected ones', async () => {
    const store = await openEventStore(uniqueName())
    const e1 = await store.record(tap())
    const e2 = await store.record(tap())
    const e3 = await store.record(tap())
    expect((await store.pending(2)).map((e) => e.seq)).toEqual([1, 2])

    await store.markConfirmed([e1.id])
    expect((await store.pending(2)).map((e) => e.seq)).toEqual([2, 3])

    await store.markRejected([e2.id])
    expect((await store.pending(2)).map((e) => e.id)).toEqual([e3.id])
    expect(await store.counts()).toEqual({ saved: 1, confirmed: 1, rejected: 1 })
    store.close()
  })

  // Store-assigned values must win even if a caller passes extra keys at runtime.
  it('ignores device id, seq and status supplied by the caller', async () => {
    const store = await openEventStore(uniqueName())
    const e = await store.record({ ...tap(), seq: 99, status: 'confirmed', deviceId: 'x' } as never)
    expect(e.seq).toBe(1)
    expect(e.status).toBe('saved')
    expect(e.deviceId).toBe(store.deviceId)
    expect((await store.list())[0]).toEqual(e)
    store.close()
  })

  // A restored laptop lacks the times that arrived after the backup; only the phone still has them.
  it('sends confirmed events again after a known server restored a backup, also twice the same one', async () => {
    const name = uniqueName()
    let store = await openEventStore(name)
    const [a, b, refused] = [await store.record(tap()), await store.record(tap()), await store.record(tap())]
    expect(await store.noteServer({ id: 'laptop', restore: 'r1' })).toBe(0)
    await store.markConfirmed([a.id, b.id])
    await store.markRejected([refused.id])
    expect(await store.noteServer({ id: 'laptop', restore: 'r1' })).toBe(0)
    expect(await store.pending(10)).toEqual([])

    // Remembered across a restart of the page.
    store.close()
    store = await openEventStore(name)
    expect(await store.noteServer({ id: 'laptop', restore: 'r2' })).toBe(2)
    expect((await store.pending(10)).map((e) => e.id)).toEqual([a.id, b.id])

    await store.markConfirmed([a.id, b.id])
    expect(await store.noteServer({ id: 'laptop', restore: 'r2' })).toBe(0)
    expect(await store.noteServer({ id: 'laptop', restore: 'r3' })).toBe(2)
    expect((await store.record(tap())).seq).toBe(4)
    store.close()
  })

  // A phone lent to another club must not hand over the times of the first one.
  it('sends nothing again to a server it does not know, and still remembers the first one', async () => {
    const store = await openEventStore(uniqueName())
    const e = await store.record(tap())
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.markConfirmed([e.id])
    expect(await store.noteServer({ id: 'other', restore: 'x1' })).toBe(0)
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 1, rejected: 0 })
    expect(await store.noteServer({ id: 'laptop', restore: 'r2' })).toBe(1)
    store.close()
  })

  // The phone is lent to another club with times that have not been sent: they wait until somebody decides, new ones go on.
  it('holds times for another server, sends new ones, and lets them go when it is back', async () => {
    const name = uniqueName()
    let store = await openEventStore(name)
    const [first, sample] = [await store.record(tap()), await store.record({ ...tap(), type: 'ClockSample' })]
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    const second = await store.record(tap())

    // Nobody knows yet where the phone is, so only what is made from now on may go out.
    await store.leaveServer()
    const early = await store.record(tap())
    expect(ids(await store.pending(10))).toEqual([early.id])
    expect((await store.held()).taps).toEqual([])
    expect((await store.counts()).saved).toBe(4)

    await store.noteServer({ id: 'other', restore: 'x1' })
    const late = await store.record(tap())
    // Remembered across a restart of the page.
    store.close()
    store = await openEventStore(name)
    expect(ids(await store.pending(10))).toEqual([early.id, late.id])
    expect(ids((await store.held()).taps)).toEqual([first.id, second.id])
    expect((await store.counts()).saved).toBe(2)

    await store.leaveServer()
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    expect(ids(await store.pending(10))).toEqual([first.id, sample.id, second.id])
    expect(ids((await store.held()).taps)).toEqual([early.id, late.id])
    store.close()
  })

  it('sends the held times here once somebody decided so, with their clock measurements', async () => {
    const store = await openEventStore(uniqueName())
    const events = [await store.record(tap()), await store.record({ ...tap(), type: 'ClockSample' })]
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.noteServer({ id: 'other', restore: 'x1' })
    expect(await store.pending(10)).toEqual([])

    await store.takeOverHeld((await store.held()).ask!.day)
    expect(ids(await store.pending(10))).toEqual(ids(events))
    expect(await store.held()).toEqual({ taps: [], ask: null })
    store.close()
  })

  // Old times of one race and new ones of this race, made before the phone had joined: one answer cannot be right for both.
  it('asks for each day on its own, the newest first', async () => {
    const store = await openEventStore(uniqueName())
    const at = (day: number, hour: number) => ({ ...tap(), wallTs: new Date(2026, 5, day, hour).getTime() })
    const [old, first, second] = [await store.record(at(7, 23)), await store.record(at(14, 0)), await store.record(at(14, 23))]
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.noteServer({ id: 'other', restore: 'x1' })

    let { ask } = await store.held()
    expect(ids(ask!.taps)).toEqual([first.id, second.id])
    await store.takeOverHeld(ask!.day)
    expect(ids(await store.pending(10))).toEqual([first.id, second.id])
    ;({ ask } = await store.held())
    expect(ids(ask!.taps)).toEqual([old.id])
    await store.keepHeld(ask!.day)
    expect(await store.held()).toMatchObject({ ask: null, taps: [{ id: old.id }] })
    expect(ids(await store.pending(10))).toEqual([first.id, second.id])
    store.close()
  })

  // A run past midnight: without the measurements of the evening before, the times would be less exact.
  it('takes the clock measurements of the day before along when the times need them', async () => {
    const store = await openEventStore(uniqueName())
    const at = (day: number, hour: number) => ({ ...tap(), timeBase: `base ${day > 6 ? 'night' : 'old'}`, wallTs: new Date(2026, 5, day, hour).getTime() })
    const unrelated = await store.record({ ...at(6, 12), type: 'ClockSample' })
    const [sample, late] = [await store.record({ ...at(7, 23), type: 'ClockSample' }), await store.record(at(8, 0))]
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.noteServer({ id: 'other', restore: 'x1' })
    await store.takeOverHeld((await store.held()).ask!.day)
    expect(ids(await store.pending(10))).toEqual([sample.id, late.id])
    expect(ids(await store.pending(10))).not.toContain(unrelated.id)
    store.close()
  })

  // The storage is full: what is for the other club must not go to this one because that could not be written down.
  it('holds times back even if it cannot store that the phone has left the server', async () => {
    const store = await openEventStore(uniqueName())
    const waiting = await store.record(tap())
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.noteServer({ id: 'third', restore: 'y1' })
    await store.keepHeld((await store.held()).ask!.day)
    const here = await store.record(tap())
    const original = IDBDatabase.prototype.transaction
    const spy = vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, stores, ...rest) {
      if (stores === 'device' && rest[0] === 'readwrite') throw new Error('full')
      return original.call(this, stores, ...rest)
    })
    await expect(store.leaveServer()).rejects.toThrow('full')
    spy.mockRestore()

    const early = await store.record(tap())
    expect(ids(await store.pending(10))).toEqual([early.id])
    await store.noteServer({ id: 'other', restore: 'x1' })
    expect(ids(await store.pending(10))).toEqual([early.id])
    // Asked again, also about what was to stay on the phone before.
    expect(ids((await store.held()).ask!.taps)).toEqual([waiting.id, here.id])
    store.close()
  })

  // Asked once for each time the phone joins; scanning again is the way to change one's mind.
  it('remembers that held times stay on the phone until it joins again', async () => {
    const name = uniqueName()
    let store = await openEventStore(name)
    const e = await store.record(tap())
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.noteServer({ id: 'other', restore: 'x1' })
    await store.keepHeld((await store.held()).ask!.day)
    store.close()
    store = await openEventStore(name)
    await store.noteServer({ id: 'other', restore: 'x1' })
    expect(await store.held()).toMatchObject({ ask: null, taps: [{ id: e.id }] })

    await store.leaveServer()
    await store.noteServer({ id: 'other', restore: 'x1' })
    expect(ids((await store.held()).ask!.taps)).toEqual([e.id])
    store.close()
  })

  // The other club restored a backup: only what it had confirmed is missing there.
  it('sends nothing of another club again after a restored backup', async () => {
    const store = await openEventStore(uniqueName())
    const first = await store.record(tap())
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.markConfirmed([first.id])
    await store.noteServer({ id: 'other', restore: 'x1' })
    const second = await store.record(tap())
    await store.markConfirmed([second.id])

    expect(await store.noteServer({ id: 'other', restore: 'x2' })).toBe(1)
    expect(ids(await store.pending(10))).toEqual([second.id])
    store.close()
  })

  // The number is taken at this server; at the other one the held times still have theirs.
  it('leaves the numbers of held times alone', async () => {
    const store = await openEventStore(uniqueName())
    const here = await store.record(tap())
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.leaveServer()
    // Later than the one that gets a new number, so it would move along.
    const waiting = await store.record(tap())
    await store.noteServer({ id: 'other', restore: 'x1' })
    await store.leaveServer()
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    await store.renumber([here.id], 9)
    expect((await store.held()).taps.map((e) => [e.id, e.seq])).toEqual([[waiting.id, 2]])
    expect((await store.pending(10)).map((e) => [e.id, e.seq])).toEqual([[here.id, 9]])
    store.close()
  })

  // Spec 6.2: rejected is final, a late confirmation must not revive the event.
  it('keeps a rejected event rejected when it is confirmed', async () => {
    const store = await openEventStore(uniqueName())
    const e = await store.record(tap())
    await store.markRejected([e.id])
    await store.markConfirmed([e.id])
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 0, rejected: 1 })
    store.close()
  })

  // Spec 6.2: confirmed is final as well.
  it('keeps a confirmed event confirmed when it is rejected', async () => {
    const store = await openEventStore(uniqueName())
    const e = await store.record(tap())
    await store.markConfirmed([e.id])
    await store.markRejected([e.id])
    expect(await store.counts()).toEqual({ saved: 0, confirmed: 1, rejected: 0 })
    store.close()
  })
})

/** Backup that keeps its lines in memory instead of a file, in the same line format as the file. */
function memoryBackup(initial: BackedUpEvent[] = []): EventBackup & { events: BackedUpEvent[] } {
  const events = [...initial]
  return {
    events,
    append: async (e) => void events.push(...parseBackupLines(toBackupLine(e))),
    readAll: async () => [...events],
  }
}

/** Strips the upload status, as the backup file stores events without it. */
const dto = ({ status: _status, ...rest }: { status: unknown } & TimingEventDto): TimingEventDto => rest

describe('eventStore when the storage misbehaves', () => {
  // The browser ends the connection, for example when it stops its storage process in the background.
  it('goes on with a new connection when the browser has ended the old one', async () => {
    const connections: IDBDatabase[] = []
    const original = IDBDatabase.prototype.transaction
    const spy = vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (!connections.includes(this)) connections.push(this)
      return original.apply(this, args)
    })
    const store = await openEventStore(uniqueName())
    await store.record(tap())
    connections[0].close()

    const events = await Promise.all([store.record(tap()), store.record(tap()), store.pending(10)])

    expect([events[0].seq, events[1].seq].sort()).toEqual([2, 3])
    expect(connections).toHaveLength(2)
    expect((await store.list()).map((e) => e.seq)).toEqual([3, 2, 1])
    store.close()
    spy.mockRestore()
    await expect(store.list()).rejects.toThrow()
  })

  // Asks the browser to write to disk before it says "saved"; otherwise a power cut can take back the last times.
  it('asks for durable writes', async () => {
    const spy = vi.spyOn(IDBDatabase.prototype, 'transaction')
    const store = await openEventStore(uniqueName())
    await store.record(tap())
    expect(spy).toHaveBeenCalledWith(['device', 'events'], 'readwrite', { durability: 'strict' })
    store.close()
    spy.mockRestore()
  })

  it('stores an event once when it is recorded again with the same id', async () => {
    const store = await openEventStore(uniqueName())
    const id = '01a29992-1111-7000-8000-000000000009'
    const first = await store.record({ ...tap(), id })
    expect(await store.record({ ...tap(), id, wallTs: 99 })).toEqual(first)
    expect((await store.record(tap())).seq).toBe(2)
    expect(await store.list()).toHaveLength(2)
    store.close()
  })

  // The number tells which of two taps came first. So the later ones move as well, whether the server has seen them or not.
  it('keeps the order of the taps when it gives out new numbers', async () => {
    const store = await openEventStore(uniqueName())
    const [sent, a, b, c] = [await store.record(tap()), await store.record(tap()), await store.record(tap()), await store.record(tap())]

    await store.renumber([b.id, a.id], 9)

    expect((await store.pending(10)).map((e) => [e.id, e.seq])).toEqual([[sent.id, 1], [a.id, 9], [b.id, 10], [c.id, 11]])
    store.close()
  })

  // Without a limit, one write that never ends would keep every later time out of the storage.
  it('tries again with a new connection when the storage does not answer', async () => {
    const store = await openEventStore(uniqueName(), { answerMs: 50 })
    const hanging = vi.spyOn(IDBObjectStore.prototype, 'get').mockImplementationOnce(() => new (IDBRequest as unknown as new () => IDBRequest)())

    const stored = await store.record(tap())

    expect(hanging).toHaveBeenCalled()
    hanging.mockRestore()
    expect((await store.list()).map((e) => e.id)).toEqual([stored.id])
    store.close()
  })

  // The browser may also throw the whole database away while the page is open. The phone stays the same one, and what the backup
  // has comes back at once: later it would not, because an existing database is never filled again.
  it.each([true, false])('makes the database anew when it is gone (with a backup: %s)', async (hasBackup) => {
    const lines: TimingEventDto[] = []
    const backup: EventBackup | undefined = hasBackup ? { append: async (e) => void lines.push(e), readAll: async () => [...lines] } : undefined
    const connections: IDBDatabase[] = []
    const original = IDBDatabase.prototype.transaction
    const spy = vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (!connections.includes(this)) connections.push(this)
      return original.apply(this, args)
    })
    const name = uniqueName()
    const store = await openEventStore(name, { backup })
    const before = [await store.record(tap()), await store.record(tap())]
    connections[0].close()
    await new Promise((resolve) => (indexedDB.deleteDatabase(name).onsuccess = resolve))

    const after = await store.record(tap())

    expect(after.deviceId).toBe(store.deviceId)
    expect((await store.list()).reverse().map((e) => e.id)).toEqual([...(hasBackup ? before.map((e) => e.id) : []), after.id])
    store.close()
    spy.mockRestore()
  })

  // They were shown as saved, so they must be there although the second copy does not have them yet or could not take them.
  it('keeps the times that are not in the backup yet when the database is made anew', async () => {
    const lines: TimingEventDto[] = []
    const backup: EventBackup = {
      append: vi.fn(async (e: TimingEventDto) => void lines.push(e)).mockRejectedValueOnce(new Error('disk full')).mockReturnValueOnce(new Promise(() => {})),
      readAll: async () => [...lines],
    }
    const connections: IDBDatabase[] = []
    const original = IDBDatabase.prototype.transaction
    const spy = vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (!connections.includes(this)) connections.push(this)
      return original.apply(this, args)
    })
    const name = uniqueName()
    const store = await openEventStore(name, { backup, onBackupError: () => {} })
    const before = [await store.record(tap()), await store.record(tap()), await store.record(tap())]
    expect(lines).toEqual([])
    connections[0].close()
    await new Promise((resolve) => (indexedDB.deleteDatabase(name).onsuccess = resolve))

    const after = await store.record(tap())

    expect((await store.list()).reverse().map((e) => [e.id, e.seq])).toEqual([...before, after].map((e, i) => [e.id, i + 1]))
    store.close()
    spy.mockRestore()
  })

  // What was read does not have it yet, and afterwards nothing says any more that it was on its way.
  it('keeps a time that gets into the backup while that is being read', async () => {
    let written = () => {}
    const backup: EventBackup = {
      append: vi.fn(async () => {}),
      readAll: vi.fn(async () => {
        written()
        await new Promise((resolve) => setTimeout(resolve, 20))
        return []
      }),
    }
    const connections: IDBDatabase[] = []
    const original = IDBDatabase.prototype.transaction
    const spy = vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (!connections.includes(this)) connections.push(this)
      return original.apply(this, args)
    })
    const name = uniqueName()
    const store = await openEventStore(name, { backup })
    const writing = new Promise<void>((resolve) => (written = resolve))
    vi.mocked(backup.append).mockReturnValueOnce(writing)
    const event = await store.record(tap())
    connections[0].close()
    await new Promise((resolve) => (indexedDB.deleteDatabase(name).onsuccess = resolve))

    expect((await store.list()).map((e) => e.id)).toEqual([event.id])
    store.close()
    spy.mockRestore()
  })

  // The first state could not be written, the one with the new number could.
  it('takes the newest state of an event when the database is made anew', async () => {
    const lines: TimingEventDto[] = []
    const backup: EventBackup = {
      append: vi.fn(async (e: TimingEventDto) => void lines.push(e)).mockRejectedValueOnce(new Error('disk full')),
      readAll: async () => [...lines],
    }
    const connections: IDBDatabase[] = []
    const original = IDBDatabase.prototype.transaction
    const spy = vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (!connections.includes(this)) connections.push(this)
      return original.apply(this, args)
    })
    const name = uniqueName()
    const store = await openEventStore(name, { backup, onBackupError: () => {} })
    const event = await store.record(tap())
    await store.renumber([event.id], 40)
    await vi.waitFor(() => expect(lines).toHaveLength(1))
    connections[0].close()
    await new Promise((resolve) => (indexedDB.deleteDatabase(name).onsuccess = resolve))

    expect((await store.list()).map((e) => [e.id, e.seq])).toEqual([[event.id, 40]])
    store.close()
    spy.mockRestore()
  })

  it('does not wait for a backup that does not answer, and writes to it in order', async () => {
    const started: string[] = []
    const open: (() => void)[] = []
    const backup: EventBackup = {
      append: (e) => new Promise((resolve) => { started.push(e.id); open.push(resolve) }),
      readAll: async () => [],
    }
    const onBackupError = vi.fn()
    const store = await openEventStore(uniqueName(), { backup, onBackupError, answerMs: 200 })

    const events = [await store.record(tap()), await store.record(tap()), await store.record(tap())]

    expect(started).toEqual([events[0].id])
    open[0]()
    await vi.waitFor(() => expect(started).toEqual(events.slice(0, 2).map((e) => e.id)))
    expect(onBackupError).not.toHaveBeenCalled()
    // The second one never ends. The helper has to know, and the third one must not wait for ever.
    await vi.waitFor(() => expect(started).toEqual(events.map((e) => e.id)))
    expect(onBackupError).toHaveBeenCalledOnce()
    store.close()
  })

  it('gives events free numbers and goes on after them, also when the database is made anew from the backup', async () => {
    const lines: TimingEventDto[] = []
    const backup: EventBackup = { append: async (e) => void lines.push(e), readAll: async () => lines }
    const store = await openEventStore(uniqueName(), { backup })
    const a = await store.record(tap())
    const b = await store.record(tap())
    const done = await store.record(tap())
    await store.markConfirmed([done.id])

    await store.renumber([a.id, b.id, done.id], 40)

    expect((await store.list()).map((e) => [e.id, e.seq, e.status])).toEqual([
      [b.id, 41, 'saved'],
      [a.id, 40, 'saved'],
      [done.id, 3, 'confirmed'],
    ])
    expect((await store.record(tap())).seq).toBe(42)
    // A number the phone itself has already passed is not used again.
    await store.renumber([a.id], 5)
    expect((await store.pending(10)).slice(0, 2).map((e) => [e.id, e.seq])).toEqual([[a.id, 43], [b.id, 44]])
    store.close()
    const restored = await openEventStore(uniqueName(), { backup })
    expect((await restored.list()).filter((e) => e.id === a.id).map((e) => e.seq)).toEqual([43])
    expect((await restored.record(tap())).seq).toBe(46)
    restored.close()
  })
})

describe('eventStore with a backup (Android app)', () => {
  it('appends every recorded event to the backup without its status', async () => {
    const backup = memoryBackup()
    const store = await openEventStore(uniqueName(), { backup })
    const a = await store.record(tap())
    const b = await store.record(tap())
    expect(backup.events).toEqual([dto(a), dto(b)])
    store.close()
  })

  // The WebView storage is gone, the file is not: the phone gets its identity and all times back and resends them.
  it('restores device id, events and seq from the backup when the database is new', async () => {
    const old = memoryBackup()
    const first = await openEventStore(uniqueName(), { backup: old })
    const a = await first.record(tap())
    const b = await first.record(tap())
    await first.markConfirmed([a.id])
    first.close()

    const restored = await openEventStore(uniqueName(), { backup: memoryBackup(old.events) })
    expect(restored.deviceId).toBe(first.deviceId)
    expect((await restored.list()).map((e) => [e.id, e.seq, e.status])).toEqual([
      [b.id, 2, 'saved'],
      [a.id, 1, 'saved'],
    ])
    expect((await restored.record(tap())).seq).toBe(3)
    restored.close()
  })

  // Without it, all times of the first club would go to the second one after the storage of the app was lost.
  it('knows from the backup which server an event was for', async () => {
    const old = memoryBackup()
    const first = await openEventStore(uniqueName(), { backup: old })
    const [a, b] = [await first.record(tap()), await first.record(tap())]
    await first.noteServer({ id: 'laptop', restore: 'r1' })
    const c = await first.record(tap())
    await first.noteServer({ id: 'other', restore: 'x1' })
    await vi.waitFor(async () => expect(await old.readAll()).toHaveLength(5))
    const before = [...old.events]
    // What somebody decided is known afterwards as well.
    await first.takeOverHeld((await first.held()).ask!.day)
    // In any order: ids of the same millisecond sort by chance, and reading the copy back sorts by seq.
    await vi.waitFor(() => expect(old.events).toHaveLength(8))
    expect(new Map(old.events.slice(5).map((e) => [e.id, e.server]))).toEqual(new Map([a, b, c].map((e) => [e.id, 'other'])))
    first.close()

    const restored = await openEventStore(uniqueName(), { backup: memoryBackup(before) })
    await restored.noteServer({ id: 'other', restore: 'x1' })
    expect(await restored.pending(10)).toEqual([])
    expect(ids((await restored.held()).taps)).toEqual([a.id, b.id, c.id])
    await restored.leaveServer()
    await restored.noteServer({ id: 'laptop', restore: 'r1' })
    expect(ids(await restored.pending(10))).toEqual([a.id, b.id, c.id])
    restored.close()
  })

  // An existing database is the truth; reading the file again must not add its events twice.
  it('does not restore into a database that already exists', async () => {
    const name = uniqueName()
    const backup = memoryBackup()
    const first = await openEventStore(name, { backup })
    await first.record(tap())
    first.close()
    const again = await openEventStore(name, { backup })
    expect(await again.list()).toHaveLength(1)
    again.close()
  })

  // The time is in IndexedDB even if the file fails; the helper is told so the times can be secured another way.
  it('keeps the event and reports when the backup cannot be written', async () => {
    const onBackupError = vi.fn()
    const backup: EventBackup = { append: async () => { throw new Error('disk full') }, readAll: async () => [] }
    const store = await openEventStore(uniqueName(), { backup, onBackupError })
    const e = await store.record(tap())
    expect((await store.list()).map((x) => x.id)).toEqual([e.id])
    expect(onBackupError).toHaveBeenCalledOnce()
    store.close()
  })

  it('still opens and reports when the backup cannot be read', async () => {
    const onBackupError = vi.fn()
    const backup: EventBackup = { append: async () => {}, readAll: async () => { throw new Error('unreadable') } }
    const store = await openEventStore(uniqueName(), { backup, onBackupError })
    expect(await store.list()).toEqual([])
    expect(onBackupError).toHaveBeenCalledOnce()
    store.close()
  })
})
