import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App.vue'

const status = { product: 'RunnersDesk', version: '0.1.0-alpha01', settingsError: null }

function answer(body: unknown, init?: ResponseInit) {
  return Promise.resolve(new Response(JSON.stringify(body), init))
}

describe('App', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  it('shows the version once the server answers', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer(status)))

    const app = mount(App)
    await flushPromises()

    expect(app.text()).toContain('Version 0.1.0-alpha01')
  })

  it('keeps asking until the server answers when it starts after the page', async () => {
    const fetch = vi
      .fn()
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockImplementation(() => answer(status))
    vi.stubGlobal('fetch', fetch)

    const app = mount(App)
    await flushPromises()
    expect(app.text()).toContain('Keine Verbindung zum Laptop')

    await vi.advanceTimersByTimeAsync(2000)
    await flushPromises()

    expect(fetch).toHaveBeenCalledTimes(2)
    expect(app.text()).toContain('Version 0.1.0-alpha01')
  })

  it('also retries when the server answers with an error', async () => {
    const fetch = vi
      .fn()
      .mockImplementationOnce(() => answer({}, { status: 503 }))
      .mockImplementation(() => answer(status))
    vi.stubGlobal('fetch', fetch)

    const app = mount(App)
    await flushPromises()
    await vi.advanceTimersByTimeAsync(2000)
    await flushPromises()

    expect(app.text()).toContain('Version 0.1.0-alpha01')
  })

  it('stops asking when the page is closed', async () => {
    const fetch = vi.fn().mockRejectedValue(new TypeError('Failed to fetch'))
    vi.stubGlobal('fetch', fetch)

    const app = mount(App)
    await flushPromises()
    app.unmount()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(fetch).toHaveBeenCalledTimes(1)
  })

  it('shows a settings error from the server', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer({ ...status, settingsError: 'runnersdesk.toml: line 3' })))

    const app = mount(App)
    await flushPromises()

    expect(app.get('[role="alert"]').text()).toContain('runnersdesk.toml: line 3')
  })
})
