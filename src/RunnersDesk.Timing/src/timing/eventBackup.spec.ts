import { describe, expect, it, vi } from 'vitest'
import { createNativeEventBackup, parseBackupLines, toBackupLine, type EventBackupPlugin } from './eventBackup'
import type { TimingEventDto } from './contract'

const event = (seq: number): TimingEventDto => ({
  id: `00000000-0000-7000-8000-00000000000${seq}`,
  deviceId: '00000000-0000-7000-8000-0000000000aa',
  timeBase: '00000000-0000-7000-8000-0000000000bb',
  seq,
  type: 'Tap',
  monoTs: 10 * seq,
  wallTs: 1_000 * seq,
  payload: null,
})

describe('eventBackup', () => {
  // The upload status changes after recording; the file only ever gets lines appended, so it holds no status.
  it('writes one JSON line per event without the upload status', () => {
    const line = toBackupLine({ ...event(1), status: 'confirmed' } as TimingEventDto)
    expect(line.endsWith('\n')).toBe(true)
    expect(line.trim()).not.toContain('\n')
    expect(JSON.parse(line)).toEqual(event(1))
  })

  it('keeps which server an event is for, and drops a line with a wrong one', () => {
    const known = { ...event(1), server: 'laptop' }
    expect(parseBackupLines(toBackupLine(known) + toBackupLine({ ...event(2), server: 7 } as unknown as TimingEventDto))).toEqual([known])
  })

  it('reads back what it wrote', () => {
    expect(parseBackupLines(toBackupLine(event(1)) + toBackupLine(event(2)))).toEqual([event(1), event(2)])
  })

  // A crash while writing can leave a cut-off last line; damaged lines must not cost the good ones.
  it('skips cut-off, broken and incomplete lines', () => {
    const text = [
      toBackupLine(event(1)),
      'not json\n',
      JSON.stringify({ id: 'x', seq: 3 }) + '\n',
      toBackupLine(event(2)),
      toBackupLine(event(3)).slice(0, 20),
    ].join('')
    expect(parseBackupLines(text)).toEqual([event(1), event(2)])
  })

  // The battery ran out while a line was written. The app goes on with the same file afterwards.
  it('keeps the event after a cut-off one', () => {
    const text = toBackupLine(event(1)) + toBackupLine(event(2)).slice(0, 40) + toBackupLine(event(3))
    expect(parseBackupLines(text)).toEqual([event(1), event(3)])
  })

  it('reads an empty or missing file as no events', () => {
    expect(parseBackupLines('')).toEqual([])
  })

  it('appends through the native plugin and reads its text', async () => {
    const plugin: EventBackupPlugin = {
      append: vi.fn(async () => {}),
      read: vi.fn(async () => ({ text: toBackupLine(event(1)) })),
    }
    const backup = createNativeEventBackup(plugin)
    await backup.append(event(2))
    expect(plugin.append).toHaveBeenCalledWith({ line: toBackupLine(event(2)) })
    expect(await backup.readAll()).toEqual([event(1)])
  })
})
