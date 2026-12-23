import { afterEach, describe, expect, it, vi } from 'vitest'
import { createLocalNetworkAccess, isLocalServer } from './localNetworkAccess'
import type { LocalAccessPermission } from './localNetworkPlugin'

const LAPTOP = 'http://192.168.137.1:5081'

describe('isLocalServer', () => {
  it.each([
    LAPTOP,
    'http://10.1.2.3:5080',
    'http://172.16.0.1:5080',
    'http://172.31.255.1:5080',
    'http://169.254.7.7:5080',
    'http://laptop.local:5080',
    'http://laptop:5080',
    'http://[fd00::1]:5080',
    'http://[fe80::1]:5080',
  ])('is true for %s', (address) => expect(isLocalServer(address)).toBe(true))

  it.each([
    'https://timing.example.org',
    'http://203.0.113.7:5080',
    'http://172.15.0.1:5080',
    'http://172.32.0.1:5080',
    'http://192.169.0.1:5080',
    'http://[2001:db8::1]:5080',
    'http://localhost:5080',
    'http://127.0.0.1:5080',
  ])('is false for %s', (address) => expect(isLocalServer(address)).toBe(false))
})

describe('createLocalNetworkAccess', () => {
  afterEach(() => {
    vi.restoreAllMocks()
  })

  function build(first: LocalAccessPermission, nativeApp = true) {
    const plugin = {
      localAccess: vi.fn(async () => ({ state: first })),
      requestLocalAccess: vi.fn(async () => ({ state: 'granted' as LocalAccessPermission })),
      openAppSettings: vi.fn(async () => {}),
    }
    const onChange = vi.fn()
    const access = createLocalNetworkAccess({ nativeApp, onChange, loadPlugin: async () => ({ plugin }) })
    return { access, plugin, onChange }
  }
  /** Lets all pending promises settle. */
  const settle = () => new Promise((resolve) => setTimeout(resolve))

  it.each([
    ['granted', 'ok'],
    ['prompt', 'ask'],
    ['prompt-with-rationale', 'refused'],
    ['denied', 'blocked'],
  ] as const)('turns %s into %s', async (permission, state) => {
    const { access } = build(permission)
    access.useServer(LAPTOP)
    await settle()
    expect(access.state).toBe(state)
  })

  // Android's question appears once per refusal at most, so it must come only after the helper read why.
  it('never shows the question of Android by itself', async () => {
    const { access, plugin } = build('prompt')
    access.useServer(LAPTOP)
    access.recheck()
    await settle()
    expect(plugin.requestLocalAccess).not.toHaveBeenCalled()
  })

  it('is ok and reports it after the helper allowed it', async () => {
    const { access, onChange } = build('prompt')
    access.useServer(LAPTOP)
    await settle()
    onChange.mockClear()
    access.request()
    await settle()
    expect(access.state).toBe('ok')
    expect(onChange).toHaveBeenCalledTimes(1)
  })

  it('notices a permission given in the settings', async () => {
    const { access, plugin } = build('denied')
    access.useServer(LAPTOP)
    await settle()
    plugin.localAccess.mockResolvedValue({ state: 'granted' })
    access.recheck()
    await settle()
    expect(access.state).toBe('ok')
  })

  it.each([
    ['a server on the internet', 'https://timing.example.org', true],
    ['no server', null, true],
    ['the browser', LAPTOP, false],
  ])('asks for nothing with %s', async (_name, address, nativeApp) => {
    const { access, plugin } = build('prompt', nativeApp)
    access.useServer(address)
    access.recheck()
    access.request()
    await settle()
    expect(access.state).toBe('ok')
    expect(plugin.localAccess).not.toHaveBeenCalled()
    expect(plugin.requestLocalAccess).not.toHaveBeenCalled()
  })

  // The answer for the laptop arrives after the helper has switched to a server on the internet.
  it('drops an answer for the previous server', async () => {
    const { access } = build('prompt')
    access.useServer(LAPTOP)
    access.useServer('https://timing.example.org')
    await settle()
    expect(access.state).toBe('ok')
  })

  it('shows nothing when the state cannot be read', async () => {
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {})
    const { access, plugin } = build('prompt')
    plugin.localAccess.mockRejectedValue(new Error('broken'))
    access.useServer(LAPTOP)
    await settle()
    expect(access.state).toBe('ok')
    expect(warn).toHaveBeenCalledTimes(1)
  })
})
