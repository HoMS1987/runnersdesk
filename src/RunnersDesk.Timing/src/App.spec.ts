import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App.vue'
import { pwaState } from './pwa'

/** Each test opens its own IndexedDB so tests never see each other's events. */
let counter = 0
const uniqueName = () => `app-${Date.now()}-${counter++}`

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })

interface Behaviour {
  /** Answer for /api/timing/events given the posted ids; defaults to "all stored". */
  upload?: (ids: string[]) => Response
  /** When true the whole server is unreachable. */
  offline?: boolean
  /** When true /api/clock answers like the real server. */
  clock?: boolean
}

/** Fake laptop. Without `clock` the clock endpoint fails, so only taps get a seq (tap #1 is seq 1). */
function stubServer(b: Behaviour = {}) {
  const fetchStub = vi.fn(async (url: unknown, init?: RequestInit) => {
    if (b.offline) throw new TypeError('Failed to fetch')
    if (url === '/api/clock') {
      if (!b.clock) throw new TypeError('no clock')
      const { t0 } = JSON.parse(init!.body as string) as { t0: number }
      // Server clock 30 ms ahead of the phone, no processing time.
      return json({ t0, t1: t0 + 30, t2: t0 + 30 })
    }
    const ids = (JSON.parse(init!.body as string) as { events: { id: string }[] }).events.map((e) => e.id)
    return b.upload ? b.upload(ids) : json({ stored: ids, rejected: [] })
  })
  vi.stubGlobal('fetch', fetchStub)
  return fetchStub
}

describe('App', () => {
  let app: VueWrapper | undefined

  beforeEach(() => {
    pwaState.offlineReady = false
    pwaState.needRefresh = false
  })

  afterEach(() => {
    app?.unmount()
    app = undefined
    vi.unstubAllGlobals()
    Reflect.deleteProperty(navigator, 'storage')
  })

  async function open() {
    app = mount(App, { props: { dbName: uniqueName() } })
    await flushPromises()
    return app
  }

  async function tapButton(a: VueWrapper) {
    await a.get('button').trigger('click')
  }

  // Spec 6.8: the list shows the stored status only; "übertragen" appears after the server stored it.
  it('lists a tap as gespeichert and then übertragen after the server confirmed', async () => {
    stubServer()
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    expect(a.text()).toContain('#1')
    expect(a.text()).toMatch(/\d\d:\d\d:\d\d,\d/)
    expect(a.text()).toContain('Verbunden')
    expect(a.text()).toContain('0 offen')
  })

  // Anti-goal: never claim "übertragen" before the server stored it.
  it('shows gespeichert and 1 offen while the laptop is unreachable', async () => {
    stubServer({ offline: true })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('1 offen'))
    expect(a.text()).toContain('Keine Verbindung')
    expect(a.text()).toContain('gespeichert')
    expect(a.text()).not.toContain('übertragen')
  })

  it('reports events the laptop rejected', async () => {
    stubServer({ upload: (ids) => json({ stored: [], rejected: ids.map((id) => ({ id, reason: 'invalid' })) }) })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('1 Zeiten vom Laptop abgelehnt'))
    expect(a.text()).toContain('abgelehnt')
  })

  // Repeated fast taps must all be stored: the button is never disabled.
  it('stores every one of several fast taps, newest first', async () => {
    stubServer({ offline: true })
    const a = await open()
    const button = a.get('button')
    await button.trigger('click')
    await button.trigger('click')
    await button.trigger('click')
    await vi.waitFor(() => expect(a.text()).toContain('3 offen'))
    expect(button.attributes('disabled')).toBeUndefined()
    const text = a.text()
    expect(text.indexOf('#3')).toBeLessThan(text.indexOf('#2'))
    expect(text.indexOf('#2')).toBeLessThan(text.indexOf('#1'))
  })

  it('shows the clock line from the sampler, sign and German comma included', async () => {
    stubServer({ clock: true })
    const a = await open()
    await vi.waitFor(() => expect(a.text()).toMatch(/Uhr: [+-]0,\d\d s \(Laufzeit \d+ ms\)/))
  })

  it('says Uhr nicht abgeglichen before any measurement', async () => {
    stubServer({ offline: true })
    const a = await open()
    expect(a.text()).toContain('Uhr nicht abgeglichen')
  })

  it('shows Speicher dauerhaft when the browser grants persistence', async () => {
    stubServer({ offline: true })
    // jsdom does not define isSecureContext; real phones only get persistence on https or localhost.
    vi.stubGlobal('isSecureContext', true)
    Object.defineProperty(navigator, 'storage', { value: { persist: async () => true }, configurable: true })
    const a = await open()
    await vi.waitFor(() => expect(a.text()).toContain('Speicher dauerhaft'))
    expect(a.text()).not.toContain('Speicher nicht dauerhaft')
  })

  it('shows Speicher nicht dauerhaft without the storage API', async () => {
    stubServer({ offline: true })
    const a = await open()
    expect(a.text()).toContain('Speicher nicht dauerhaft')
  })

  it('shows the offline-start and update hints from the pwa state', async () => {
    stubServer({ offline: true })
    const a = await open()
    expect(a.text()).toContain('Offline-Start nicht verfügbar')
    pwaState.offlineReady = true
    pwaState.needRefresh = true
    await flushPromises()
    expect(a.text()).toContain('Offline-Start bereit')
    expect(a.text()).toContain('Neue Version beim nächsten Öffnen')
  })

  it('stops talking to the laptop after unmount', async () => {
    const fetchStub = stubServer({ offline: true })
    const a = await open()
    a.unmount()
    app = undefined
    await flushPromises()
    const calls = fetchStub.mock.calls.length
    window.dispatchEvent(new Event('online'))
    await flushPromises()
    expect(fetchStub.mock.calls.length).toBe(calls)
  })
})
