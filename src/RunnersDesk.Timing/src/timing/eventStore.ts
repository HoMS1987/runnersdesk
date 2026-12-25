import { openDB, type DBSchema, type IDBPDatabase } from 'idb'
import type { ClockSamplePayload, EventType, ServerState, TimingEventDto } from './contract'
import type { BackedUpEvent, EventBackup } from './eventBackup'
import { newUuid } from './ids'

/**
 * Upload state of a stored event: `saved` = on the phone only, `confirmed` = the server stored it,
 * `rejected` = the server refused it permanently (Spec 6.2).
 */
export type EventStatus = 'saved' | 'confirmed' | 'rejected'

/** A timing event together with its upload state. */
export interface StoredEvent extends TimingEventDto {
  /**
   * Upload state; moves from `saved` to `confirmed` or `rejected` (Spec 6.2). Only {@link EventStore.noteServer} moves
   * it back.
   */
  status: EventStatus
  /**
   * Id of the server the event is for ({@link ServerState.id}): the one the phone was connected to when it was recorded. Missing
   * while the phone does not know the server yet; the first one that answers gets the event.
   */
  server?: string
}

/** Input of {@link EventStore.record}; device id, seq and status are assigned by the store. */
export interface NewEvent {
  /** UUID of the event, if the caller may have to try again; without one the store assigns it. */
  id?: string
  /** Kind of event. */
  type: EventType
  /** UUID of the current time base (Spec 6.1). */
  timeBase: string
  /** Phone monotonic clock at the event, in ms. */
  monoTs: number
  /** Phone `Date.now()` at the event, in ms. */
  wallTs: number
  /** Clock sample data for ClockSample, null for Tap. */
  payload: ClockSamplePayload | null
}

/** Number of events per status. */
export interface EventCounts {
  /** Events not yet confirmed or rejected by the server, without those {@link EventStore.held} for another one. */
  saved: number
  /** Events the server has stored. */
  confirmed: number
  /** Events the server refused for good. */
  rejected: number
}

/** Taps that wait for another server. */
export interface HeldTaps {
  /** The taps, oldest first. */
  taps: StoredEvent[]
  /**
   * The ones to ask about: those of the newest day nobody has decided about yet, or null. A day at a time, because old times of
   * one race and new ones of this race, made before the phone had joined, need different answers.
   */
  ask: { day: string; taps: StoredEvent[] } | null
}

/** Phone-side storage of timing events in IndexedDB (Spec 6.1, 6.2). */
export interface EventStore {
  /** Id of this phone, created on the first open and kept for the life of the database. */
  readonly deviceId: string
  /**
   * Stores a new event with the next `seq` and status `saved`.
   *
   * @remarks Resolves only after the transaction has completed, so a resolved promise means the
   * event is durable. No recorded time may be lost (Spec 6.2). An event whose `id` is stored already stays as it is, so
   * the caller can repeat an attempt whose outcome it does not know.
   */
  record(e: NewEvent): Promise<StoredEvent>
  /**
   * Returns up to `limit` events with status `saved`, oldest `seq` first.
   *
   * @remarks Without those that are for another server, and while it is not known which server the phone talks to
   * ({@link EventStore.leaveServer}) without all that are for a certain one.
   */
  pending(limit: number): Promise<StoredEvent[]>
  /** Marks events as stored by the server. Unknown ids are ignored. */
  markConfirmed(ids: string[]): Promise<void>
  /** Marks events as permanently refused by the server. Unknown ids are ignored. */
  markRejected(ids: string[]): Promise<void>
  /**
   * Remembers which server the phone talks to and which database it uses. Events that were for none in particular are for this
   * one from now on. If a known server restored a backup since, all confirmed events become
   * `saved` again, because the ones that arrived after the backup are missing there (ADR 0041).
   *
   * @returns How many events will be sent again.
   * @remarks A server seen for the first time gets nothing that is already confirmed: the phone may be at another club.
   */
  noteServer(server: ServerState): Promise<number>
  /**
   * To be called before the phone joins, because that can be at another club: which server it talks to is open again until the
   * next answer ({@link EventStore.noteServer}). Until then nothing goes out that is for a certain server. That counts from the
   * call on, also if it cannot be stored.
   */
  leaveServer(): Promise<void>
  /**
   * The taps that are for another server than the one the phone talks to now, oldest first. They stay on the phone until it
   * is back at the other one, or until somebody decides that they belong here ({@link EventStore.takeOverHeld}).
   */
  held(): Promise<HeldTaps>
  /** The held events of this day are for the current server from now on and go out with the next upload. */
  takeOverHeld(day: string): Promise<void>
  /** The held events of this day stay where they are, and nobody is asked again until the phone joins the next time. */
  keepHeld(day: string): Promise<void>
  /**
   * Gives events new numbers, because the server has already used theirs for other events of this phone. They stay `saved`.
   * All later ones that are still `saved` move with them, because the number tells which of two taps came first.
   *
   * @param nextSeq The lowest number that is free on the server.
   * @remarks Happens when the storage of the phone fell back to an earlier state, for example after a power cut.
   */
  renumber(ids: string[], nextSeq: number): Promise<void>
  /** Returns all events, newest `seq` first. */
  list(): Promise<StoredEvent[]>
  /** Counts events per status. */
  counts(): Promise<EventCounts>
  /** Closes the database connection. */
  close(): void
}

/** Key of the single record in the `device` store. */
const DEVICE_KEY = 'self'

/** The single record in the `device` store: the identity and seq counter of this phone. */
interface DeviceRecord {
  /** UUID of this phone. */
  deviceId: string
  /** The seq the next recorded event gets. */
  nextSeq: number
  /** The last known `restore` of every server this phone has sent to, by its id. */
  servers?: Record<string, string>
  /** Id of the server the phone talks to; missing before the first answer and after {@link EventStore.leaveServer}. */
  server?: string
  /** Days whose events for another server stay on the phone, because somebody decided so. */
  keptDays?: string[]
}

/** The day an event was made, on the clock of the phone. */
const dayOf = (e: StoredEvent): string => new Date(e.wallTs).toDateString()

/** Whether an event may go to the server the phone talks to. */
const isFor = (e: StoredEvent, server: string | undefined): boolean => e.server === undefined || e.server === server

/** Whether an event has to wait for another server. While the current one is not known, nobody can say that. */
const isHeld = (e: StoredEvent, server: string | undefined): boolean => server !== undefined && !isFor(e, server)

/** Schema of the IndexedDB database for idb's type checks. */
interface TimingDb extends DBSchema {
  device: { key: string; value: DeviceRecord }
  events: {
    key: string
    value: StoredEvent
    indexes: { seq: number; status: EventStatus }
  }
}

/** Options of {@link openEventStore}. */
export interface EventStoreOptions {
  /** Second copy of every event outside IndexedDB; set in the Android app only (see {@link EventBackup}). */
  backup?: EventBackup
  /** Called when the backup cannot be read or written; the event itself is in IndexedDB all the same. */
  onBackupError?: (error: unknown) => void
  /** How long the storage may take to answer before an attempt counts as failed, in ms. */
  answerMs?: number
}

/**
 * Device identity and events to start a new database with, taken from the backup.
 *
 * @remarks The device id is the one of the event with the highest seq, i.e. the phone's latest identity, and the
 * next seq continues after that device's highest one so new events never reuse a number the server has seen.
 * Events of other device ids are kept as well; the server identifies every event by its own id.
 *
 * `known` is the identity of a phone whose database is gone while the page is open: it has joined with that one. If there is no
 * backup, it counts from 1 again, and the server names the numbers that are free.
 */
function seedFrom(events: BackedUpEvent[], known?: string): { device: DeviceRecord; events: StoredEvent[] } {
  const deviceId = known ?? events.reduce<BackedUpEvent | null>((a, b) => (a && a.seq >= b.seq ? a : b), null)?.deviceId ?? newUuid()
  const ownMax = Math.max(0, ...events.filter((e) => e.deviceId === deviceId).map((e) => e.seq))
  // Each id once: a line appended twice must not make the restore fail on the primary key.
  const unique = new Map(events.map((e) => [e.id, { ...e, status: 'saved' as const }]))
  return { device: { deviceId, nextSeq: ownMax + 1 }, events: [...unique.values()] }
}

/** Longer than any phone needs to write one event, and short enough to try again while the race is on. */
const ANSWER_MS = 10_000

/** Fails if the work takes longer than this; the work itself cannot be stopped. */
async function within<T>(ms: number, work: Promise<T>): Promise<T> {
  let timer: ReturnType<typeof setTimeout> | undefined
  const late = new Promise<never>((_, reject) => {
    timer = setTimeout(() => reject(new Error('The storage does not answer.')), ms)
  })
  try {
    return await Promise.race([work, late])
  } finally {
    clearTimeout(timer)
  }
}

/**
 * Opens (and on first use creates) the event database.
 *
 * @param name Database name; tests pass a unique one per test to stay isolated.
 * @param options Backup for the Android app; without it the store works on IndexedDB alone.
 * @remarks The device record is created inside the upgrade transaction. IndexedDB runs upgrades
 * one at a time per database, so two concurrent first opens cannot create two device ids.
 *
 * With a backup, the database is filled from it when it is created: same device id, all events as `saved`, so they
 * are sent again and the server confirms the ones it already has. An existing database is never filled again.
 */
export async function openEventStore(name = 'runnersdesk-timing', options: EventStoreOptions = {}): Promise<EventStore> {
  const { backup, onBackupError, answerMs = ANSWER_MS } = options
  // Read before opening: the upgrade transaction commits on its own once nothing is queued, so it cannot wait for
  // the file.
  let backedUp: BackedUpEvent[] = []
  if (backup) {
    try {
      backedUp = await backup.readAll()
    } catch (error) {
      onBackupError?.(error)
    }
  }

  const connect = (known?: string) => openDB<TimingDb>(name, 1, {
    upgrade(upgradeDb, _old, _new, tx) {
      upgradeDb.createObjectStore('device')
      const events = upgradeDb.createObjectStore('events', { keyPath: 'id' })
      events.createIndex('seq', 'seq')
      events.createIndex('status', 'status')
      const seed = seedFrom(backedUp, known)
      // Not awaited: the writes are queued in the upgrade transaction, which idb completes itself.
      // A failure aborts that transaction and makes openDB reject, so each write's own rejection
      // is a duplicate and is swallowed here to avoid an unhandled rejection.
      tx.objectStore('device').put(seed.device, DEVICE_KEY).catch(() => {})
      for (const e of seed.events) events.put(e).catch(() => {})
    },
  })

  const db = await connect()
  const device = await db.get('device', DEVICE_KEY)
  if (!device) throw new Error('Device record is missing in the event database.')
  return createStore(db, reconnect, device.deviceId, options)

  /**
   * Opens the database again. It can be gone by now, so what goes into a new one is read again as well.
   *
   * @param unwritten Events that are not in the backup, because it is slow or could not take them.
   */
  async function reconnect(unwritten: StoredEvent[]): Promise<IDBPDatabase<TimingDb>> {
    // If that fails, what was read at the start is still better than nothing.
    if (backup) backedUp = [...(await within(answerMs, backup.readAll()).catch(() => backedUp)), ...unwritten]
    const opening = connect(device!.deviceId)
    let late = false
    void opening.then((opened) => late && opened.close(), () => {})
    return within(answerMs, opening).catch((error: unknown) => {
      late = true
      throw error
    })
  }
}

/** A page closed or a phone without power right after "saved" must not lose the event, so the browser writes it to disk first. */
const DURABLE: IDBTransactionOptions = { durability: 'strict' }

/** Builds the {@link EventStore} operations on top of an open database; `connect` opens it again. */
function createStore(
  first: IDBPDatabase<TimingDb>, connect: (unwritten: StoredEvent[]) => Promise<IDBPDatabase<TimingDb>>, deviceId: string, options: EventStoreOptions,
): EventStore {
  const { backup, onBackupError, answerMs = ANSWER_MS } = options
  let current = first
  let closed = false
  /** Set while the database is being opened again, so that several failed operations share the new connection. */
  let renewal: Promise<void> | undefined

  async function renew(): Promise<void> {
    current.close()
    // A copy: a write that ends while the second copy is being read would take its event away here, and what was read lacks it.
    const next = await connect([...unwritten.values()])
    // close() may have run meanwhile.
    if (closed) next.close()
    current = next
  }

  /**
   * Runs an operation, and once more with a new connection if it fails.
   *
   * @remarks The browser may end a connection for good, for example when it stops its storage process in the background.
   * Without a new one, every later time would fail until somebody reloads the page. No answer counts as a failure too, because
   * one hanging write would otherwise keep all later times waiting. If it gets through after all, nothing is stored twice.
   */
  async function use<T>(work: (db: IDBPDatabase<TimingDb>) => Promise<T>): Promise<T> {
    const db = current
    try {
      return await within(answerMs, work(db))
    } catch (error) {
      if (closed) throw error
      if (db === current) await (renewal ??= renew().finally(() => (renewal = undefined)))
      return await within(answerMs, work(current))
    }
  }

  /**
   * How often the phone has left its server, and up to which time an answer has named the next one. In memory as well, because
   * a write takes a while or fails, and the times of one club must not go to another one because of that.
   */
  let left = 0
  let arrived = 0

  /** The server the phone talks to, or undefined while that is open. */
  const serverOf = (record: DeviceRecord | undefined): string | undefined => (left === arrived ? record?.server : undefined)

  /** The writes to the second copy, one after the other: reading it back takes the last line of an event. */
  let backingUp = Promise.resolve()
  /** The newest state of every event that is not in the second copy yet, by its id. A database made anew would lack them. */
  const unwritten = new Map<string, StoredEvent>()

  /**
   * Writes events to the second copy. They are in IndexedDB already, so nobody waits for it, and its failure is only reported.
   */
  function backUp(events: StoredEvent[]): void {
    if (!backup) return
    for (const e of events) {
      unwritten.set(e.id, e)
      // An answer that comes too late still counts here.
      const write = () => backup.append(e).then(() => {
        if (unwritten.get(e.id) === e) unwritten.delete(e.id)
      })
      backingUp = backingUp.then(() => within(answerMs, write())).catch((error: unknown) => onBackupError?.(error))
    }
  }

  /**
   * Moves the given `saved` events to `status` in one transaction. Ids not found and events that
   * are already confirmed or rejected are left alone: no answer changes them any more (Spec 6.2).
   */
  const setStatus = (ids: string[], status: EventStatus): Promise<void> => use(async (db) => {
    const tx = db.transaction('events', 'readwrite')
    for (const id of ids) {
      const stored = await tx.store.get(id)
      if (stored?.status === 'saved') await tx.store.put({ ...stored, status })
    }
    await tx.done
  })

  /** The `saved` events, how many others there are, and the server the phone talks to, all from one moment. */
  const readSaved = () => use(async (db) => {
    const tx = db.transaction(['device', 'events'])
    const byStatus = tx.objectStore('events').index('status')
    const [record, saved, confirmed, rejected] = await Promise.all([
      tx.objectStore('device').get(DEVICE_KEY), byStatus.getAll('saved'), byStatus.count('confirmed'), byStatus.count('rejected'),
    ])
    // The status index is ordered by status, then primary key (a UUID), not by seq, so sort by seq. Volumes are small
    // (hundreds per event).
    return { record, saved: saved.sort((a, b) => a.seq - b.seq), confirmed, rejected }
  })

  /** Changes the device record. */
  const setRecord = (change: (record: DeviceRecord) => Partial<DeviceRecord>): Promise<void> => use(async (db) => {
    const tx = db.transaction('device', 'readwrite')
    const record = await tx.store.get(DEVICE_KEY)
    if (!record) throw new Error('Device record is missing in the event database.')
    await tx.store.put({ ...record, ...change(record) }, DEVICE_KEY)
    await tx.done
  })

  return {
    deviceId,

    async record(e) {
      // Chosen before the first attempt: an attempt may fail although the event was written.
      const id = e.id ?? newUuid()
      const stored = await use(async (db) => {
        // Reading the counter, increasing it and writing the event share one readwrite transaction.
        // IndexedDB serialises such transactions, so concurrent calls get distinct seq values.
        const tx = db.transaction(['device', 'events'], 'readwrite', DURABLE)
        const [record, known] = await Promise.all([tx.objectStore('device').get(DEVICE_KEY), tx.objectStore('events').get(id)])
        if (known) return known
        if (!record) throw new Error('Device record is missing in the event database.')
        const server = serverOf(record)
        // Only the caller fields are copied by name, so extra keys on `e` can never override
        // the values the store assigns.
        const added: StoredEvent = {
          id,
          deviceId: record.deviceId,
          timeBase: e.timeBase,
          seq: record.nextSeq,
          type: e.type,
          monoTs: e.monoTs,
          wallTs: e.wallTs,
          payload: e.payload,
          status: 'saved',
          ...(server !== undefined && { server }),
        }
        // All promises are awaited together, so a failing put/add surfaces once as the thrown error
        // and none of the others is left as an unhandled rejection. tx.done makes this resolve only
        // when the transaction is committed, not when the writes are queued.
        await Promise.all([
          tx.objectStore('device').put({ ...record, nextSeq: record.nextSeq + 1 }, DEVICE_KEY),
          tx.objectStore('events').add(added),
          tx.done,
        ])
        return added
      })
      backUp([stored])
      return stored
    },

    async pending(limit) {
      const { record, saved } = await readSaved()
      const server = serverOf(record)
      return saved.filter((e) => isFor(e, server)).slice(0, limit)
    },

    markConfirmed: (ids) => setStatus(ids, 'confirmed'),
    markRejected: (ids) => setStatus(ids, 'rejected'),

    async noteServer({ id, restore }) {
      const leftBefore = left
      const { again, assigned } = await use(async (db) => {
        // Nearly every answer brings the known state, so look before locking the events for writing.
        const before = await db.get('device', DEVICE_KEY)
        if (serverOf(before) === id && before?.servers?.[id] === restore) return { again: 0, assigned: [] }
        // One transaction: a page closed halfway must neither forget the restore nor the events to send again.
        const tx = db.transaction(['device', 'events'], 'readwrite')
        const record = await tx.objectStore('device').get(DEVICE_KEY)
        if (!record) throw new Error('Device record is missing in the event database.')
        const known = record.servers?.[id]
        // Leaving the one before may not have been stored, so what it resets is reset here too.
        const keptDays = serverOf(record) === undefined ? [] : record.keptDays
        await tx.objectStore('device').put({ ...record, keptDays, server: id, servers: { ...record.servers, [id]: restore } }, DEVICE_KEY)
        const events = tx.objectStore('events')
        const waiting = (await events.index('status').getAll('saved')).filter((e) => e.server === undefined)
        // What another club has confirmed is none of this one's business.
        const missing = known === undefined || known === restore ? []
          : (await events.index('status').getAll('confirmed')).filter((e) => isFor(e, id))
        const assigned = waiting.map((e) => ({ ...e, server: id }))
        await Promise.all([...assigned, ...missing.map((e) => ({ ...e, status: 'saved' as const }))].map((e) => events.put(e)))
        await tx.done
        return { again: missing.length, assigned }
      })
      // The phone may have been on its way again meanwhile.
      arrived = Math.max(arrived, leftBefore)
      backUp(assigned)
      return again
    },

    // Not only the server is open again but also the decision: whoever scans once more may have changed their mind.
    leaveServer() {
      left++
      return setRecord(() => ({ server: undefined, keptDays: [] }))
    },

    async held() {
      const { record, saved } = await readSaved()
      const server = serverOf(record)
      const taps = saved.filter((e) => e.type === 'Tap' && isHeld(e, server))
      const open = taps.filter((e) => !record?.keptDays?.includes(dayOf(e)))
      if (open.length === 0) return { taps, ask: null }
      const day = dayOf(open.reduce((a, b) => (b.wallTs > a.wallTs ? b : a)))
      return { taps, ask: { day, taps: open.filter((e) => dayOf(e) === day) } }
    },

    async takeOverHeld(day) {
      const moved = await use(async (db) => {
        const tx = db.transaction(['device', 'events'], 'readwrite')
        const server = serverOf(await tx.objectStore('device').get(DEVICE_KEY))
        // The clock measurements go along; without them the times would be less exact.
        // Those from before midnight too.
        const waiting = (await tx.objectStore('events').index('status').getAll('saved')).filter((e) => isHeld(e, server))
        const ofDay = waiting.filter((e) => dayOf(e) === day)
        const timeBases = new Set(ofDay.filter((e) => e.type === 'Tap').map((e) => e.timeBase))
        const taken = waiting.filter((e) => ofDay.includes(e) || (e.type === 'ClockSample' && timeBases.has(e.timeBase)))
          .map((e) => ({ ...e, server }))
        await Promise.all(taken.map((e) => tx.objectStore('events').put(e)))
        await tx.done
        return taken
      })
      backUp(moved)
    },

    keepHeld: (day) => setRecord((record) => ({ keptDays: [...(record.keptDays ?? []), day] })),

    async renumber(ids, nextSeq) {
      const changed = await use(async (db) => {
        const tx = db.transaction(['device', 'events'], 'readwrite', DURABLE)
        const record = await tx.objectStore('device').get(DEVICE_KEY)
        if (!record) throw new Error('Device record is missing in the event database.')
        let seq = Math.max(record.nextSeq, nextSeq)
        const server = serverOf(record)
        const saved = (await tx.objectStore('events').index('status').getAll('saved'))
          .filter((e) => isFor(e, server)).sort((a, b) => a.seq - b.seq)
        const first = saved.find((e) => ids.includes(e.id))
        const renumbered = saved.filter((e) => first && e.deviceId === first.deviceId && e.seq >= first.seq).map((e) => ({ ...e, seq: seq++ }))
        await Promise.all(renumbered.map((e) => tx.objectStore('events').put(e)))
        await tx.objectStore('device').put({ ...record, nextSeq: seq }, DEVICE_KEY)
        await tx.done
        return renumbered
      })
      backUp(changed)
    },

    async list() {
      // The seq index is ascending; reverse for newest first.
      return (await use((db) => db.getAllFromIndex('events', 'seq'))).reverse()
    },

    async counts() {
      const { record, saved, confirmed, rejected } = await readSaved()
      const server = serverOf(record)
      return { saved: saved.filter((e) => !isHeld(e, server)).length, confirmed, rejected }
    },

    close() {
      closed = true
      current.close()
    },
  }
}
