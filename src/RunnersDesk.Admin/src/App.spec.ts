import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App.vue'

// The real list opens a SignalR connection; this stand-in keeps the "whole page" test off the network.
vi.mock('@microsoft/signalr', () => {
  const connection = {
    on: () => {},
    onreconnected: () => {},
    onclose: () => {},
    start: () => Promise.resolve(),
    stop: () => Promise.resolve(),
  }
  class HubConnectionBuilder {
    withUrl() {
      return this
    }
    withAutomaticReconnect() {
      return this
    }
    build() {
      return connection
    }
  }
  return { HubConnectionBuilder }
})

// Test data only; no real club or runner data.
const status = { product: 'RunnersDesk', version: '0.1.0-alpha01', settingsError: null }

/** A fetch result with a JSON body; a status of 4xx/5xx makes `response.ok` false. */
function answer(body: unknown, init?: ResponseInit) {
  return Promise.resolve(new Response(JSON.stringify(body), init))
}

/** Mount options that replace QR code and live list: their own fetch would consume the stubbed answers and call counts below. */
const options = { global: { stubs: { JoinCode: true, TimingLive: true } } }

// Proves the admin start page: it shows the server status, retries until the server is there (the browser often
// opens before the server is ready) and surfaces a settings error (ADR 0024).
describe('App', () => {
  // Fake timers make the 2 s retry deterministic.
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => {
    vi.useRealTimers()
    // Removes the fetch stub so tests stay independent.
    vi.unstubAllGlobals()
  })

  it('shows the version once the server answers', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer(status)))

    const app = mount(App, options)
    await flushPromises()

    expect(app.text()).toContain('Version 0.1.0-alpha01')
  })

  it('keeps asking until the server answers when it starts after the page', async () => {
    const fetch = vi
      .fn()
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockImplementation(() => answer(status))
    vi.stubGlobal('fetch', fetch)

    const app = mount(App, options)
    await flushPromises()
    expect(app.text()).toContain('Keine Verbindung zum Server')

    await vi.advanceTimersByTimeAsync(2000)
    await flushPromises()

    expect(fetch).toHaveBeenCalledTimes(2)
    expect(app.text()).toContain('Version 0.1.0-alpha01')
  })

  // fetch does not reject on 503, so the page must check the status itself.
  it('also retries when the server answers with an error', async () => {
    const fetch = vi
      .fn()
      .mockImplementationOnce(() => answer({}, { status: 503 }))
      .mockImplementation(() => answer(status))
    vi.stubGlobal('fetch', fetch)

    const app = mount(App, options)
    await flushPromises()
    await vi.advanceTimersByTimeAsync(2000)
    await flushPromises()

    expect(app.text()).toContain('Version 0.1.0-alpha01')
  })

  // Closing the page must cancel the timer; otherwise it would poll forever.
  it('stops asking when the page is closed', async () => {
    const fetch = vi.fn().mockRejectedValue(new TypeError('Failed to fetch'))
    vi.stubGlobal('fetch', fetch)

    const app = mount(App, options)
    await flushPromises()
    app.unmount()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(fetch).toHaveBeenCalledTimes(1)
  })

  // Guards against the QR code or the live list silently missing from the page: renders the real components, not stubs.
  it('shows the code for phones and the live list below the status', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn((url: string) => {
        if (url === '/api/timing/events') return answer({ taps: [], devices: [], now: 0 })
        if (url === '/api/timing/join-code') return answer({ code: 'K7QF2M9XPT', port: 5080, addresses: [] })
        return answer(status)
      }),
    )

    const app = mount(App)
    await flushPromises()

    expect(app.text()).toContain('Version 0.1.0-alpha01')
    expect(app.text()).toContain('Handy oder Tablet verbinden')
    expect(app.text()).toContain('Zeitnahme (Test)')
    expect(app.text()).toContain('Noch keine Zeiten')
    app.unmount()
  })

  it('shows a settings error from the server', async () => {
    vi.stubGlobal('fetch', vi.fn(() => answer({ ...status, settingsError: 'runnersdesk.toml: line 3' })))

    const app = mount(App, options)
    await flushPromises()

    expect(app.get('[role="alert"]').text()).toContain('runnersdesk.toml: line 3')
  })
})
