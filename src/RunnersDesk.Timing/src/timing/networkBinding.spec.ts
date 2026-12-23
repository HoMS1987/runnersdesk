import { afterEach, describe, expect, it, vi } from 'vitest'
import type { LocalNetworkPlugin } from './localNetworkPlugin'
import { createNetworkBinding, serverIpv4 } from './networkBinding'

describe('serverIpv4', () => {
  it.each([
    ['http://192.168.137.1:5081', '192.168.137.1'],
    ['https://10.0.0.5', '10.0.0.5'],
  ])('takes the address out of %s', (address, ip) => {
    expect(serverIpv4(address)).toBe(ip)
  })

  // Names would need DNS first; a name that only contains an address, as in the Plex model, is still a name.
  it.each([null, 'http://laptop.local:5080', 'https://192-168-137-1.example.org', 'http://[fd00::1]:5080'])(
    'has none for %s',
    (address) => {
      expect(serverIpv4(address)).toBeNull()
    },
  )
})

describe('createNetworkBinding', () => {
  afterEach(() => {
    vi.restoreAllMocks()
  })

  /** Fake plugin that also answers `then`, like the real Capacitor proxy. */
  function fakePlugin() {
    const then = vi.fn()
    const setServer = vi.fn(async (_options: { ip: string | null }) => {})
    return { plugin: { setServer, then } as Pick<LocalNetworkPlugin, 'setServer'>, setServer, then }
  }

  it('reports every server in order and loads the plugin once', async () => {
    const { plugin, setServer, then } = fakePlugin()
    const loadPlugin = vi.fn(async () => ({ plugin }))
    const binding = createNetworkBinding({ nativeApp: true, loadPlugin })

    binding.useServer('http://192.168.1.20:5080')
    binding.useServer('https://timing.example.org')
    binding.useServer('http://10.0.0.5:5080')

    await vi.waitFor(() => expect(setServer).toHaveBeenCalledTimes(3))
    expect(setServer.mock.calls.map(([options]) => options.ip)).toEqual(['192.168.1.20', null, '10.0.0.5'])
    expect(loadPlugin).toHaveBeenCalledTimes(1)
    expect(then).not.toHaveBeenCalled()
  })

  it('does nothing in the browser', () => {
    const loadPlugin = vi.fn(async () => ({ plugin: fakePlugin().plugin }))
    createNetworkBinding({ nativeApp: false, loadPlugin }).useServer('http://192.168.1.20:5080')
    expect(loadPlugin).not.toHaveBeenCalled()
  })

  // An unhandled rejection would fail this test run; a failure must also not block the next report.
  it('survives a failing plugin and tries again with the next server', async () => {
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {})
    const { plugin, setServer } = fakePlugin()
    setServer.mockRejectedValueOnce(new Error('no permission'))
    const binding = createNetworkBinding({ nativeApp: true, loadPlugin: async () => ({ plugin }) })

    binding.useServer('http://192.168.1.20:5080')
    await vi.waitFor(() => expect(warn).toHaveBeenCalledTimes(1))
    binding.useServer('http://10.0.0.5:5080')

    await vi.waitFor(() => expect(setServer).toHaveBeenLastCalledWith({ ip: '10.0.0.5' }))
  })
})
