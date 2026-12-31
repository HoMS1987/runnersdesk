import { nextTick } from 'vue'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App.vue'
import { i18n } from './i18n'
import { pwaState } from './pwa'
import { openEventStore } from './timing/eventStore'
import { readAppLink, type JoinOrder } from './timing/appLink'
import { createDeviceLog } from './timing/deviceLog'
import type { EventBackup } from './timing/eventBackup'
import type { TimingEventDto } from './timing/contract'
import type { LocalAccessPermission } from './timing/localNetworkPlugin'
import type { NetworkBinding } from './timing/networkBinding'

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
  /** What the server calls the phone; it says so on joining and with every upload. */
  device?: { number: number; name: string | null }
  /** False: the phone has no access until it joins with {@link joinCode}. */
  access?: boolean
  /** True: the server has the Android app to install. */
  androidApp?: boolean
  /** Key the server gives the Android app; from then on it only answers requests that carry it. */
  appKey?: string
}

/** The code the fake server accepts. */
const joinCode = 'K7QF2M9XPT'

/** Fake server. Without `clock` the clock endpoint fails, so only taps get a seq (tap #1 is seq 1). */
function stubServer(b: Behaviour = {}) {
  const fetchStub = vi.fn(async (url: unknown, init?: RequestInit) => {
    if (b.offline) throw new TypeError('Failed to fetch')
    if (String(url) === '/api/android-app' && init?.method === 'HEAD') return new Response(null, { status: b.androidApp ? 200 : 404 })
    if (String(url).endsWith('/api/timing/join')) {
      const { code, keyInBody } = JSON.parse(init!.body as string) as { code: string; keyInBody: boolean }
      const right = code === joinCode
      if (right) b.access = true
      return json({ key: keyInBody ? b.appKey : null, device: b.device }, right ? 200 : 403)
    }
    if (b.appKey && new Headers(init?.headers).get('Authorization') !== `Bearer ${b.appKey}`) return new Response(null, { status: 401 })
    if (b.access === false) return new Response(null, { status: 401 })
    // Ends with, because the Android app puts the server address in front of the path.
    if (String(url).endsWith('/api/clock')) {
      if (!b.clock) throw new TypeError('no clock')
      const { t0 } = JSON.parse(init!.body as string) as { t0: number }
      // Server clock 30 ms ahead of the phone, no processing time.
      return json({ t0, t1: t0 + 30, t2: t0 + 30 })
    }
    if (String(url).endsWith('/api/timing/log')) return new Response(null, { status: 204 })
    const ids = (JSON.parse(init!.body as string) as { events: { id: string }[] }).events.map((e) => e.id)
    return b.upload ? b.upload(ids) : json({ stored: ids, rejected: [], device: b.device })
  })
  vi.stubGlobal('fetch', fetchStub)
  return fetchStub
}

/** Minimal in-memory localStorage. */
function memoryStorage(): Pick<Storage, 'getItem' | 'setItem' | 'removeItem'> {
  const items = new Map<string, string>()
  return {
    getItem: (key) => items.get(key) ?? null,
    setItem: (key, value) => void items.set(key, value),
    removeItem: (key) => void items.delete(key),
  }
}

describe('App', () => {
  let app: VueWrapper | undefined

  beforeEach(() => {
    sessionStorage.clear()
    pwaState.offlineReady = false
    pwaState.needRefresh = false
  })

  afterEach(() => {
    app?.unmount()
    app = undefined
    vi.unstubAllGlobals()
    vi.restoreAllMocks()
    Reflect.deleteProperty(navigator, 'storage')
    Reflect.deleteProperty(navigator, 'wakeLock')
    history.replaceState(null, '', '/')
  })

  async function open(dbName = uniqueName()) {
    app = mount(App, { props: { dbName } })
    await flushPromises()
    return app
  }

  async function tapButton(a: VueWrapper) {
    await a.get('button.tap').trigger('click')
  }

  // Phones report no click if the finger slips a little (hand test of 2026-12-29), so the time is taken when it comes down.
  it('takes the time when the finger comes down, and once if a click follows', async () => {
    stubServer()
    const a = await open()
    const button = a.get('button.tap')

    await button.trigger('pointerdown', { button: 0 })
    await vi.waitFor(() => expect(a.text()).toContain('#1'))
    await button.trigger('pointerup', { button: 0 })
    await button.trigger('click', { detail: 1 })
    await button.trigger('pointerdown', { button: 0 })
    await vi.waitFor(() => expect(a.text()).toContain('#2'))

    expect(a.text()).not.toContain('#3')
  })

  it('takes one time for a long press, whose click comes late', async () => {
    stubServer()
    const a = await open()
    const button = a.get('button.tap')
    const now = vi.spyOn(performance, 'now')
    const start = performance.now()

    await button.trigger('pointerdown', { button: 0 })
    await vi.waitFor(() => expect(a.text()).toContain('#1'))
    now.mockReturnValue(start + 5000)
    await button.trigger('pointerup', { button: 0 })
    await button.trigger('click', { detail: 1 })
    now.mockRestore()
    await button.trigger('click', { detail: 0 })

    await vi.waitFor(() => expect(a.text()).toContain('#2'))
    expect(a.text()).not.toContain('#3')
  })

  it('takes the time with the keyboard as well, right after a finger too', async () => {
    stubServer()
    const a = await open()
    const button = a.get('button.tap')

    await button.trigger('pointerdown', { button: 0 })
    await button.trigger('click', { detail: 0 })

    await vi.waitFor(() => expect(a.text()).toContain('#2'))
  })

  // A screen reader can report a click like that of a finger, but without one before it.
  it('takes the time from a click no finger came before', async () => {
    stubServer()
    const a = await open()

    await a.get('button.tap').trigger('click', { detail: 1 })

    await vi.waitFor(() => expect(a.text()).toContain('#1'))
  })

  it('takes no time with the right button of a mouse', async () => {
    stubServer()
    const a = await open()

    await a.get('button.tap').trigger('pointerdown', { button: 2 })
    await a.get('button.tap').trigger('pointerdown', { button: 0 })

    await vi.waitFor(() => expect(a.text()).toContain('#1'))
    expect(a.text()).not.toContain('#2')
  })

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

  it('speaks English when the language is English, down to times and numbers', async () => {
    stubServer({ clock: true })
    i18n.global.locale.value = 'en'
    try {
      const a = await open()
      await tapButton(a)
      await vi.waitFor(() => expect(a.get('li').text()).toMatch(/^#\d+ \d\d:\d\d:\d\d\.\d sent$/))
      expect(a.get('button.tap').text()).toBe('Time')
      expect(a.text()).toContain('Connected · 0 waiting')
      expect(a.text()).toMatch(/Clock: [+-]\d+\.\d\d s/)
      expect(a.text()).not.toMatch(/[äöüß]/)
    } finally {
      i18n.global.locale.value = 'de'
    }
  })

  // ADR 0018: the laptop was updated while the page was open. Below the button, which must not move under a finger.
  it('says how to go on when the page does not fit the server, and keeps taking times', async () => {
    let version = 2
    stubServer({ upload: (ids) => (version === 2 ? json({ protocol: 2 }, 409) : json({ stored: ids, rejected: [], protocol: 1 })) })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.find('.outdated').exists()).toBe(true))

    expect(a.get('.outdated').text()).toContain('Lade sie neu')
    expect(a.get('.outdated').text()).toContain('Du kannst weiter Zeiten nehmen')
    // The number is read from the store and can come a moment after the version.
    await vi.waitFor(() => expect(a.get('.connection').text()).toBe('Version passt nicht · 1 offen'))
    const parts = a.findAll('button.tap, .outdated').map((e) => e.classes()[0])
    expect(parts).toEqual(['tap', 'hint'])
    await tapButton(a)
    await vi.waitFor(() => expect(a.findAll('li').map((li) => li.text().split(' ').at(-1))).toEqual(['gespeichert', 'gespeichert']))

    version = 1
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(a.findAll('li').map((li) => li.text().split(' ').at(-1))).toEqual(['übertragen', 'übertragen']))
    expect(a.find('.outdated').exists()).toBe(false)
    expect(a.get('.connection').text()).toBe('Verbunden · 0 offen')
  })

  // Loading the page again would lose a time that is not even stored.
  it('does not ask to load the page again while a time is not stored', async () => {
    stubServer({ upload: () => json({ protocol: 2 }, 409) })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.find('.outdated').exists()).toBe(true))
    vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(() => {
      throw new DOMException('full', 'QuotaExceededError')
    })
    await tapButton(a)
    await vi.waitFor(() => expect(a.find('.unsaved').exists()).toBe(true))
    expect(a.find('.outdated').exists()).toBe(false)
  })

  // Anti-goal: never claim "übertragen" before the server stored it.
  it('shows gespeichert and 1 offen while the server is unreachable', async () => {
    stubServer({ offline: true })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('1 offen'))
    expect(a.text()).toContain('Keine Verbindung')
    expect(a.text()).toContain('gespeichert')
    expect(a.text()).not.toContain('übertragen')
  })

  // The way through the QR code: the page opens with the code, joins on its own and removes it from the address.
  it('joins with the code from the address and removes it there', async () => {
    const behaviour: Behaviour = { access: false, clock: true }
    const fetch = stubServer(behaviour)
    history.replaceState(null, '', `/t/?x=1#c=${joinCode}`)
    const a = await open()
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Verbunden'))
    expect(window.location.pathname + window.location.search + window.location.hash).toBe('/t/?x=1')
    expect(fetch.mock.calls.filter(([url]) => String(url).endsWith('/join'))).toHaveLength(1)
    expect(a.find('form.join').exists()).toBe(false)
  })

  it('keeps times without access, asks for the QR code and sends them after the code was typed', async () => {
    const behaviour: Behaviour = { access: false }
    stubServer(behaviour)
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('.connection').text()).toBe('Kein Zugang, bitte den QR-Code am Laptop scannen · 1 offen'))
    expect(a.get('li').text()).toContain('gespeichert')

    await a.get('#join-code').setValue('FALSCH')
    await a.get('form.join').trigger('submit')
    await vi.waitFor(() => expect(a.get('form.join [role="alert"]').text()).toContain('Dieser Code gilt nicht'))
    expect(a.get('.connection').text()).toContain('Kein Zugang')

    await a.get('#join-code').setValue(joinCode)
    await a.get('form.join').trigger('submit')
    // Faster than the next regular attempt, which would come after a second at the earliest.
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'), 900)
    expect(a.get('.connection').text()).toBe('Verbunden · 0 offen')
    expect(a.find('form.join').exists()).toBe(false)
    expect(await logOf(a)).toMatch(/access\.state missing[\s\S]*access\.state wrongCode[\s\S]*access\.state ok/)
  })

  /** Pretends to be this browser until the end of the test. */
  function browser(userAgent: string) {
    vi.spyOn(navigator, 'userAgent', 'get').mockReturnValue(userAgent)
  }
  const android = 'Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Mobile Safari/537.36'

  /** What the button hands to the app; undefined without a button. */
  function handedOver(a: VueWrapper): JoinOrder | null | undefined {
    const link = a.find('a.open-app')
    if (!link.exists()) return undefined
    // Android turns the intent address into one with the scheme named in it.
    return readAppLink(link.attributes('href')!.replace(/^intent:/, 'com.runnersdesk:').replace(/#Intent;.*$/, ''))
  }

  it('offers the app on Android after the code and hands over server, code and its own id', async () => {
    browser(android)
    const behaviour: Behaviour = { access: false }
    const fetch = stubServer(behaviour)
    const a = await open()
    await vi.waitFor(() => expect(a.find('form.join').exists()).toBe(true))
    expect(handedOver(a)).toBeUndefined()

    window.location.hash = `#c=${joinCode}`
    await vi.waitFor(() => expect(handedOver(a)).toBeDefined())
    const join = fetch.mock.calls.find(([url]) => String(url).endsWith('/join'))!
    const { deviceId } = JSON.parse(join[1]!.body as string) as { deviceId: string }
    await vi.waitFor(() => expect(handedOver(a)).toEqual({ server: window.location.origin, code: joinCode, sameDeviceAs: deviceId }))

    // A time that waits here can only go out from here, so the helper should not leave yet.
    behaviour.offline = true
    await tapButton(a)
    await vi.waitFor(() => expect(handedOver(a)).toBeUndefined())
    expect(a.text()).toContain('Hier sind noch nicht alle Zeiten übertragen')
  })

  // Such a time exists only in the memory of this page, which Android may close as soon as the helper leaves.
  it('does not offer the app while a time could not even be stored', async () => {
    browser(android)
    stubServer({ access: false })
    const a = await open()
    window.location.hash = `#c=${joinCode}`
    await vi.waitFor(() => expect(handedOver(a)).toBeDefined())
    const original = IDBDatabase.prototype.transaction
    vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (Array.isArray(args[0]) && args[1] === 'readwrite') throw new Error('quota exceeded')
      return original.apply(this, args)
    })

    await tapButton(a)

    await vi.waitFor(() => expect(a.find('.unsaved').exists()).toBe(true))
    expect(handedOver(a)).toBeUndefined()
    expect(a.text()).toContain('Hier sind noch nicht alle Zeiten übertragen')
  })

  it('does not offer the app elsewhere or with a wrong code', async () => {
    browser('Mozilla/5.0 (iPhone; CPU iPhone OS 26_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Mobile/15E148 Safari/604.1')
    stubServer({ access: false })
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    const a = await open()
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('0 offen'))
    await vi.waitFor(() => expect(window.location.hash).toBe(''))
    expect(handedOver(a)).toBeUndefined()

    browser(android)
    window.location.hash = '#c=FALSCH'
    await vi.waitFor(() => expect(a.find('form.join [role="alert"]').exists()).toBe(true))
    expect(handedOver(a)).toBeUndefined()
  })

  it('says that the app is missing when the browser comes back without it', async () => {
    browser(android)
    stubServer({ access: false, clock: true })
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    const a = await open()
    await vi.waitFor(() => expect(handedOver(a)).toBeDefined())

    window.location.hash = '#app-missing'
    await vi.waitFor(() => expect(a.text()).toContain('Die App ist auf diesem Gerät nicht installiert'))
    expect(handedOver(a)).toBeUndefined()
    expect(window.location.hash).toBe('')
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Verbunden'))

    // Installed in the meantime and scanned again.
    window.location.hash = `#c=${joinCode}`
    await vi.waitFor(() => expect(handedOver(a)).toBeDefined())
  })

  /** The choice between browser and app, if it is open. */
  function choice(a: VueWrapper) {
    const dialog = a.find('dialog.choice')
    return dialog.exists() && (dialog.element as HTMLDialogElement).open ? dialog : null
  }

  /** Lets time pass for the page without waiting for it. */
  function letPass(ms: number) {
    const now = performance.now.bind(performance)
    vi.spyOn(performance, 'now').mockImplementation(() => now() + ms)
  }

  it('lets an Android phone choose after scanning, and is ready behind the choice', async () => {
    browser(android)
    stubServer({ access: false, clock: true, androidApp: true })
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    const a = await open()

    expect(choice(a)!.get('h2').text()).toBe('Wie möchtest du die Zeiten nehmen?')
    await vi.waitFor(() => expect(choice(a)!.findAll('button, a').map((b) => b.text())).toEqual(['Im Browser starten', 'App installieren', 'In der App öffnen']))
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Verbunden'))
    await choice(a)!.get('.in-browser').trigger('click')

    expect(choice(a)).toBeNull()
    // Only the one in the hint below the button is left, none in the closed dialog.
    await vi.waitFor(() => expect(a.findAll('a.open-app')).toHaveLength(1))
    // The second tap of a double tap lands on the big button below, but nobody has finished.
    await tapButton(a)
    await flushPromises()
    expect(a.findAll('li')).toHaveLength(0)
    letPass(1000)
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    expect(a.findAll('li')).toHaveLength(1)
  })

  // With a connection every time goes out at once, so none is waiting in the middle of a race either.
  it('counts a tap right after the steps were closed once times have been taken', async () => {
    browser(android)
    stubServer({ access: false, androidApp: true })
    const a = await open()
    window.location.hash = `#c=${joinCode}`
    await vi.waitFor(() => expect(a.find('.install-app').exists()).toBe(true))
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    await vi.waitFor(() => expect(a.find('.install-app').exists()).toBe(true))

    await a.get('.install-app').trigger('click')
    await choice(a)!.get('.in-browser').trigger('click')
    await tapButton(a)

    await vi.waitFor(() => expect(a.findAll('li')).toHaveLength(2))
  })

  // A new tab knows nothing of the old one, but the times are on the phone.
  it('counts a tap right after the choice when the code is scanned again during a race', async () => {
    browser(android)
    stubServer({ access: false, androidApp: true })
    const dbName = uniqueName()
    let a = await open(dbName)
    await tapButton(a)
    await vi.waitFor(() => expect(a.findAll('li')).toHaveLength(1))
    a.unmount()
    sessionStorage.clear()

    history.replaceState(null, '', `/t/#c=${joinCode}`)
    a = await open(dbName)
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    await choice(a)!.get('.in-browser').trigger('click')
    await tapButton(a)

    await vi.waitFor(() => expect(a.findAll('li')).toHaveLength(2))
  })

  // An app that has just been installed knows neither the server nor the code, so the way leads back over this page.
  it('explains how to install the app and opens it from there', async () => {
    browser(android)
    stubServer({ access: false, androidApp: true })
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    const a = await open()
    await vi.waitFor(() => expect(choice(a)!.find('.install').exists()).toBe(true))
    await vi.waitFor(() => expect(handedOver(a)).toBeDefined())
    await choice(a)!.get('.install').trigger('click')

    const [download, openApp] = choice(a)!.findAll('a')
    expect(download!.attributes()).toMatchObject({ href: '/api/android-app', download: '' })
    expect(openApp!.text()).toBe('In der App öffnen')
    expect(handedOver(a)).toMatchObject({ server: window.location.origin, code: joinCode })
  })

  it('shows how to install the app when the button found none', async () => {
    browser(android)
    stubServer({ access: false, androidApp: true })
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    const a = await open()
    await vi.waitFor(() => expect(choice(a)!.find('.install').exists()).toBe(true))
    await vi.waitFor(() => expect(handedOver(a)).toBeDefined())
    await choice(a)!.get('.in-browser').trigger('click')

    window.location.hash = '#app-missing'

    await vi.waitFor(() => expect(choice(a)?.get('h2').text()).toBe('App installieren'))
    expect(choice(a)!.get('[role="status"]').text()).toContain('nicht installiert')
    // After installing, the same button has to work.
    expect(handedOver(a)).toMatchObject({ code: joinCode })
  })

  // Nobody may lose the big button in the middle of a race.
  it('does not lay the choice above a page that is in use', async () => {
    browser(android)
    const behaviour: Behaviour = { androidApp: true }
    stubServer(behaviour)
    const dbName = uniqueName()
    let a = await open(dbName)
    window.location.hash = `#c=${joinCode}`
    await vi.waitFor(() => expect(a.find('.install-app').exists()).toBe(true))
    expect(choice(a)).toBeNull()

    // Loaded again without a connection, with the code still in the address and a time that waits.
    behaviour.offline = true
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('Hier sind noch nicht alle Zeiten übertragen'))
    window.location.hash = '#app-missing'
    await vi.waitFor(() => expect(window.location.hash).toBe(''))
    expect(choice(a)).toBeNull()
    a.unmount()
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    app = mount(App, { props: { dbName } })
    a = app
    await nextTick()
    // Not even until the database is open: a tap on the choice instead of the button would be a lost time.
    expect(choice(a)).toBeNull()
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('1 offen'))
    expect(choice(a)).toBeNull()

    // Back from a missing app, after Android had closed the page.
    a.unmount()
    behaviour.offline = false
    history.replaceState(null, '', '/t/#app-missing')
    a = await open(dbName)
    await vi.waitFor(() => expect(a.find('.install-app').exists()).toBe(true))
    expect(choice(a)).toBeNull()
    behaviour.offline = true
    letPass(1000)
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('1 offen'))

    // The code opens a new tab, which cannot know that before the database is open.
    a.unmount()
    sessionStorage.clear()
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    a = await open(dbName)
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('1 offen'))
    expect(choice(a)).toBeNull()
    // Here somebody is taking times, so the next tap counts at once.
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('2 offen'))
  })

  // Android closes pages in the background while the helper installs the app, and loads them again on the way back.
  it('still opens the app after the page was loaded again', async () => {
    browser(android)
    stubServer({ access: false, androidApp: true })
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    const dbName = uniqueName()
    let a = await open(dbName)
    await vi.waitFor(() => expect(window.location.hash).toBe(''))
    a.unmount()

    a = await open(dbName)

    await vi.waitFor(() => expect(handedOver(a)).toMatchObject({ code: joinCode }))
    await vi.waitFor(() => expect(a.find('.install-app').exists()).toBe(true))
    expect(choice(a)).toBeNull()
  })

  it('offers to install the app when the browser comes back to a new page', async () => {
    browser(android)
    stubServer({ androidApp: true })
    history.replaceState(null, '', '/t/#app-missing')
    const a = await open()

    await vi.waitFor(() => expect(choice(a)!.get('[role="status"]').text()).toContain('nicht installiert'))
    await vi.waitFor(() => expect(choice(a)!.find('.install').exists()).toBe(true))
    await choice(a)!.get('.install').trigger('click')
    // This page does not know the code.
    expect(choice(a)!.text()).toContain('Scanne danach den QR-Code noch einmal')
  })

  it('says on a new page that the app is missing before the server has answered', async () => {
    browser(android)
    stubServer({ offline: true })
    history.replaceState(null, '', '/t/#app-missing')
    const a = await open()

    await vi.waitFor(() => expect(choice(a)!.get('[role="status"]').text()).toContain('nicht installiert'))
    expect(choice(a)!.findAll('button, a').map((b) => b.text())).toEqual(['Im Browser starten'])
  })

  it('no longer says that the app is missing once it was downloaded', async () => {
    browser(android)
    stubServer({ access: false, androidApp: true })
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    const a = await open()
    await vi.waitFor(() => expect(choice(a)!.find('.install').exists()).toBe(true))
    await vi.waitFor(() => expect(handedOver(a)).toBeDefined())
    window.location.hash = '#app-missing'
    await vi.waitFor(() => expect(choice(a)!.text()).toContain('nicht installiert'))

    // jsdom does not download.
    choice(a)!.get('.download').element.addEventListener('click', (e) => e.preventDefault())
    await choice(a)!.get('.download').trigger('click')

    expect(a.text()).not.toContain('nicht installiert')
    await choice(a)!.get('.in-browser').trigger('click')
    expect(handedOver(a)).toMatchObject({ code: joinCode })
  })

  it('still offers to install the app when the code is scanned again without a connection', async () => {
    browser(android)
    const behaviour: Behaviour = { androidApp: true }
    stubServer(behaviour)
    const a = await open()
    window.location.hash = `#c=${joinCode}`
    await vi.waitFor(() => expect(a.find('.install-app').exists()).toBe(true))

    behaviour.offline = true
    window.location.hash = `#c=${joinCode}`
    await flushPromises()
    expect(a.find('.install-app').exists()).toBe(true)
  })

  it('gives way to the form when the code is wrong', async () => {
    browser(android)
    stubServer({ access: false, androidApp: true })
    history.replaceState(null, '', '/t/#c=FALSCH')
    const a = await open()
    await vi.waitFor(() => expect(a.find('form.join [role="alert"]').exists()).toBe(true))
    expect(choice(a)).toBeNull()
    // A finger that was on its way to the choice hits the big button now.
    await tapButton(a)
    await flushPromises()
    expect(a.findAll('li')).toHaveLength(0)
    // Nor does the button for the app come back with it after a reload.
    expect(sessionStorage).toHaveLength(0)
  })

  it.each([
    ['iPhone', 'Mozilla/5.0 (iPhone; CPU iPhone OS 26_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Mobile/15E148 Safari/604.1', true],
    ['Android without an app on the server', android, false],
  ])('offers nothing to install: %s', async (_, userAgent, androidApp) => {
    browser(userAgent)
    const fetch = stubServer({ access: false, clock: true, androidApp })
    history.replaceState(null, '', `/t/#c=${joinCode}`)
    const a = await open()
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Verbunden'))

    expect(a.find('.install, .install-app').exists()).toBe(false)
    expect(choice(a) !== null).toBe(!androidApp)
    expect(fetch.mock.calls.some(([url]) => url === '/api/android-app')).toBe(!androidApp)
  })

  // The helper reads it out, so it has to be the same as on the laptop, also without a connection after a restart.
  it('shows what the laptop calls this phone, follows a new name and remembers it', async () => {
    const behaviour: Behaviour = { access: false, device: { number: 2, name: null } }
    stubServer(behaviour)
    vi.stubGlobal('localStorage', memoryStorage())
    const dbName = uniqueName()
    let a = await open(dbName)
    expect(a.find('.device').exists()).toBe(false)
    window.location.hash = `#c=${joinCode}`
    await vi.waitFor(() => expect(a.get('.device').text()).toBe('Gerät 2'))

    behaviour.device = { number: 2, name: 'Ziel links' }
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('.device').text()).toBe('Ziel links'))

    a.unmount()
    behaviour.offline = true
    a = await open(dbName)
    expect(a.get('.device').text()).toBe('Ziel links')
  })

  it('joins when the QR code opens the page that is already open', async () => {
    const behaviour: Behaviour = { access: false }
    stubServer(behaviour)
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Kein Zugang'))
    window.location.hash = `#c=${joinCode}`
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
  })

  // The laptops of two clubs can have the same address, so the page and its times are the same as before.
  it('asks before a waiting time goes to another laptop with the same address', async () => {
    browser(android)
    const behaviour: Behaviour = { upload: (ids) => json({ stored: ids, rejected: [], server: { id: 'laptop', restore: 'r1' } }) }
    const fetchStub = stubServer(behaviour)
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    behaviour.access = false
    behaviour.upload = (ids) => json({ stored: ids, rejected: [], server: { id: 'other', restore: 'x1' } })
    await tapButton(a)
    await vi.waitFor(() => expect(a.find('form.join').exists()).toBe(true))
    fetchStub.mockClear()

    await a.get('#join-code').setValue(joinCode)
    await a.get('form.join').trigger('submit')
    await vi.waitFor(() => expect(a.find('aside.held').exists()).toBe(true))
    const uploads = fetchStub.mock.calls.filter(([url]) => String(url).endsWith('/api/timing/events'))
    expect(uploads.map(([, init]) => (JSON.parse(init!.body as string) as { events: unknown[] }).events)).toEqual([[]])

    // The app has a storage of its own, so the question has to be answered here first.
    expect(handedOver(a)).toBeUndefined()
    expect(a.text()).toContain('Hier sind noch nicht alle Zeiten übertragen')
    await a.get('button.keep-held').trigger('click')
    await vi.waitFor(() => expect(handedOver(a)).toBeDefined())
    expect(a.get('.kept').text()).toBe('1 Zeit wartet auf einen anderen Laptop')
  })

  it('does not mistake a missing connection for missing access', async () => {
    stubServer({ offline: true, access: false })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('.connection').text()).toBe('Keine Verbindung · 1 offen'))
    expect(a.find('form.join').exists()).toBe(false)
  })

  /** Opens the log on the page and returns its text. */
  async function logOf(a: VueWrapper): Promise<string> {
    await a.get('button.open-log').trigger('click')
    await vi.waitFor(() => expect(a.get('dialog.log').attributes('open')).toBeDefined())
    const text = (a.get('.log textarea').element as HTMLTextAreaElement).value
    await a.get('button.close-log').trigger('click')
    return text
  }

  it('logs start, connection, clock and uploaded times', async () => {
    stubServer({ clock: true })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    const text = await logOf(a)
    expect(text).toMatch(/app\.started \d+\.\d+\.\d+\S*, browser, /)
    expect(text).toContain('connection.ok')
    expect(text).toMatch(/clock\.synced offset \d+ ms/)
    expect(text).toMatch(/upload\.done #\d+/)
  })

  it('logs a lost connection once, with the reason, and when it is back', async () => {
    const behaviour: Behaviour = { offline: true, clock: true }
    stubServer(behaviour)
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('1 offen'))
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(async () => expect(await logOf(a)).toContain('upload.failed Failed to fetch'))
    expect(await logOf(a)).toContain('connection.lost')
    behaviour.offline = false
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    const codes = (await logOf(a)).split('\n').map((line) => line.split(' ')[1]).filter((c) => c.startsWith('connection.'))
    expect(codes).toEqual(['connection.lost', 'connection.ok'])
  })

  // Without the count, nobody can tell from the log whether the phone kept trying or gave up.
  it('counts every failed upload in the log', async () => {
    stubServer({ offline: true, clock: true })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(async () => expect(await logOf(a)).toContain('upload.failed Failed to fetch'))
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(async () => expect(await logOf(a)).toMatch(/upload\.failed Failed to fetch \(\d+x until /))
  })

  it('logs why the server refused a time', async () => {
    stubServer({ upload: (ids) => json({ stored: [], rejected: ids.map((id) => ({ id, reason: 'conflict' })) }) })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('abgelehnt'))
    expect(await logOf(a)).toContain('upload.rejected Tap #1: conflict')
  })

  it('logs errors nobody caught, without the host name of a server', async () => {
    stubServer()
    const a = await open()
    window.dispatchEvent(new ErrorEvent('error', { error: new Error(`broken at ${window.location.hostname}`) }))
    expect(await logOf(a)).toContain('app.error Error: broken at server')
  })

  // Times first (design 6.13): the log waits until the server has every time.
  it('sends the log only after the last time has arrived', async () => {
    const realTimeout = globalThis.setTimeout
    /** Lets 35 s pass in small steps; the database needs real time between them. */
    const passHalfMinute = async () => {
      for (let i = 0; i < 14; i++) {
        await vi.advanceTimersByTimeAsync(2500)
        await new Promise((resolve) => realTimeout(resolve, 10))
      }
    }
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    try {
      const behaviour: Behaviour = { clock: true, upload: () => json({ stored: [], rejected: [] }) }
      const fetchStub = stubServer(behaviour)
      const logCalls = () => fetchStub.mock.calls.filter(([url]) => String(url).endsWith('/api/timing/log'))
      const a = await open()
      await tapButton(a)
      await vi.waitFor(() => expect(a.text()).toContain('Verbunden · 1 offen'))
      await passHalfMinute()
      expect(a.text()).toContain('Verbunden · 1 offen')
      expect(logCalls()).toHaveLength(0)

      behaviour.upload = undefined
      await passHalfMinute()
      expect(a.text()).toContain('0 offen')
      await passHalfMinute()
      expect(logCalls().length).toBeGreaterThan(0)
      const body = JSON.parse(logCalls()[0][1]!.body as string) as { deviceId: string; entries: { code: string }[] }
      expect(body.deviceId).toMatch(/^[0-9a-f-]{36}$/)
      expect(body.entries.map((e) => e.code)).toContain('app.started')
    } finally {
      vi.useRealTimers()
    }
  })

  // The log must never delay or prevent a time (design 6.13).
  it('stores times although the log never answers', async () => {
    stubServer()
    const log = createDeviceLog({ open: () => new Promise(() => {}) })
    app = mount(App, { props: { dbName: uniqueName(), log } })
    await flushPromises()
    await tapButton(app)
    await vi.waitFor(() => expect(app!.text()).toContain('übertragen'))
  })

  it('copies the log, and says so when that is not possible', async () => {
    stubServer()
    const a = await open()
    await a.get('button.open-log').trigger('click')
    await vi.waitFor(() => expect(a.get('dialog.log').attributes('open')).toBeDefined())
    await a.get('button.copy-log').trigger('click')
    await vi.waitFor(() => expect(a.get('.log [role="status"]').text()).toContain('Kopieren geht hier nicht'))
    const writeText = vi.fn(() => Promise.resolve())
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
    try {
      await a.get('button.copy-log').trigger('click')
      await vi.waitFor(() => expect(a.get('.log [role="status"]').text()).toBe('Kopiert'))
      expect(writeText).toHaveBeenCalledWith(expect.stringContaining('app.started'))
    } finally {
      Reflect.deleteProperty(navigator, 'clipboard')
    }
  })

  // The outbox says nothing while nothing is pending, so the clock measurement must also feed the header.
  it('shows Keine Verbindung within one sampler period after the server went away, without a tap', async () => {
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

  // The dialog lies above the page. What was tapped before must go out meanwhile, not only after closing.
  it('keeps sending while the dialog about the program is open', async () => {
    const behaviour: Behaviour = { offline: true }
    stubServer(behaviour)
    const a = await open()
    expect(a.get('dialog.about').attributes('open')).toBeUndefined()
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('li').text()).toContain('gespeichert'))

    await a.get('header button[aria-label="Menü"]').trigger('click')
    expect(a.get('dialog.menu').attributes('open')).toBeDefined()
    await a.get('button.open-about').trigger('click')
    // One dialog at a time, or closing the second one would leave the first in the way of the button for the times.
    expect(a.get('dialog.menu').attributes('open')).toBeUndefined()
    expect(a.get('dialog.about').attributes('open')).toBeDefined()
    behaviour.offline = false
    window.dispatchEvent(new Event('online'))

    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    expect(a.get('dialog.about').attributes('open')).toBeDefined()
  })

  // Somebody who does not see the button light up has no other way to know that the time counted (A-119).
  it('tells screen readers about each stored time', async () => {
    stubServer()
    const a = await open()
    const status = a.get('main > .hidden[role="status"]')
    expect(status.text()).toBe('')
    await tapButton(a)
    await vi.waitFor(() => expect(status.text()).toMatch(/^Zeit \d\d:\d\d:\d\d,\d gespeichert$/))
  })

  it('says nothing about a time that could not be stored', async () => {
    stubServer({ offline: true })
    vi.spyOn(indexedDB, 'open').mockImplementation(() => {
      throw new Error('storage blocked')
    })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.find('.unsaved').exists()).toBe(true))
    expect(a.get('main > .hidden[role="status"]').text()).toBe('')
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

  it('reports events the server rejected', async () => {
    stubServer({ upload: (ids) => json({ stored: [], rejected: ids.map((id) => ({ id, reason: 'invalid' })) }) })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('1 Zeit vom Server abgelehnt'))
    expect(a.text()).toContain('abgelehnt')
  })

  // Repeated fast taps must all be stored: the button is never disabled.
  it('stores every one of several fast taps, newest first', async () => {
    stubServer({ offline: true })
    const a = await open()
    const button = a.get('button.tap')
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

  // Spike 2026-12-22: over HTTPS the browser can keep the screen on, but the page never asked for it.
  it('says that the screen stays on once the browser holds it', async () => {
    stubServer({ offline: true })
    const sentinel = { release: async () => {}, addEventListener: () => {} }
    Object.defineProperty(navigator, 'wakeLock', { value: { request: async () => sentinel }, configurable: true })
    const a = await open()
    expect(a.text()).toContain('Bildschirm bleibt an')
    expect(a.text()).not.toContain('automatische Sperre')
  })

  it('asks for a tap when the browser refuses the screen lock before one', async () => {
    stubServer({ offline: true })
    const request = async () => { throw new DOMException('refused', 'NotAllowedError') }
    Object.defineProperty(navigator, 'wakeLock', { value: { request }, configurable: true })
    const a = await open()
    expect(a.text()).toContain('Tippen, damit der Bildschirm an bleibt')
  })

  // Plain HTTP: only the phone's own setting helps.
  it('points to the phone setting where the browser cannot keep the screen on', async () => {
    stubServer({ offline: true })
    const a = await open()
    expect(a.text()).toContain('Bildschirm kann ausgehen')
    expect(a.text()).toContain('automatische Sperre')
    expect(a.text()).not.toContain('Bildschirm bleibt an')
  })

  it('shows the offline-start and update hints from the pwa state', async () => {
    stubServer({ offline: true })
    const a = await open()
    expect(a.text()).toContain('Offline-Start nicht verfügbar')
    // Over plain HTTP the page cannot be opened again until the server is back.
    expect(a.text()).toContain('nicht schließen oder neu laden')
    pwaState.offlineReady = true
    pwaState.needRefresh = true
    await flushPromises()
    expect(a.text()).not.toContain('nicht schließen oder neu laden')
    expect(a.text()).toContain('Offline-Start bereit')
    expect(a.text()).toContain('Neue Version beim nächsten Öffnen')
  })

  // There the page is ready a moment later. A long text that then gets short would move the button under a finger.
  it('keeps the offline line short where the page will be able to start offline', async () => {
    Object.defineProperty(navigator, 'serviceWorker', { value: {}, configurable: true })
    try {
      stubServer({ offline: true })
      const a = await open()
      expect(a.text()).toContain('Offline-Start noch nicht bereit')
      expect(a.text()).not.toContain('nicht schließen oder neu laden')
    } finally {
      Reflect.deleteProperty(navigator, 'serviceWorker')
    }
  })

  it('stops talking to the server after unmount', async () => {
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

  // Hand test 2026-12-21: one tap did not register and nobody noticed. Saved taps now vibrate and light up the button.
  it('confirms a saved tap by vibration and a flash of the button', async () => {
    stubServer({ offline: true })
    const feedback = { saved: vi.fn(), failed: vi.fn() }
    app = mount(App, { props: { dbName: uniqueName(), feedback } })
    await flushPromises()
    await tapButton(app)

    await vi.waitFor(() => expect(feedback.saved).toHaveBeenCalledOnce())
    expect(app.get('button.tap').classes()).toContain('saved')
    expect(feedback.failed).not.toHaveBeenCalled()
  })

  it('signals a tap that could not be saved differently', async () => {
    stubServer({ offline: true })
    vi.spyOn(indexedDB, 'open').mockImplementation(() => {
      throw new Error('storage blocked')
    })
    const feedback = { saved: vi.fn(), failed: vi.fn() }
    app = mount(App, { props: { dbName: uniqueName(), feedback } })
    await flushPromises()
    await tapButton(app)

    await vi.waitFor(() => expect(feedback.failed).toHaveBeenCalledOnce())
    expect(feedback.saved).not.toHaveBeenCalled()
    expect(app.get('button.tap').classes()).not.toContain('saved')
  })

  // Spec 6.2: a store that cannot be opened must be visible; waiting forever would hide lost taps.
  it('shows the error on a tap when the database cannot be opened', async () => {
    stubServer({ offline: true })
    vi.spyOn(indexedDB, 'open').mockImplementation(() => {
      throw new Error('storage blocked')
    })
    const a = await open()
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('.unsaved').text()).toMatch(/^1 Zeit noch nicht gespeichert: \d\d:\d\d:\d\d,\d\. /))
    expect(a.find('li').exists()).toBe(false)
  })

  // The phone may be out of space for a moment only. The tap comes in with the time it was made at.
  it('opens the database later and then stores the taps made before', async () => {
    stubServer({ offline: true })
    const blocked = vi.spyOn(indexedDB, 'open').mockImplementation(() => {
      throw new Error('storage blocked')
    })
    const a = await open()
    await tapButton(a)
    await tapButton(a)
    await vi.waitFor(() => expect(a.get('.unsaved').text()).toMatch(/^2 Zeiten noch nicht/))
    blocked.mockRestore()

    await vi.waitFor(() => expect(a.findAll('li')).toHaveLength(2), { timeout: 5000 })
    expect(a.find('.unsaved').exists()).toBe(false)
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
    await vi.waitFor(() => expect(a.get('.unsaved').text()).toMatch(/^1 Zeit noch nicht gespeichert/))
    expect(a.find('li').exists()).toBe(false)
  })

  // The time belongs to the finger. Until it is stored, the page warns before it closes, and the log has the time as well.
  it('keeps a tap that could not be written and stores it later with its own time, before newer ones', async () => {
    stubServer({ offline: true })
    const name = uniqueName()
    const log = createDeviceLog({ name: uniqueName() })
    const feedback = { saved: vi.fn(), failed: vi.fn() }
    app = mount(App, { props: { dbName: name, log, feedback } })
    await vi.waitFor(() => expect(app!.text()).toContain('0 offen'))
    const a = app
    const leaving = () => !window.dispatchEvent(new Event('beforeunload', { cancelable: true }))
    expect(leaving()).toBe(false)
    const original = IDBDatabase.prototype.transaction
    const broken = vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (Array.isArray(args[0]) && args[1] === 'readwrite') throw new Error('quota exceeded')
      return original.apply(this, args)
    })
    const now = vi.spyOn(Date, 'now')
    const start = performance.timeOrigin + performance.now()
    now.mockReturnValue(start)
    await tapButton(a)
    await vi.waitFor(() => expect(feedback.failed).toHaveBeenCalledOnce())
    expect(leaving()).toBe(true)
    expect(a.text()).toContain('1 offen')
    now.mockReturnValue(start + 200)
    await tapButton(a)
    await vi.waitFor(() => expect(feedback.failed).toHaveBeenCalledTimes(2))
    expect((await log.text()).split('\n').filter((l) => l.includes('tap.failed')).join()).toMatch(new RegExp(`tap.failed.* ${new Date(start).toISOString()}: .*quota`))
    now.mockRestore()
    broken.mockRestore()

    await vi.waitFor(() => expect(feedback.saved).toHaveBeenCalledTimes(2), { timeout: 5000 })
    await vi.waitFor(() => expect(a.find('.unsaved').exists()).toBe(false))
    expect(leaving()).toBe(false)
    expect((await log.text()).match(/tap\.savedLater/g)).toHaveLength(2)
    const reader = await openEventStore(name)
    const taps = (await reader.list()).reverse()
    reader.close()
    expect(taps.map((e) => e.wallTs)).toEqual([start, start + 200])
  })

  // A database that neither answers nor fails must not look like a saved time.
  it('says so when storing takes too long', async () => {
    stubServer({ offline: true })
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    try {
      const backup: EventBackup = { append: async () => {}, readAll: () => new Promise(() => {}) }
      const log = { add: vi.fn(), text: async () => '', unsent: async () => [], markSent: async () => {}, close: () => {} }
      const feedback = { saved: vi.fn(), failed: vi.fn() }
      const a = (app = mount(App, { props: { dbName: uniqueName(), backup, log, feedback } }))
      await flushPromises()
      await tapButton(a)
      expect(a.find('.unsaved').exists()).toBe(false)
      await vi.advanceTimersByTimeAsync(3000)
      expect(a.get('.unsaved').text()).toMatch(/^1 Zeit noch nicht gespeichert/)
      // The helper looks at the runners, and the page may be closed before anything else happens.
      expect(feedback.failed).toHaveBeenCalledOnce()
      expect(log.add).toHaveBeenCalledWith('tap.failed', expect.stringMatching(/^\d{4}-\d\d-\d\dT/))
    } finally {
      vi.useRealTimers()
    }
  })

  // A line of the log has room for about twelve times.
  it('writes every time to the log when many could not be stored', async () => {
    stubServer({ offline: true })
    vi.spyOn(indexedDB, 'open').mockImplementation(() => {
      throw new Error('storage blocked')
    })
    let answer = () => {}
    const backup: EventBackup = { append: async () => {}, readAll: () => new Promise((resolve) => (answer = () => resolve([]))) }
    const log = { add: vi.fn(), text: async () => '', unsent: async () => [], markSent: async () => {}, close: () => {} }
    const a = (app = mount(App, { props: { dbName: uniqueName(), backup, log } }))
    await flushPromises()
    for (let i = 0; i < 20; i++) await tapButton(a)
    answer()

    await vi.waitFor(() => expect(log.add.mock.calls.filter(([code]) => code === 'tap.failed')).toHaveLength(20))
    expect(log.add.mock.calls.filter(([code]) => code === 'tap.failed').every(([, text]) => text.includes('blocked'))).toBe(true)
  })

  // The list is read again after every tap, and with many times that takes a while.
  it('stores a tap made while the list is being read', async () => {
    stubServer({ offline: true })
    let again = true
    const saved = () => {
      if (again) queueMicrotask(() => void a.get('button.tap').trigger('click'))
      again = false
    }
    const a = (app = mount(App, { props: { dbName: uniqueName(), feedback: { saved, failed: vi.fn() } } }))
    await vi.waitFor(() => expect(a.text()).toContain('0 offen'))

    await tapButton(a)

    await vi.waitFor(() => expect(a.findAll('li')).toHaveLength(2))
  })

  // After the phone slept, its monotonic clock may have stood still. A finger can be faster than the event that says so.
  it('starts a new time base with the tap itself after the phone slept', async () => {
    stubServer({ clock: true })
    const name = uniqueName()
    const a = await open(name)
    await tapButton(a)
    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    const slept = Date.now() + 60_000
    vi.spyOn(Date, 'now').mockReturnValue(slept)

    await tapButton(a)
    await vi.waitFor(() => expect(a.findAll('li')).toHaveLength(2))

    const reader = await openEventStore(name)
    const events = (await reader.list()).reverse()
    const taps = events.filter((e) => e.type === 'Tap')
    expect(taps[1].timeBase).not.toBe(taps[0].timeBase)
    // Measured at once, so that the time does not stay less exact until the next regular measurement.
    await vi.waitFor(async () => {
      expect((await reader.list()).some((e) => e.type === 'ClockSample' && e.timeBase === taps[1].timeBase)).toBe(true)
    })
    reader.close()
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
    // These listeners are added once the database is open, which takes real I/O time.
    await vi.waitFor(() => expect(addedWindow.mock.calls.some(([t]) => t === 'online')).toBe(true))
    a.unmount()
    app = undefined
    const handlersOf = (spy: typeof added, type: string) => spy.mock.calls.filter(([t]) => t === type).map(([, h]) => h)
    // Two on the document: one of the page itself, one of the screen wake lock.
    expect(handlersOf(added, 'visibilitychange')).toHaveLength(2)
    for (const handler of handlersOf(added, 'visibilitychange')) {
      expect(removed).toHaveBeenCalledWith('visibilitychange', handler)
    }
    expect(removedWindow).toHaveBeenCalledWith('online', handlersOf(addedWindow, 'online')[0])
  })
})

// Hand test 2026-12-22: only the web app on the home screen gets lasting storage on the iPhone, and it does not see
// times taken in the Safari tab. So the hint must come before the first time and never after it.
describe('App in a Safari tab on the iPhone', () => {
  const hint = 'Zum Home-Bildschirm'
  let app: VueWrapper | undefined
  let items: Map<string, string>

  beforeEach(() => {
    items = new Map()
    vi.stubGlobal('localStorage', {
      getItem: (key: string) => items.get(key) ?? null,
      setItem: (key: string, value: string) => void items.set(key, value),
    })
    vi.stubGlobal('isSecureContext', true)
    vi.spyOn(navigator, 'userAgent', 'get').mockReturnValue('Mozilla/5.0 (iPhone) Version/27.2 Mobile Safari/604.1')
    Object.defineProperty(navigator, 'standalone', { value: false, configurable: true })
    Object.defineProperty(navigator, 'maxTouchPoints', { value: 5, configurable: true })
    stubServer({ offline: true })
  })

  afterEach(() => {
    app?.unmount()
    app = undefined
    vi.unstubAllGlobals()
    vi.restoreAllMocks()
    Reflect.deleteProperty(navigator, 'standalone')
    Reflect.deleteProperty(navigator, 'maxTouchPoints')
  })

  function open(dbName = uniqueName()) {
    app = mount(App, { props: { dbName } })
    return app
  }

  it('suggests the home screen before the first time, below the button, and drops it with the first tap', async () => {
    const a = open()
    await vi.waitFor(() => expect(a.text()).toContain(hint))
    // Above the button, the disappearing hint would move the button under the finger.
    expect(a.html().indexOf('class="tap"')).toBeLessThan(a.html().indexOf('class="hint"'))

    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.text()).toContain('1 offen'))
    expect(a.text()).not.toContain(hint)
  })

  it('drops it as well when the first tap could not be stored', async () => {
    const a = open()
    await vi.waitFor(() => expect(a.text()).toContain(hint))
    const original = IDBDatabase.prototype.transaction
    vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, ...args) {
      if (Array.isArray(args[0]) && args[1] === 'readwrite') throw new Error('quota exceeded')
      return original.apply(this, args)
    })

    await a.get('button.tap').trigger('click')

    await vi.waitFor(() => expect(a.find('.unsaved').exists()).toBe(true))
    expect(a.text()).not.toContain(hint)
  })

  it('stays silent when times were already taken in this tab', async () => {
    const name = uniqueName()
    const earlier = await openEventStore(name)
    await earlier.record({ type: 'Tap', timeBase: '00000000-0000-7000-8000-000000000001', monoTs: 1, wallTs: 2, payload: null })
    earlier.close()
    const a = open(name)
    // Never visible, not even for a moment while the database is still opening.
    expect(a.text()).not.toContain(hint)
    await vi.waitFor(() => expect(a.text()).toContain('1 offen'))
    expect(a.text()).not.toContain(hint)
  })

  it('stays away after it was closed, also on the next visit', async () => {
    const a = open()
    await vi.waitFor(() => expect(a.text()).toContain(hint))
    await a.get('.hint button').trigger('click')
    expect(a.text()).not.toContain(hint)
    a.unmount()

    const next = open()
    // Long enough for the database to open; the first visit above shows the hint by then.
    await flushPromises()
    await new Promise((resolve) => setTimeout(resolve, 50))
    expect(next.text()).not.toContain(hint)
  })

  // Private windows can refuse localStorage; the hint must still close.
  it('closes even when the choice cannot be saved', async () => {
    vi.stubGlobal('localStorage', {
      getItem: () => { throw new Error('blocked') },
      setItem: () => { throw new Error('blocked') },
    })
    const a = open()
    await vi.waitFor(() => expect(a.text()).toContain(hint))
    await a.get('.hint button').trigger('click')
    expect(a.text()).not.toContain(hint)
  })
})

describe('App in the Android app', () => {
  let app: VueWrapper | undefined
  /** Opens the app with a link, as Android does. */
  let openLink: ((link: string) => void) | undefined

  beforeEach(() => {
    vi.stubGlobal('Capacitor', { isNativePlatform: () => true })
    // A fresh storage per test; Node's own experimental localStorage can hide the one jsdom provides.
    vi.stubGlobal('localStorage', memoryStorage())
  })

  afterEach(() => {
    app?.unmount()
    app = undefined
    vi.unstubAllGlobals()
    vi.restoreAllMocks()
  })

  /** Backup in memory instead of the app's file; tests that need a failing one pass their own. */
  function memoryBackup(): EventBackup & { events: TimingEventDto[] } {
    const events: TimingEventDto[] = []
    return { events, append: async (e) => void events.push(e), readAll: async () => [...events] }
  }

  /** Fake of the native permission; `state` is what the phone answers now. */
  function permission(state: LocalAccessPermission) {
    const plugin = {
      state,
      localAccess: vi.fn(async () => ({ state: plugin.state })),
      requestLocalAccess: vi.fn(async () => ({ state: plugin.state })),
      openAppSettings: vi.fn(async () => {}),
    }
    return plugin
  }

  /** Opens the app with working fakes; a test replaces only the one it is about. */
  async function open(
    options: { backup?: EventBackup; networkBinding?: NetworkBinding; access?: ReturnType<typeof permission>; dbName?: string } = {},
  ) {
    const { backup = memoryBackup(), networkBinding = { useServer: () => {} }, access = permission('granted'), dbName = uniqueName() } = options
    app = mount(App, {
      props: {
        dbName,
        backup,
        networkBinding,
        loadLocalAccess: async () => ({ plugin: access }),
        listenForLinks: async (onLink) => {
          openLink = onLink
          return () => (openLink = undefined)
        },
      },
    })
    await flushPromises()
    return app
  }

  // Every time also goes to the file outside the WebView's storage (spec of the backup file).
  it('writes each tap to the backup as well', async () => {
    stubServer()
    const backup = memoryBackup()
    const a = await open({ backup })
    await a.get('button.tap').trigger('click')
    await flushPromises()

    await vi.waitFor(() => expect(backup.events.map((e) => e.type)).toEqual(['Tap']))
    expect(a.text()).not.toContain('Sicherungsdatei')
  })

  // The tap is saved in IndexedDB, but the helper must know that the second copy is missing.
  it('warns when the backup cannot be written and still keeps the tap', async () => {
    stubServer()
    const a = await open({ backup: { append: async () => { throw new Error('disk full') }, readAll: async () => [] } })
    await a.get('button.tap').trigger('click')
    await flushPromises()

    await vi.waitFor(() => expect(a.get('[role="alert"]').text()).toBe('Sicherungsdatei nicht geschrieben'))
    expect(a.text()).toContain('#1')
  })

  it('warns when the backup cannot be read', async () => {
    stubServer()
    const a = await open({ backup: { append: async () => {}, readAll: async () => { throw new Error('unreadable') } } })

    expect(a.text()).toContain('Sicherungsdatei nicht lesbar')
  })

  async function enterAddress(a: VueWrapper, address: string) {
    await a.get('#server-address').setValue(address)
    await a.get('form.join').trigger('submit')
    await flushPromises()
  }

  const server = 'http://192.168.1.20:5080'
  const browserId = '01a29992-1111-7000-8000-000000000001'
  const link = `com.runnersdesk://join?server=${encodeURIComponent(server)}&code=${joinCode}&device=${browserId}`

  it('joins with the link from the browser as the same device and sends the waiting time with the key', async () => {
    const fetchStub = stubServer({ appKey: 'secret', device: { number: 2, name: null } })
    const a = await open()
    await a.get('button.tap').trigger('click')
    openLink!(link)

    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    expect(a.find('form.join').exists()).toBe(false)
    expect(a.text()).toContain('Server: 192.168.1.20:5080')
    expect(a.get('.device').text()).toBe('Gerät 2')
    const joins = fetchStub.mock.calls.filter(([url]) => String(url) === `${server}/api/timing/join`)
    expect(joins.map(([, init]) => JSON.parse(init!.body as string))).toEqual([
      expect.objectContaining({ code: joinCode, keyInBody: true, sameDeviceAs: browserId }),
    ])
  })

  // The phone may still be in another Wi-Fi when it scans, and Android may end the app in the meantime.
  it('remembers the code of the link until the laptop is in reach, also over a restart, and then only the key', async () => {
    const behaviour: Behaviour = { offline: true, appKey: 'secret', clock: true }
    const fetchStub = stubServer(behaviour)
    const joins = () => calledUrls(fetchStub).filter((url) => url.endsWith('/join')).length
    const dbName = uniqueName()
    let a = await open({ dbName })
    openLink!(link)
    await vi.waitFor(() => expect(joins()).toBe(1))
    a.unmount()

    behaviour.offline = false
    a = await open({ dbName })
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Verbunden'))
    expect(joins()).toBe(2)
    a.unmount()

    a = await open({ dbName })
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Verbunden'))
    expect(joins()).toBe(2)
  })

  it('ignores a link it cannot use', async () => {
    localStorage.setItem('runnersdesk.server', server)
    const fetchStub = stubServer({ appKey: 'secret' })
    const a = await open()
    openLink!('com.runnersdesk://join?server=ftp%3A%2F%2Fserver&code=A')
    await flushPromises()
    expect(a.text()).toContain('Server: 192.168.1.20:5080')
    expect(calledUrls(fetchStub).some((url) => url.endsWith('/join'))).toBe(false)
  })

  it('joins with address and code typed by hand and asks again after a wrong code', async () => {
    stubServer({ appKey: 'secret' })
    const a = await open()
    await a.get('#join-code').setValue('FALSCH')
    // As the laptop shows it.
    await enterAddress(a, '192.168.1.20:5080/t/')
    await vi.waitFor(() => expect(a.get('form.join [role="alert"]').text()).toContain('Dieser Code gilt nicht'))
    expect((a.get('#server-address').element as HTMLInputElement).value).toBe('192.168.1.20:5080')

    await a.get('#join-code').setValue(joinCode)
    await a.get('form.join').trigger('submit')
    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    expect(a.find('form.join').exists()).toBe(false)
  })

  // The key belongs to one server; another one must neither see it nor be believed to know the app.
  it('does not send the key to another server', async () => {
    const fetchStub = stubServer({ appKey: 'secret', clock: true, device: { number: 2, name: null } })
    const a = await open()
    openLink!(link)
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Verbunden'))
    fetchStub.mockClear()
    await a.get('button.change-server').trigger('click')
    await enterAddress(a, '10.0.0.5')

    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Kein Zugang'))
    const keys = fetchStub.mock.calls.filter(([url]) => String(url).startsWith('http://10.0.0.5'))
      .map(([, init]) => new Headers(init?.headers).get('Authorization'))
    expect(keys.length).toBeGreaterThan(0)
    expect(new Set(keys)).toEqual(new Set([null]))
    // "Gerät 2" is what the other server calls it.
    expect(a.find('.device').exists()).toBe(false)
    expect(localStorage.getItem('runnersdesk.device')).toBeNull()
  })

  // The helper gave up on the first laptop; coming back to it later must not use the old code.
  it('forgets a waiting code when the helper chooses another server', async () => {
    const fetchStub = stubServer({ offline: true, appKey: 'secret' })
    const a = await open()
    openLink!(link)
    const joins = () => calledUrls(fetchStub).filter((url) => url.endsWith('/join')).length
    await vi.waitFor(() => expect(joins()).toBe(1))
    for (const address of ['10.0.0.5', '192.168.1.20:5080']) {
      await a.get('button.change-server').trigger('click')
      await enterAddress(a, address)
    }
    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.findAll('li')).toHaveLength(1))
    expect(joins()).toBe(1)
  })

  it('scans another laptop, or the same one again, and gets the new key each time', async () => {
    const behaviour: Behaviour = { appKey: 'first' }
    const fetchStub = stubServer(behaviour)
    const a = await open()
    openLink!(link)
    const sent = async (count: number) => {
      await a.get('button.tap').trigger('click')
      await vi.waitFor(() => expect(a.findAll('li').filter((li) => li.text().includes('übertragen'))).toHaveLength(count))
      const [url, init] = fetchStub.mock.calls.filter(([u]) => String(u).endsWith('/events')).at(-1)!
      return [String(url), new Headers(init?.headers).get('Authorization')]
    }
    await sent(1)
    behaviour.appKey = 'second'
    openLink!(link)
    expect(await sent(2)).toEqual([`${server}/api/timing/events`, 'Bearer second'])
    behaviour.appKey = 'third'
    openLink!(link.replace(encodeURIComponent(server), encodeURIComponent('http://10.0.0.5:5080')))
    expect(await sent(3)).toEqual(['http://10.0.0.5:5080/api/timing/events', 'Bearer third'])
  })

  const other = 'http://10.0.0.5:5080'
  const otherLink = link.replace(encodeURIComponent(server), encodeURIComponent(other))

  /** Takes a time at the first laptop that does not arrive there, and goes to the laptop of another club. */
  async function moveOnWithATime() {
    const behaviour: Behaviour = { appKey: 'secret', upload: (ids) => json({ stored: ids, rejected: [], server: { id: 'laptop', restore: 'r1' } }) }
    const fetchStub = stubServer(behaviour)
    /** Ids that arrived at a server, by its address. */
    const arrived = (address: string) => fetchStub.mock.calls.filter(([url]) => String(url) === `${address}/api/timing/events`)
      .flatMap(([, init]) => (JSON.parse(init!.body as string) as { events: { seq: number }[] }).events.map((e) => e.seq))
    const a = await open()
    openLink!(link)
    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    behaviour.upload = () => new Response(null, { status: 503 })
    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.get('li').text()).toContain('#2'))
    behaviour.upload = (ids) => json({ stored: ids, rejected: [], server: { id: 'other', restore: 'x1' } })
    openLink!(otherLink)
    await vi.waitFor(() => expect(a.find('aside.held').exists()).toBe(true))
    return { a, behaviour, arrived }
  }

  // Lent to another club: its times of before would turn up in the wrong race.
  it('asks before a waiting time goes to another club, and new times do not wait for the answer', async () => {
    const { a, arrived } = await moveOnWithATime()
    expect(a.get('aside.held').text()).toContain('1 Zeit auf diesem Gerät')
    expect(a.get('.connection').text()).toContain('0 offen')
    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.findAll('li')[0].text()).toMatch(/^#3 .* übertragen$/))
    expect(a.findAll('li')[1].text()).toMatch(/^#2 .* wartet auf einen anderen Laptop$/)
    expect(arrived(other)).toEqual([3])

    await a.get('button.send-held').trigger('click')
    await vi.waitFor(() => expect(a.findAll('li')[1].text()).toMatch(/^#2 .* übertragen$/))
    expect(arrived(other)).toEqual([3, 2])
    expect(a.find('aside.held').exists()).toBe(false)
  })

  it('keeps the time on the phone after a no and sends it when the phone is back', async () => {
    const { a, behaviour, arrived } = await moveOnWithATime()
    await a.get('button.keep-held').trigger('click')
    await vi.waitFor(() => expect(a.find('aside.held').exists()).toBe(false))
    // Still to be seen at the top, because the list grows during a race.
    expect(a.get('.kept').text()).toBe('1 Zeit wartet auf einen anderen Laptop')
    expect(a.get('li').text()).toContain('wartet auf einen anderen Laptop')
    expect(arrived(other)).toEqual([])

    behaviour.upload = (ids) => json({ stored: ids, rejected: [], server: { id: 'laptop', restore: 'r1' } })
    openLink!(link)
    await vi.waitFor(() => expect(a.get('li').text()).toMatch(/^#2 .* übertragen$/))
    expect(a.find('.kept').exists()).toBe(false)
    expect(arrived(other)).toEqual([])
  })

  // The next question has the same buttons in the same place, and nothing takes its answer back.
  it('does not answer the question about another day with the second tap of a double tap', async () => {
    const dbName = uniqueName()
    const store = await openEventStore(dbName)
    await store.noteServer({ id: 'laptop', restore: 'r1' })
    for (const day of [7, 14]) {
      await store.record({ type: 'Tap', timeBase: 'old', monoTs: day, wallTs: new Date(2026, 5, day, 12).getTime(), payload: null })
    }
    store.close()
    stubServer({ appKey: 'secret', upload: (ids) => json({ stored: ids, rejected: [], server: { id: 'other', restore: 'x1' } }) })
    const a = await open({ dbName })
    openLink!(otherLink)
    await vi.waitFor(() => expect(a.get('aside.held').text()).toContain('14.06.'))

    await a.get('button.keep-held').trigger('click')
    await vi.waitFor(() => expect(a.get('aside.held').text()).toContain('07.06.'))
    await a.get('button.send-held').trigger('click')
    await new Promise((resolve) => setTimeout(resolve, 100))
    expect(a.get('aside.held').text()).toContain('07.06.')

    // Whoever has read it can answer.
    await vi.waitFor(async () => {
      if (a.find('button.keep-held').exists()) await a.get('button.keep-held').trigger('click')
      expect(a.find('aside.held').exists()).toBe(false)
    }, { timeout: 3000, interval: 100 })
    expect(a.get('.kept').text()).toContain('2 Zeiten')
  })

  // The clock is measured while the storage is still busy. That answer must not make the app forget the code it has just scanned.
  it('joins with a scanned code although its key still works and the storage is slow', async () => {
    const fetchStub = stubServer({ appKey: 'secret' })
    const a = await open()
    openLink!(link)
    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    const joins = () => fetchStub.mock.calls.filter(([url]) => String(url).endsWith('/join')).length
    expect(joins()).toBe(1)
    const original = IDBDatabase.prototype.transaction
    vi.spyOn(IDBDatabase.prototype, 'transaction').mockImplementation(function (this: IDBDatabase, stores, ...rest) {
      if (stores === 'device' && rest[0] === 'readwrite') throw new Error('busy')
      return original.call(this, stores, ...rest)
    })
    openLink!(link)
    await vi.waitFor(() => expect(a.get('.connection').text()).toContain('Verbunden'))
    expect(joins()).toBe(2)
  })

  // Only the next start suffers; the times of today must go out.
  it('joins even if the app cannot store address, code and key', async () => {
    const storage = memoryStorage()
    vi.stubGlobal('localStorage', { ...storage, setItem: () => { throw new Error('full') } })
    stubServer({ appKey: 'secret' })
    const a = await open()
    openLink!(link)
    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.get('li').text()).toContain('übertragen'))
    expect(a.find('form.join').exists()).toBe(false)
  })

  /** URLs of all calls the fake server received. */
  const calledUrls = (fetchStub: ReturnType<typeof stubServer>) => fetchStub.mock.calls.map((call) => String(call[0]))

  // The WebView always refuses navigator.storage.persist(), but the data lives in the app's own storage, which only
  // "Speicher löschen" or uninstalling removes; "nicht dauerhaft" would alarm helpers for nothing (hand test 2026-12-21).
  it('says Speicher in der App instead of asking the WebView for persistence', async () => {
    stubServer()
    const persist = vi.fn(async () => false)
    Object.defineProperty(navigator, 'storage', { value: { persist }, configurable: true })
    const a = await open()

    expect(a.text()).toContain('Speicher in der App')
    expect(a.text()).not.toContain('dauerhaft')
    expect(persist).not.toHaveBeenCalled()
    Reflect.deleteProperty(navigator, 'storage')
  })

  // The app is not served by the laptop, so either side can be the older one.
  it.each([
    [2, 'Scanne den QR-Code am Laptop', 'Aktualisiere RunnersDesk'],
    [0, 'Aktualisiere RunnersDesk', 'Scanne den QR-Code am Laptop'],
  ])('says whether app or laptop needs the update when the server speaks version %i', async (version, right, wrong) => {
    localStorage.setItem('runnersdesk.server', 'http://192.168.1.20:5080')
    stubServer({ upload: () => json({ protocol: version }, 409) })
    const a = await open()
    await a.get('button.tap').trigger('click')
    await vi.waitFor(() => expect(a.find('.outdated').exists()).toBe(true))
    expect(a.get('.outdated').text()).toContain(right)
    expect(a.get('.outdated').text()).not.toContain(wrong)
    expect(a.get('.outdated').text()).toContain('Du kannst weiter Zeiten nehmen')
  })

  // The app keeps the screen on natively (MainActivity), so it neither asks the WebView nor warns.
  it('says that the screen stays on without asking the WebView', async () => {
    stubServer()
    const request = vi.fn()
    Object.defineProperty(navigator, 'wakeLock', { value: { request }, configurable: true })
    const a = await open()

    expect(a.text()).toContain('Bildschirm bleibt an')
    expect(request).not.toHaveBeenCalled()
    Reflect.deleteProperty(navigator, 'wakeLock')
  })

  // The page is not served by the server, so without an address there is nobody to talk to yet.
  it('asks for the server address and makes no call before it has one', async () => {
    const fetchStub = stubServer()
    const a = await open()

    expect(a.text()).toContain('Adresse des Servers')
    expect(fetchStub).not.toHaveBeenCalled()
  })

  // Taps never wait for the network (Spec 6.2); one stored before the address is known goes out afterwards.
  it('stores a tap before the address is known and sends it to the address entered later', async () => {
    const fetchStub = stubServer()
    const a = await open()
    await a.get('button.tap').trigger('click')
    await flushPromises()

    await enterAddress(a, '192.168.1.20:5080')

    await vi.waitFor(() => expect(a.text()).toContain('übertragen'))
    expect(calledUrls(fetchStub)).toContain('http://192.168.1.20:5080/api/timing/events')
    expect(localStorage.getItem('runnersdesk.server')).toBe('http://192.168.1.20:5080')
  })

  it('refuses an address it cannot use', async () => {
    const fetchStub = stubServer()
    const a = await open()

    await enterAddress(a, 'ftp://server')

    expect(a.text()).toContain('Keine gültige Adresse')
    expect(fetchStub).not.toHaveBeenCalled()
  })

  // The next start of the app goes straight to work with the saved address.
  it('uses the saved address on start and shows it', async () => {
    localStorage.setItem('runnersdesk.server', 'http://192.168.1.20:5080')
    const fetchStub = stubServer({ clock: true })
    const a = await open()

    expect(a.find('form.join').exists()).toBe(false)
    expect(a.text()).toContain('Server: 192.168.1.20:5080')
    await vi.waitFor(() => expect(calledUrls(fetchStub)).toContain('http://192.168.1.20:5080/api/clock'))
  })

  // A new server or a new network: after the change every call goes to the new address, none to the old one.
  it('sends to the new address after Server ändern', async () => {
    localStorage.setItem('runnersdesk.server', 'http://192.168.1.20:5080')
    const fetchStub = stubServer()
    const a = await open()
    await a.get('button.change-server').trigger('click')

    await enterAddress(a, '10.0.0.5')
    fetchStub.mockClear()
    await a.get('button.tap').trigger('click')

    await vi.waitFor(() => expect(calledUrls(fetchStub)).toContain('http://10.0.0.5:5080/api/timing/events'))
    expect(calledUrls(fetchStub).some((url) => url.startsWith('http://192.168.1.20'))).toBe(false)
    expect(localStorage.getItem('runnersdesk.server')).toBe('http://10.0.0.5:5080')
  })

  // Android would otherwise move the app to mobile data in a Wi-Fi without internet (measured 2026-12-22).
  it('names the server to the network binding on start and after Server ändern', async () => {
    localStorage.setItem('runnersdesk.server', 'http://192.168.1.20:5080')
    stubServer()
    const useServer = vi.fn()
    const a = await open({ networkBinding: { useServer } })
    // The network starts once the database is open.
    await vi.waitFor(() => expect(useServer.mock.calls).toEqual([['http://192.168.1.20:5080']]))

    await a.get('button.change-server').trigger('click')
    await enterAddress(a, '10.0.0.5')
    expect(useServer).toHaveBeenLastCalledWith('http://10.0.0.5:5080')
  })

  // Android 17 blocks the laptop until the helper allows it; the reason must come before Android's own question.
  it('explains the missing permission, asks on Weiter and then connects at once', async () => {
    localStorage.setItem('runnersdesk.server', 'http://192.168.1.20:5080')
    const fetchStub = stubServer({ clock: true })
    const access = permission('prompt')
    const a = await open({ access })
    await vi.waitFor(() => expect(a.text()).toContain('Eine Erlaubnis fehlt noch'))
    expect(access.requestLocalAccess).not.toHaveBeenCalled()

    // Until the first measurement is done: a request to measure during it would only join it and send nothing new.
    await vi.waitFor(() => expect(a.text()).toContain('Uhr: '))
    fetchStub.mockClear()
    access.state = 'granted'
    await a.get('button.allow-local').trigger('click')

    await vi.waitFor(() => expect(a.text()).not.toContain('Erlaubnis'))
    await vi.waitFor(() => expect(calledUrls(fetchStub)).toContain('http://192.168.1.20:5080/api/clock'))
  })

  it('still stores times after a refusal and offers to ask again', async () => {
    localStorage.setItem('runnersdesk.server', 'http://192.168.1.20:5080')
    stubServer({ offline: true })
    const access = permission('prompt')
    const a = await open({ access })
    await vi.waitFor(() => expect(a.find('button.allow-local').exists()).toBe(true))
    access.state = 'prompt-with-rationale'
    await a.get('button.allow-local').trigger('click')
    await vi.waitFor(() => expect(a.text()).toContain('Noch einmal fragen'))

    await a.get('button.tap').trigger('click')
    // The explanation contains the word as well, so look at the list.
    await vi.waitFor(() => expect(a.findAll('li').map((li) => li.text())).toEqual([expect.stringContaining('gespeichert')]))
  })

  // Android no longer asks after repeated refusals; then only its settings help.
  it('leads to the settings when Android no longer asks, and notices the change on return', async () => {
    localStorage.setItem('runnersdesk.server', 'http://192.168.1.20:5080')
    stubServer({ clock: true })
    const access = permission('denied')
    const a = await open({ access })
    await vi.waitFor(() => expect(a.find('button.open-settings').exists()).toBe(true))
    await a.get('button.open-settings').trigger('click')
    await vi.waitFor(() => expect(access.openAppSettings).toHaveBeenCalledTimes(1))

    access.state = 'granted'
    document.dispatchEvent(new Event('visibilitychange'))
    await vi.waitFor(() => expect(a.find('button.open-settings').exists()).toBe(false))
  })
})
