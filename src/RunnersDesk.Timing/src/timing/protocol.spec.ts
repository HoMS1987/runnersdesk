import { describe, expect, it, vi } from 'vitest'
import { createProtocolCheck } from './protocol'

// Proves which side is told to update. A missing version is version 1: servers before this check sent none.
describe('protocol', () => {
  it.each([
    [1, { protocol: 1 }, 'ok'],
    [1, {}, 'ok'],
    [1, null, 'ok'],
    [1, { protocol: 'x' }, 'ok'],
    [1, { protocol: 2 }, 'phoneOlder'],
    [2, { protocol: 1 }, 'serverOlder'],
    [2, {}, 'serverOlder'],
  ])('version %i reads the answer %j as %s', (own, answer, expected) => {
    const check = createProtocolCheck(undefined, own)
    expect(check.note(answer)).toBe(expected === 'ok')
    expect(check.state).toBe(expected)
  })

  it('forgets a difference when the server is out of reach or has been updated, and reports every change once', () => {
    const onChange = vi.fn()
    const check = createProtocolCheck(onChange)
    check.note({ protocol: 2 })
    check.note({ protocol: 2 })
    expect(onChange).toHaveBeenCalledTimes(1)
    check.lost()
    expect(check.state).toBe('ok')
    check.note({ protocol: 2 })
    check.note({ protocol: 1 })
    expect(check.state).toBe('ok')
    expect(onChange).toHaveBeenCalledTimes(4)
  })
})
