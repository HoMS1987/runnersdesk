import { describe, expect, it } from 'vitest'
import { apiUrl, isNativeApp, loadServerAddress, normalizeServerAddress, saveServerAddress } from './serverAddress'

describe('normalizeServerAddress', () => {
  // Helpers type what the server shows; the app adds what they leave out (spec of the Android prototype).
  it.each([
    ['192.168.1.20:5080', 'http://192.168.1.20:5080'],
    [' 192.168.1.20:5080 ', 'http://192.168.1.20:5080'],
    ['192.168.1.20', 'http://192.168.1.20:5080'],
    ['http://192.168.1.20:5080/', 'http://192.168.1.20:5080'],
    ['http://laptop.local:6000', 'http://laptop.local:6000'],
    ['https://runnersdesk.example', 'https://runnersdesk.example'],
    ['HTTP://192.168.1.20:5080', 'http://192.168.1.20:5080'],
    // As the laptop shows it next to the QR code.
    ['192.168.1.20:5080/t/', 'http://192.168.1.20:5080'],
    ['192.168.1.20:5080/t', 'http://192.168.1.20:5080'],
  ])('turns %j into %j', (input, expected) => {
    expect(normalizeServerAddress(input)).toBe(expected)
  })

  // Anything that is not a plain server address is refused, so a typo is shown at once instead of failing later.
  it.each([[''], ['   '], ['ftp://192.168.1.20'], ['http://'], ['192.168.1.20:5080/test/'], ['192.168.1.20:5080/t/x'], ['not a host']])(
    'refuses %j',
    (input) => {
      expect(normalizeServerAddress(input)).toBeNull()
    },
  )
})

describe('apiUrl', () => {
  // In the browser the page comes from the server, so the empty base keeps every call relative.
  it('keeps the path relative without a base', () => {
    expect(apiUrl('', '/api/clock')).toBe('/api/clock')
  })

  it('puts the server address in front of the path', () => {
    expect(apiUrl('http://192.168.1.20:5080', '/api/clock')).toBe('http://192.168.1.20:5080/api/clock')
  })
})

describe('isNativeApp', () => {
  // Capacitor puts its bridge on window; a normal browser has none.
  it('is false in the browser', () => {
    expect(isNativeApp({})).toBe(false)
  })

  it('is true when Capacitor reports a native platform', () => {
    expect(isNativeApp({ Capacitor: { isNativePlatform: () => true } })).toBe(true)
  })

  // Capacitor's web fallback also defines the object, but reports no native platform.
  it('is false when Capacitor runs as plain web', () => {
    expect(isNativeApp({ Capacitor: { isNativePlatform: () => false } })).toBe(false)
  })
})

describe('server address storage', () => {
  /** Minimal in-memory stand-in for localStorage. */
  function memoryStorage(): Pick<Storage, 'getItem' | 'setItem'> {
    const items = new Map<string, string>()
    return {
      getItem: (key) => items.get(key) ?? null,
      setItem: (key, value) => void items.set(key, value),
    }
  }

  it('returns null before an address was saved', () => {
    expect(loadServerAddress(memoryStorage())).toBeNull()
  })

  it('returns the saved address', () => {
    const storage = memoryStorage()
    saveServerAddress('http://192.168.1.20:5080', storage)
    expect(loadServerAddress(storage)).toBe('http://192.168.1.20:5080')
  })

  // A damaged or hand-edited value must not be used as an address.
  it('ignores a stored value that is not a valid address', () => {
    const storage = memoryStorage()
    storage.setItem('runnersdesk.server', 'ftp://nonsense')
    expect(loadServerAddress(storage)).toBeNull()
  })
})
