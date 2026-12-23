import { describe, expect, it, vi } from 'vitest'
import { createPhoneLog, type PhoneLogOptions } from './phoneLog'

let counter = 0
const uniqueName = () => `log-${Date.now()}-${counter++}`

/** A log whose clock advances one second per entry, starting at 2026-12-21 09:00:00 UTC. */
function createLog(options: PhoneLogOptions = {}) {
  let time = Date.UTC(2026, 11, 21, 9) - 1000
  return createPhoneLog({ name: uniqueName(), now: () => (time += 1000), ...options })
}

// Proves the log on the phone (design 6.13): it survives a restart, stays small and can never disturb the times.
describe('phoneLog', () => {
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
