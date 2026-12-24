import { openDB, type DBSchema, type IDBPDatabase } from 'idb'
import type { ClockSamplePayload, EventType, ServerState, TimingEventDto } from './contract'
import type { EventBackup } from './eventBackup'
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
}

/** Input of {@link EventStore.record}; id, device id, seq and status are assigned by the store. */
export interface NewEvent {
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
  /** Events not yet confirmed or rejected by the server. */
  saved: number
  /** Events the server has stored. */
  confirmed: number
  /** Events the server refused for good. */
  rejected: number
}

/** Phone-side storage of timing events in IndexedDB (Spec 6.1, 6.2). */
export interface EventStore {
  /** Id of this phone, created on the first open and kept for the life of the database. */
  readonly deviceId: string
  /**
   * Stores a new event with the next `seq` and status `saved`.
   *
   * @remarks Resolves only after the transaction has completed, so a resolved promise means the
   * event is durable. No recorded time may be lost (Spec 6.2).
   */
  record(e: NewEvent): Promise<StoredEvent>
  /** Returns up to `limit` events with status `saved`, oldest `seq` first. */
  pending(limit: number): Promise<StoredEvent[]>
  /** Marks events as stored by the server. Unknown ids are ignored. */
  markConfirmed(ids: string[]): Promise<void>
  /** Marks events as permanently refused by the server. Unknown ids are ignored. */
  markRejected(ids: string[]): Promise<void>
  /**
   * Remembers which database a server uses. If a known server restored a backup since, all confirmed events become
   * `saved` again, because the ones that arrived after the backup are missing there (ADR 0041).
   *
   * @returns How many events will be sent again.
   * @remarks A server seen for the first time gets nothing that is already confirmed: the phone may be at another club.
   */
  noteServer(server: ServerState): Promise<number>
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
}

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
}

/**
 * Device identity and events to start a new database with, taken from the backup.
 *
 * @remarks The device id is the one of the event with the highest seq, i.e. the phone's latest identity, and the
 * next seq continues after that device's highest one so new events never reuse a number the server has seen.
 * Events of other device ids are kept as well; the server identifies every event by its own id.
 */
function seedFrom(events: TimingEventDto[]): { device: DeviceRecord; events: StoredEvent[] } {
  if (events.length === 0) return { device: { deviceId: newUuid(), nextSeq: 1 }, events: [] }
  const latest = events.reduce((a, b) => (b.seq > a.seq ? b : a))
  const ownMax = Math.max(...events.filter((e) => e.deviceId === latest.deviceId).map((e) => e.seq))
  // Each id once: a line appended twice must not make the restore fail on the primary key.
  const unique = new Map(events.map((e) => [e.id, { ...e, status: 'saved' as const }]))
  return { device: { deviceId: latest.deviceId, nextSeq: ownMax + 1 }, events: [...unique.values()] }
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
  const { backup, onBackupError } = options
  // Read before opening: the upgrade transaction commits on its own once nothing is queued, so it cannot wait for
  // the file.
  let backedUp: TimingEventDto[] = []
  if (backup) {
    try {
      backedUp = await backup.readAll()
    } catch (error) {
      onBackupError?.(error)
    }
  }

  const db = await openDB<TimingDb>(name, 1, {
    upgrade(upgradeDb, _old, _new, tx) {
      upgradeDb.createObjectStore('device')
      const events = upgradeDb.createObjectStore('events', { keyPath: 'id' })
      events.createIndex('seq', 'seq')
      events.createIndex('status', 'status')
      const seed = seedFrom(backedUp)
      // Not awaited: the writes are queued in the upgrade transaction, which idb completes itself.
      // A failure aborts that transaction and makes openDB reject, so each write's own rejection
      // is a duplicate and is swallowed here to avoid an unhandled rejection.
      tx.objectStore('device').put(seed.device, DEVICE_KEY).catch(() => {})
      for (const e of seed.events) events.put(e).catch(() => {})
    },
  })

  const device = await db.get('device', DEVICE_KEY)
  if (!device) throw new Error('Device record is missing in the event database.')
  return createStore(db, device.deviceId, options)
}

/** Builds the {@link EventStore} operations on top of an open database. */
function createStore(db: IDBPDatabase<TimingDb>, deviceId: string, options: EventStoreOptions): EventStore {
  /**
   * Moves the given `saved` events to `status` in one transaction. Ids not found and events that
   * are already confirmed or rejected are left alone: no answer changes them any more (Spec 6.2).
   */
  async function setStatus(ids: string[], status: EventStatus): Promise<void> {
    const tx = db.transaction('events', 'readwrite')
    for (const id of ids) {
      const stored = await tx.store.get(id)
      if (stored?.status === 'saved') await tx.store.put({ ...stored, status })
    }
    await tx.done
  }

  return {
    deviceId,

    async record(e) {
      // Reading the counter, increasing it and writing the event share one readwrite transaction.
      // IndexedDB serialises such transactions, so concurrent calls get distinct seq values.
      const tx = db.transaction(['device', 'events'], 'readwrite')
      const record = await tx.objectStore('device').get(DEVICE_KEY)
      if (!record) throw new Error('Device record is missing in the event database.')
      // Only the five caller fields are copied by name, so extra keys on `e` can never override
      // the values the store assigns.
      const stored: StoredEvent = {
        id: newUuid(),
        deviceId,
        timeBase: e.timeBase,
        seq: record.nextSeq,
        type: e.type,
        monoTs: e.monoTs,
        wallTs: e.wallTs,
        payload: e.payload,
        status: 'saved',
      }
      // All promises are awaited together, so a failing put/add surfaces once as the thrown error
      // and none of the others is left as an unhandled rejection. tx.done makes this resolve only
      // when the transaction is committed, not when the writes are queued.
      await Promise.all([
        tx.objectStore('device').put({ ...record, nextSeq: record.nextSeq + 1 }, DEVICE_KEY),
        tx.objectStore('events').add(stored),
        tx.done,
      ])
      // The event is committed to IndexedDB at this point; the backup is the second copy. Its failure must not
      // turn a saved time into an error, so it is reported instead (see the spec of the backup file).
      if (options.backup) {
        try {
          await options.backup.append(stored)
        } catch (error) {
          options.onBackupError?.(error)
        }
      }
      return stored
    },

    async pending(limit) {
      // The status index is ordered by status, then primary key (a UUID), not by seq,
      // so collect all saved events and sort by seq. Volumes are small (hundreds per event).
      const saved = await db.getAllFromIndex('events', 'status', 'saved')
      saved.sort((a, b) => a.seq - b.seq)
      return saved.slice(0, limit)
    },

    markConfirmed: (ids) => setStatus(ids, 'confirmed'),
    markRejected: (ids) => setStatus(ids, 'rejected'),

    async noteServer({ id, restore }) {
      // Nearly every answer brings the known state, so look before locking the events for writing.
      if ((await db.get('device', DEVICE_KEY))?.servers?.[id] === restore) return 0
      // One transaction: a page closed halfway must neither forget the restore nor the events to send again.
      const tx = db.transaction(['device', 'events'], 'readwrite')
      const record = await tx.objectStore('device').get(DEVICE_KEY)
      if (!record) throw new Error('Device record is missing in the event database.')
      const known = record.servers?.[id]
      await tx.objectStore('device').put({ ...record, servers: { ...record.servers, [id]: restore } }, DEVICE_KEY)
      const events = tx.objectStore('events')
      const again = known === undefined || known === restore ? [] : await events.index('status').getAll('confirmed')
      await Promise.all(again.map((e) => events.put({ ...e, status: 'saved' })))
      await tx.done
      return again.length
    },

    async list() {
      // The seq index is ascending; reverse for newest first.
      return (await db.getAllFromIndex('events', 'seq')).reverse()
    },

    async counts() {
      const [saved, confirmed, rejected] = await Promise.all([
        db.countFromIndex('events', 'status', 'saved'),
        db.countFromIndex('events', 'status', 'confirmed'),
        db.countFromIndex('events', 'status', 'rejected'),
      ])
      return { saved, confirmed, rejected }
    },

    close: () => db.close(),
  }
}
