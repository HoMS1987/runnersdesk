import { openDB, type DBSchema, type IDBPDatabase } from 'idb'
import type { ClockSamplePayload, EventType, TimingEventDto } from './contract'
import { newUuid } from './ids'

/**
 * Upload state of a stored event: `saved` = on the phone only, `confirmed` = the server stored it,
 * `rejected` = the server refused it permanently (Spec 6.2).
 */
export type EventStatus = 'saved' | 'confirmed' | 'rejected'

/** A timing event together with its upload state. */
export interface StoredEvent extends TimingEventDto {
  status: EventStatus
}

/** Input of {@link EventStore.record}; id, device id, seq and status are assigned by the store. */
export interface NewEvent {
  type: EventType
  timeBase: string
  monoTs: number
  wallTs: number
  payload: ClockSamplePayload | null
}

/** Number of events per status. */
export interface EventCounts {
  saved: number
  confirmed: number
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
  /** Returns all events, newest `seq` first. */
  list(): Promise<StoredEvent[]>
  /** Counts events per status. */
  counts(): Promise<EventCounts>
  /** Closes the database connection. */
  close(): void
}

/** Key of the single record in the `device` store. */
const DEVICE_KEY = 'self'

interface DeviceRecord {
  deviceId: string
  /** The seq the next recorded event gets. */
  nextSeq: number
}

interface TimingDb extends DBSchema {
  device: { key: string; value: DeviceRecord }
  events: {
    key: string
    value: StoredEvent
    indexes: { seq: number; status: EventStatus }
  }
}

/**
 * Opens (and on first use creates) the event database.
 *
 * @param name Database name; tests pass a unique one per test to stay isolated.
 * @remarks The device record is created inside the upgrade transaction. IndexedDB runs upgrades
 * one at a time per database, so two concurrent first opens cannot create two device ids.
 */
export async function openEventStore(name = 'runnersdesk-timing'): Promise<EventStore> {
  const db = await openDB<TimingDb>(name, 1, {
    upgrade(upgradeDb, _old, _new, tx) {
      upgradeDb.createObjectStore('device')
      const events = upgradeDb.createObjectStore('events', { keyPath: 'id' })
      events.createIndex('seq', 'seq')
      events.createIndex('status', 'status')
      // Not awaited: put() is queued in the upgrade transaction, which idb completes itself.
      void tx.objectStore('device').put({ deviceId: newUuid(), nextSeq: 1 }, DEVICE_KEY)
    },
  })

  const device = await db.get('device', DEVICE_KEY)
  if (!device) throw new Error('Device record is missing in the event database.')
  return createStore(db, device.deviceId)
}

function createStore(db: IDBPDatabase<TimingDb>, deviceId: string): EventStore {
  /** Sets the status of the given ids in one transaction; ids not found are skipped. */
  async function setStatus(ids: string[], status: EventStatus): Promise<void> {
    const tx = db.transaction('events', 'readwrite')
    for (const id of ids) {
      const stored = await tx.store.get(id)
      if (stored) await tx.store.put({ ...stored, status })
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
      const stored: StoredEvent = { id: newUuid(), deviceId, seq: record.nextSeq, status: 'saved', ...e }
      await tx.objectStore('device').put({ ...record, nextSeq: record.nextSeq + 1 }, DEVICE_KEY)
      await tx.objectStore('events').add(stored)
      // Resolve only when the transaction is committed, not when the writes are queued.
      await tx.done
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
