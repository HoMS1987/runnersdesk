import type { TimingEventDto } from './contract'

/**
 * Second copy of every recorded event, outside the WebView's IndexedDB (Android app only, see
 * docs/specs/2026-12-21-sicherungsdatei-app-design.md). Events are only ever appended, never changed.
 *
 * @remarks Kept apart from {@link EventStore} on purpose: either side can be replaced on its own, e.g. a later SQLite
 * store for the app would read the existing times once through {@link EventBackup.readAll}.
 */
export interface EventBackup {
  /** Appends one event; resolves only when it is written to storage. */
  append(e: BackedUpEvent): Promise<void>
  /** Returns every readable event in the order it was appended; damaged entries are skipped. */
  readAll(): Promise<BackedUpEvent[]>
}

/** An event as the second copy keeps it. */
export interface BackedUpEvent extends TimingEventDto {
  /** Server the event is for, see `StoredEvent.server`; missing while the phone did not know it yet. */
  server?: string
}

/** The native side of the backup, implemented by `EventBackupPlugin.java` in the Android project. */
export interface EventBackupPlugin {
  /** Appends `line` to the backup file and syncs it to storage. */
  append(options: { line: string }): Promise<void>
  /** Returns the whole backup file; an empty text when it does not exist yet. */
  read(): Promise<{ text: string }>
}

/**
 * One line of the backup file: the event as JSON between two line breaks.
 *
 * @remarks The first one ends a line that was cut off while it was written, for example by an empty battery. Without it the next event would be
 * appended to that fragment, and both would be lost. Empty lines are skipped when reading.
 *
 * @remarks Only the wire fields and the server are written, named one by one, so the changing upload `status` and any extra
 * property never reach the append-only file.
 */
export function toBackupLine(e: BackedUpEvent): string {
  const { id, deviceId, timeBase, seq, type, monoTs, wallTs, payload, server } = e
  return '\n' + JSON.stringify({ id, deviceId, timeBase, seq, type, monoTs, wallTs, payload, server }) + '\n'
}

/** True if `value` has every field of a {@link BackedUpEvent} with the right type. */
function isEvent(value: unknown): value is BackedUpEvent {
  if (typeof value !== 'object' || value === null) return false
  const e = value as Record<string, unknown>
  return (
    typeof e.id === 'string' &&
    typeof e.deviceId === 'string' &&
    typeof e.timeBase === 'string' &&
    Number.isInteger(e.seq) && (e.seq as number) >= 1 &&
    (e.type === 'Tap' || e.type === 'ClockSample') &&
    typeof e.monoTs === 'number' &&
    typeof e.wallTs === 'number' &&
    (e.payload === null || typeof e.payload === 'object') &&
    (e.server === undefined || typeof e.server === 'string')
  )
}

/**
 * Reads the backup file's text back into events.
 *
 * @remarks A crash while appending can leave a cut-off last line, and storage can damage a line; such lines are
 * skipped so the others still count (no recorded time may be lost because of a neighbour).
 */
export function parseBackupLines(text: string): BackedUpEvent[] {
  const events: BackedUpEvent[] = []
  for (const line of text.split('\n')) {
    if (line.trim() === '') continue
    try {
      const value: unknown = JSON.parse(line)
      if (isEvent(value)) events.push(toEvent(value))
    } catch {
      // Damaged line: skipped, see remarks.
    }
  }
  return events
}

/** Copies only the known fields, so unexpected keys in the file do not travel on to the store. */
function toEvent(e: BackedUpEvent): BackedUpEvent {
  return JSON.parse(toBackupLine(e)) as BackedUpEvent
}

/** The backup in the Android app, written through the app's own plugin. */
export function createNativeEventBackup(plugin: EventBackupPlugin): EventBackup {
  return {
    append: (e) => plugin.append({ line: toBackupLine(e) }),
    readAll: async () => parseBackupLines((await plugin.read()).text),
  }
}
