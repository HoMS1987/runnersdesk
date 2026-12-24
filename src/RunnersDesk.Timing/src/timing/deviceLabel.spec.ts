import { describe, expect, it } from 'vitest'
import { detectDeviceKind, loadDeviceLabel, readDeviceLabel, saveDeviceLabel } from './deviceLabel'

/** In-memory stand-in for localStorage. */
function memory(initial: Record<string, string> = {}) {
  const data = { ...initial }
  return { getItem: (key: string) => data[key] ?? null, setItem: (key: string, value: string) => void (data[key] = value) }
}

// Proves what the device knows about its own name and how it describes itself to the laptop.
describe('deviceLabel', () => {
  it.each([
    [{ number: 2, name: 'Ziel links' }, { number: 2, name: 'Ziel links' }],
    [{ number: 2, name: null }, { number: 2, name: null }],
    [{ number: 2 }, { number: 2, name: null }],
    [{ number: '2', name: 'x' }, null],
    [{}, null],
    [null, null],
    [undefined, null],
  ])('reads %j as %j', (value, expected) => {
    expect(readDeviceLabel(value)).toEqual(expected)
  })

  it('keeps the label for the next start and ignores a damaged one', () => {
    const storage = memory()
    expect(loadDeviceLabel(storage)).toBeNull()
    saveDeviceLabel({ number: 3, name: 'Wendepunkt' }, storage)
    expect(loadDeviceLabel(storage)).toEqual({ number: 3, name: 'Wendepunkt' })
    expect(loadDeviceLabel(memory({ 'runnersdesk.device': '{' }))).toBeNull()
  })

  it.each([
    ['Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 Chrome/140.0.0.0 Mobile Safari/537.36', 5, 'Android'],
    ['Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 Version/18.1 Mobile/15E148 Safari/604.1', 5, 'IPhone'],
    ['Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/18.1 Safari/605.1.15', 5, 'IPad'],
    ['Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/18.1 Safari/605.1.15', 0, 'Mac'],
    ['Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/140.0.0.0 Safari/537.36', 10, 'Windows'],
    ['Mozilla/5.0 (X11; Linux x86_64; rv:140.0) Gecko/20100101 Firefox/140.0', 0, 'Linux'],
    ['Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 Chrome/140.0.0.0 Safari/537.36', 5, 'Android'],
    ['Mozilla/5.0 (X11; CrOS x86_64 14541.0.0) AppleWebKit/537.36 Chrome/140.0.0.0 Safari/537.36', 0, 'Other'],
  ])('recognises %s with %i touch points as %s', (userAgent, maxTouchPoints, expected) => {
    expect(detectDeviceKind({ userAgent, maxTouchPoints })).toBe(expected)
  })
})
