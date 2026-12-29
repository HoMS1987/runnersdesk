import { openDB, type DBSchema, type IDBPDatabase } from 'idb'

/**
 * What can be logged. The log is read by whoever looks for a fault, so it holds codes and technical details and is
 * not translated; only the screen around it is.
 */
export type LogCode =
  | 'app.started'
  | 'app.hidden'
  | 'app.visible'
  | 'app.error'
  | 'app.link'
  | 'app.linkFailed'
  | 'server.set'
  | 'connection.ok'
  | 'connection.lost'
  | 'access.state'
  | 'upload.done'
  | 'upload.failed'
  | 'upload.rejected'
  | 'upload.again'
  | 'protocol.state'
  | 'upload.renumbered'
  | 'upload.held'
  | 'upload.takenOver'
  | 'upload.kept'
  | 'clock.synced'
  | 'clock.jumped'
  | 'storage.failed'
  | 'storage.persistence'
  | 'tap.failed'
  | 'tap.savedLater'
  | 'backup.failed'
  | 'screen.state'
  | 'wifi.failed'
  | 'localAccess.state'

/** One stored line. */
export interface LogEntry {
  /** Device wall time of the first occurrence, in Unix ms. */
  at: number
  /** What happened. */
  code: LogCode
  /** Technical detail without personal data; empty if there is none. */
  detail: string
  /** How often the same thing happened in a row. */
  count: number
  /** Device wall time of the last occurrence, in Unix ms. */
  lastAt: number
}

/** A stored line with its running number, as it goes to the laptop. */
export interface UnsentEntry extends LogEntry {
  /** Grows with every line of this device and is never used again. */
  number: number
}

/**
 * Log on the device (design 6.13): what happened around the times, for finding faults afterwards.
 *
 * @remarks It lives in its own database, so nothing it does can lock or damage the one with the times.
 */
export interface DeviceLog {
  /** Notes something. Returns at once and never throws; writing happens in the background. */
  add(code: LogCode, detail?: string): void
  /** The whole log as text, oldest line first. Never rejects: without storage it holds what this run noted. */
  text(): Promise<string>
  /**
   * The oldest lines the laptop does not have yet. Never rejects; without storage there are none.
   *
   * @remarks A line that may already be on its way must not change any more, so the same thing happening again
   * starts a new line from here on.
   */
  unsent(limit: number): Promise<UnsentEntry[]>
  /** Remembers that the laptop has every line up to this number. Never rejects. */
  markSent(number: number): Promise<void>
  /** Closes the database after the writes that are already queued. */
  close(): void
}

/** Options of {@link createDeviceLog}. */
export interface DeviceLogOptions {
  /** Database name; tests pass a unique one. */
  name?: string
  /** Largest number of lines; the oldest go first. */
  maxEntries?: number
  /** Wall clock in ms. */
  now?: () => number
  /** Opens the database; tests pass one that fails or hangs. */
  open?: (name: string) => Promise<IDBPDatabase<LogDb>>
}

/** Schema of the log database; the key grows with every line. */
export interface LogDb extends DBSchema {
  entries: { key: number; value: LogEntry }
  /** Holds the number of the last line the laptop has, under {@link SENT_KEY}. */
  state: { key: string; value: number }
}

/**
 * About 200 KB. An upload is logged per batch with times, so this covers a run with several hundred runners
 * together with the days of trying out before it.
 */
const MAX_ENTRIES = 2000

/** Key of the only record in `state`. */
const SENT_KEY = 'sent'

/** Longest detail; a longer text would be a stack trace or page content nobody asked for. */
const MAX_DETAIL = 300

/** Longest wait for the database when the text is requested. */
const READ_TIMEOUT_MS = 3000

/** Opens the log database and creates it on first use. */
function openLogDb(name: string): Promise<IDBPDatabase<LogDb>> {
  return openDB<LogDb>(name, 2, {
    upgrade(db, oldVersion) {
      if (oldVersion < 1) db.createObjectStore('entries', { autoIncrement: true })
      db.createObjectStore('state')
    },
  })
}

/** One line of the text: `2026-12-21T09:00:05.340Z upload.failed Failed to fetch (3x until …)`. */
export function formatEntry(e: LogEntry): string {
  const repeated = e.count > 1 ? ` (${e.count}x until ${new Date(e.lastAt).toISOString()})` : ''
  return `${new Date(e.at).toISOString()} ${e.code}${e.detail ? ` ${e.detail}` : ''}${repeated}`
}

/** Text of an error of any kind, for a log detail. */
export function describeError(error: unknown): string {
  return error instanceof Error ? `${error.name}: ${error.message}` : String(error)
}

/** Creates the log and starts opening its database in the background. */
export function createDeviceLog(options: DeviceLogOptions = {}): DeviceLog {
  const { name = 'runnersdesk-log', maxEntries = MAX_ENTRIES, now = () => Date.now(), open = openLogDb } = options

  /** Entries that are not in the database (yet). They stay here for good if it cannot be written. */
  let unwritten: LogEntry[] = []
  /** The newest entry and its key once written; a repetition is counted there instead of adding a line. */
  let latest: { entry: LogEntry; key?: number } | undefined

  // Async, because a browser that blocks storage throws right away instead of rejecting.
  const db = (async () => open(name))()
  // Handled wherever it is awaited; this keeps it from counting as unhandled.
  db.catch(() => {})
  /** Writes run one after another, so lines keep their order. Never rejects. */
  let queue: Promise<void> = Promise.resolve()

  /** Writes the current state of an entry: a new line, or the higher count of the existing one. */
  async function write(target: { entry: LogEntry; key?: number }): Promise<void> {
    try {
      const tx = (await db).transaction('entries', 'readwrite')
      const [key] = await Promise.all([tx.store.put({ ...target.entry }, target.key), trim(tx.store), tx.done])
      target.key = key
      unwritten = unwritten.filter((e) => e !== target.entry)
    } catch {
      // The entry stays in `unwritten`. There is nowhere else to report a failing log to.
    }
  }

  /** Deletes the oldest lines beyond the limit. Runs in the transaction of the write before it. */
  async function trim(store: {
    count(): Promise<number>
    openCursor(): Promise<{ delete(): Promise<void>; continue(): Promise<unknown> } | null>
  }): Promise<void> {
    let surplus = (await store.count()) - maxEntries
    let cursor = surplus > 0 ? await store.openCursor() : null
    while (cursor && surplus-- > 0) {
      await cursor.delete()
      cursor = (await cursor.continue()) as typeof cursor
    }
  }

  /** Lines of the database after all queued writes. */
  async function readStored(): Promise<LogEntry[]> {
    await queue
    return (await db).getAll('entries')
  }

  return {
    add(code, detail = '') {
      const text = detail.replace(/\s+/g, ' ').trim().slice(0, MAX_DETAIL)
      const at = now()
      if (latest && latest.entry.code === code && latest.entry.detail === text) {
        latest.entry.count++
        latest.entry.lastAt = at
      } else {
        latest = { entry: { at, code, detail: text, count: 1, lastAt: at } }
        unwritten.push(latest.entry)
        // Only reached without a working database.
        if (unwritten.length > maxEntries) unwritten.shift()
      }
      const target = latest
      queue = queue.then(() => write(target))
    },

    async text() {
      let timer: ReturnType<typeof setTimeout> | undefined
      const timeout = new Promise<LogEntry[]>((resolve) => {
        timer = setTimeout(() => resolve([]), READ_TIMEOUT_MS)
      })
      const stored = await Promise.race([readStored().catch(() => []), timeout])
      clearTimeout(timer)
      return [...stored, ...unwritten].map(formatEntry).join('\n')
    },

    async unsent(limit) {
      latest = undefined
      try {
        await queue
        const tx = (await db).transaction(['entries', 'state'])
        const sent = (await tx.objectStore('state').get(SENT_KEY)) ?? 0
        const lines: UnsentEntry[] = []
        let cursor = await tx.objectStore('entries').openCursor(IDBKeyRange.lowerBound(sent, true))
        while (cursor && lines.length < limit) {
          lines.push({ number: cursor.key, ...cursor.value })
          cursor = await cursor.continue()
        }
        return lines
      } catch {
        return []
      }
    },

    async markSent(number) {
      try {
        await (await db).put('state', number, SENT_KEY)
      } catch {
        // The lines go out once more; the laptop sees it by their numbers.
      }
    },

    close() {
      void queue.then(async () => (await db).close()).catch(() => {})
    },
  }
}
