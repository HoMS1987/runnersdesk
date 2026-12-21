import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App.vue'
import { pwaState } from './pwa'
import { openEventStore } from './timing/eventStore'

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
    vi.restoreAllMocks()
    Reflect.deleteProperty(navigator, 'storage')
  })

  async function open(dbName = uniqueName()) {
    app = mount(App, { props: { dbName } })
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

  // The outbox says nothing while nothing is pending, so the clock measurement must also feed the header.
  it('shows Keine Verbindung within one sampler period after the laptop went away, without a tap', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    try {
      const behaviour: Behaviour = { clock: true }
      stubServer(behaviour)
      const a = await open()
      await tapButton(a)
      await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
      expect(a.text()).toContain('Verbunden')

      behaviour.offline = true
      await vi.advanceTimersByTimeAsync(10_000)
      await vi.waitFor(() => expect(a.text()).toContain('Keine Verbindung'))
    } finally {
      vi.useRealTimers()
    }
  })

  // The backlog counts times the runner tapped; internal clock samples must not inflate it.
  it('counts only taps as offen, not clock samples', async () => {
    stubServer({ clock: true, upload: () => json({ stored: [], rejected: [] }) })
    const a = await open()
    await vi.waitFor(() => expect(a.text()).toContain('Uhr: +'))
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('gespeichert'))
    expect(a.text()).toContain('1 offen')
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

  const uploads = (fetchStub: ReturnType<typeof stubServer>) =>
    fetchStub.mock.calls.filter(([url]) => url === '/api/timing/events').length

  // Spec 6.2: a store that cannot be opened must be visible; waiting forever would hide lost taps.
  it('shows the error on a tap when the database cannot be opened', async () => {
    stubServer({ offline: true })
    vi.spyOn(indexedDB, 'open').mockImplementation(() => {
      throw new Error('storage blocked')
    })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('[role="alert"]').text()).toBe('Zeit konnte nicht gespeichert werden'))
    expect(a.find('li').exists()).toBe(false)
  })

  it('shows the error when writing the tap fails', async () => {
    stubServer({ offline: true })
    const a = await open()
    const original = IDBDatabase.prototype.transaction
    // Only the write of record() (an array of stores in readwrite mode) fails; reads keep working.
    vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (Array.isArray(args[0]) && args[1] === 'readwrite') throw new Error('quota exceeded')
      return original.apply(this, args)
    })
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('[role="alert"]').text()).toBe('Zeit konnte nicht gespeichert werden'))
    expect(a.find('li').exists()).toBe(false)
  })

  // A tap right after the page opened must not be dropped while the database is still opening.
  it('stores a tap that is issued while the store is still opening', async () => {
    stubServer({ offline: true })
    app = mount(App, { props: { dbName: uniqueName() } })
    await tapButton(app)
    await vi.waitFor(() => expect(app!.text()).toContain('#1'))
    expect(app.text()).toContain('1 offen')
  })

  // Events left saved by an earlier session go out at mount, even without a tap and with a failing clock endpoint.
  it('sends events left over from an earlier session without any tap', async () => {
    const name = uniqueName()
    const earlier = await openEventStore(name)
    await earlier.record({ type: 'Tap', timeBase: '00000000-0000-7000-8000-000000000001', monoTs: 1, wallTs: 2, payload: null })
    earlier.close()
    const fetchStub = stubServer()
    const a = await open(name)
    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    expect(uploads(fetchStub)).toBeGreaterThan(0)
  })

  // Spec 6.2: coming back online sends what is open at once instead of waiting for the retry delay.
  it('uploads open events when the browser reports online', async () => {
    const behaviour: Behaviour = { offline: true }
    const fetchStub = stubServer(behaviour)
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('1 offen'))
    behaviour.offline = false
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    expect(uploads(fetchStub)).toBeGreaterThan(0)
  })

  // Spec 6.5: on return to the page checkJump runs first, so the new clock sample belongs to the new time
  // base; then the outbox is triggered.
  it('checks the time base, then measures, then uploads on visibilitychange', async () => {
    const behaviour: Behaviour = { offline: true, clock: true }
    const fetchStub = stubServer(behaviour)
    const name = uniqueName()
    const a = await open(name)
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('1 offen'))

    // The wall clock jumps forward while the monotonic clock does not: checkJump must start a new time base.
    const realNow = Date.now()
    vi.spyOn(Date, 'now').mockReturnValue(realNow + 60_000)
    Object.defineProperty(document, 'visibilityState', { value: 'visible', configurable: true })
    behaviour.offline = false
    document.dispatchEvent(new Event('visibilitychange'))
    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('#'))

    const reader = await openEventStore(name)
    const events = (await reader.list()).reverse()
    reader.close()
    const taps = events.filter((e) => e.type === 'Tap')
    const lastSample = events.filter((e) => e.type === 'ClockSample').at(-1)
    expect(taps[1].timeBase).not.toBe(taps[0].timeBase)
    // Measured after checkJump: the sample carries the new time base, not the old one.
    expect(lastSample?.timeBase).toBe(taps[1].timeBase)
    expect(uploads(fetchStub)).toBeGreaterThan(0)
    Reflect.deleteProperty(document, 'visibilityState')
  })

  it('removes the online and visibilitychange listeners on unmount', async () => {
    stubServer({ offline: true })
    const added = vi.spyOn(document, 'addEventListener')
    const addedWindow = vi.spyOn(window, 'addEventListener')
    const removed = vi.spyOn(document, 'removeEventListener')
    const removedWindow = vi.spyOn(window, 'removeEventListener')
    const a = await open()
    // The listeners are added once the database is open, which takes real I/O time.
    await vi.waitFor(() => expect(added.mock.calls.some(([t]) => t === 'visibilitychange')).toBe(true))
    a.unmount()
    app = undefined
    const handlerOf = (spy: typeof added, type: string) => spy.mock.calls.find(([t]) => t === type)![1]
    expect(removed).toHaveBeenCalledWith('visibilitychange', handlerOf(added, 'visibilitychange'))
    expect(removedWindow).toHaveBeenCalledWith('online', handlerOf(addedWindow, 'online'))
  })
})
