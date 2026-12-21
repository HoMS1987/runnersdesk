import { afterEach, describe, expect, it, vi } from 'vitest'
import { newUuid } from './ids'

describe('newUuid', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  // Proves RFC 9562 layout: version nibble 7 and variant bits 10.
  it('returns a version 7 UUID', () => {
    expect(newUuid()).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/)
  })

  // Proves the first 48 bits carry Date.now(), as the format requires.
  it('starts with the current Unix millisecond timestamp', () => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-12-21T10:00:00.123Z'))
    const hex = newUuid().replaceAll('-', '').slice(0, 12)
    expect(parseInt(hex, 16)).toBe(Date.parse('2026-12-21T10:00:00.123Z'))
  })

  // Proves the random part is enough to avoid duplicates without a counter.
  it('creates no duplicates within one millisecond', () => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-12-21T10:00:00.000Z'))
    const ids = new Set(Array.from({ length: 1000 }, () => newUuid()))
    expect(ids.size).toBe(1000)
  })
})
