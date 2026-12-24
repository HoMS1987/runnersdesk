import { openDB } from 'idb'
import { describe, expect, it, vi } from 'vitest'
import { createDeviceLog, type DeviceLogOptions } from './deviceLog'

let counter = 0
const uniqueName = () => `log-${Date.now()}-${counter++}`

/** A log whose clock advances one second per entry, starting at 2026-12-21 09:00:00 UTC. */
function createLog(options: DeviceLogOptions = {}) {
  let time = Date.UTC(2026, 11, 21, 9) - 1000
  return createDeviceLog({ name: uniqueName(), now: () => (time += 1000), ...options })
}

// Proves the log on the device (design 6.13): it survives a restart, stays small and can never disturb the times.
describe('deviceLog', () => {
  it('keeps the lines in order and across a restart', async () => {
    const name = uniqueName()
    const first = createLog({ name })
    first.add('app.started', 'version 0.1.0')
    first.add('connection.lost', 'Failed to\n fetch')
    await first.text()
    first.close()

    const second = createLog({ name })
    second.add('connection.ok')
    expect(await second.text()).toBe(
      [
        '2026-12-21T09:00:00.000Z app.started version 0.1.0',
        '2026-12-21T09:00:01.000Z connection.lost Failed to fetch',
        '2026-12-21T09:00:00.000Z connection.ok',
      ].join('\n'),
    )
  })

  it('counts repetitions in one line instead of filling up', async () => {
    const log = createLog()
    log.add('tap.failed', 'quota')
    log.add('tap.failed', 'quota')
    log.add('tap.failed', 'quota')
    log.add('tap.failed', 'other')
    expect((await log.text()).split('\n')).toEqual([
      '2026-12-21T09:00:00.000Z tap.failed quota (3x until 2026-12-21T09:00:02.000Z)',
      '2026-12-21T09:00:03.000Z tap.failed other',
    ])
  })

  it('drops the oldest lines beyond the limit', async () => {
    const log = createLog({ maxEntries: 3 })
    for (let i = 1; i <= 5; i++) log.add('upload.done', `${i}`)
    expect((await log.text()).split('\n').map((l) => l.split(' ').at(-1))).toEqual(['3', '4', '5'])
  })

  it('hands out unsent lines once they are marked, also after a restart', async () => {
    const name = uniqueName()
    const first = createLog({ name })
    for (const detail of ['a', 'b', 'c']) first.add('app.error', detail)
    const batch = await first.unsent(2)
    expect(batch.map((e) => e.detail)).toEqual(['a', 'b'])
    expect((await first.unsent(2)).map((e) => e.detail)).toEqual(['a', 'b'])
    await first.markSent(batch[1].number)
    first.close()

    const second = createLog({ name })
    second.add('app.error', 'd')
    const rest = await second.unsent(10)
    expect(rest.map((e) => e.detail)).toEqual(['c', 'd'])
    expect(rest[0].number).toBeGreaterThan(batch[1].number)
    expect(await second.text()).toContain('app.error a')
  })

  // Otherwise the higher count of a line that is already on the laptop would never get there.
  it('starts a new line for a repetition after handing the line out', async () => {
    const log = createLog()
    log.add('tap.failed', 'quota')
    const [line] = await log.unsent(10)
    await log.markSent(line.number)
    log.add('tap.failed', 'quota')
    expect(await log.unsent(10)).toMatchObject([{ detail: 'quota', count: 1 }])
  })

  it('opens a log from before lines were sent', async () => {
    const name = uniqueName()
    const old = await openDB(name, 1, { upgrade: (db) => void db.createObjectStore('entries', { autoIncrement: true }) })
    await old.add('entries', { at: 1, code: 'app.started', detail: 'old', count: 1, lastAt: 1 })
    old.close()
    expect(await createLog({ name }).unsent(10)).toMatchObject([{ detail: 'old' }])
  })

  it('cuts long details', async () => {
    const log = createLog()
    log.add('app.error', 'x'.repeat(5000))
    expect((await log.text()).length).toBeLessThan(400)
  })

  it('still has the lines of this run when the database cannot be opened', async () => {
    const log = createLog({ open: () => Promise.reject(new Error('no storage')), maxEntries: 2 })
    log.add('storage.failed', 'a')
    log.add('storage.failed', 'b')
    log.add('storage.failed', 'c')
    expect((await log.text()).split('\n').map((l) => l.split(' ').at(-1))).toEqual(['b', 'c'])
    expect(await log.unsent(5)).toEqual([])
    await log.markSent(1)
    expect(() => log.close()).not.toThrow()
  })

  it('does not throw when the browser blocks storage right away', async () => {
    const log = createLog({
      open: () => {
        throw new Error('storage blocked')
      },
    })
    log.add('app.started')
    expect(await log.text()).toContain('app.started')
  })

  it('answers even when the database never opens', async () => {
    vi.useFakeTimers()
    try {
      const log = createLog({ open: () => new Promise(() => {}) })
      log.add('app.started')
      const text = log.text()
      await vi.advanceTimersByTimeAsync(3000)
      expect(await text).toContain('app.started')
    } finally {
      vi.useRealTimers()
    }
  })
})
