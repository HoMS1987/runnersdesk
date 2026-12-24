import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from './App.vue'
import { createAppRouter } from './router'

// Test data only; no real club or runner data.
const status = { product: 'RunnersDesk', version: '0.1.0-alpha01', settingsError: null }

/** A fetch result with a JSON body; a status of 4xx/5xx makes `response.ok` false. */
function answer(body: unknown, init?: ResponseInit) {
  return Promise.resolve(new Response(JSON.stringify(body), init))
}

/** A device as the server lists it. */
function device(over: Record<string, unknown> = {}) {
  return { deviceId: 'a', tapCount: 0, lastOffsetMs: null, lastRttMs: null, lastContactAt: 0, connected: true, number: 1, name: null, kind: 'Android', ...over }
}

/** The backups as the server lists them. */
function backups(over: Record<string, unknown> = {}) {
  return { supported: true, backups: [], checkedAt: null, failed: false, copiedAt: null, copyDue: false, atServer: true, drives: [], ...over }
}

/** Answers every address of the server; `statusAnswer` decides what GET /api/status gives. */
function stubServer(statusAnswer: () => Promise<Response> = () => answer(status), devices: unknown[] = [], now = 0, backupState = backups()) {
  const asked = vi.fn(statusAnswer)
  vi.stubGlobal('fetch', vi.fn((url: string) => {
    if (url === '/api/timing/events') return answer({ taps: [], devices, now })
    if (url === '/api/timing/join-code') return answer({ code: 'K7QF2M9XPT', port: 5080, addresses: [] })
    if (url === '/api/backups') return answer(backupState)
    return asked()
  }))
  return asked
}

/** Opens the interface at an address, without a real connection for the news of the server. */
async function open(address = '/') {
  // As in a browser: the address is there first, and the router finds the page only once the app is running.
  const history = createMemoryHistory()
  history.replace(address)
  const router = createAppRouter(history)
  const hub = { on: () => {}, onreconnected: () => {}, onclose: () => {}, start: () => Promise.resolve(), stop: () => Promise.resolve() }
  const app = mount(App, { props: { connect: () => hub }, global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return { app, router }
}

// Proves the frame around the pages: it shows the server status, retries until the server is there (the browser often
// opens before the server is ready) and surfaces a settings error (ADR 0024).
describe('App', () => {
  // Fake timers make the 2 s retry deterministic.
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => {
    vi.useRealTimers()
    document.body.innerHTML = ''
  })

  it('shows the version in the help once the server answers', async () => {
    stubServer()

    const { app } = await open()

    expect(app.get('#help').text()).toContain('Version 0.1.0-alpha01')
  })

  it('keeps asking until the server answers when it starts after the page', async () => {
    let up = false
    const asked = stubServer(() => (up ? answer(status) : Promise.reject(new TypeError('Failed to fetch'))))

    const { app } = await open()
    expect(app.get('[role="alert"]').text()).toContain('Keine Verbindung zum Server')

    up = true
    await vi.advanceTimersByTimeAsync(2000)
    await flushPromises()

    expect(asked).toHaveBeenCalledTimes(2)
    expect(app.find('[role="alert"]').exists()).toBe(false)
  })

  // fetch does not reject on 503, so the page must check the status itself.
  it('also retries when the server answers with an error', async () => {
    let up = false
    stubServer(() => (up ? answer(status) : answer({}, { status: 503 })))

    const { app } = await open()
    expect(app.find('[role="alert"]').exists()).toBe(true)
    up = true
    await vi.advanceTimersByTimeAsync(2000)
    await flushPromises()

    expect(app.get('#help').text()).toContain('Version 0.1.0-alpha01')
  })

  // Closing the page must cancel the timer; otherwise it would poll forever.
  it('stops asking when the page is closed', async () => {
    const asked = stubServer(() => Promise.reject(new TypeError('Failed to fetch')))

    const { app } = await open()
    app.unmount()
    await vi.advanceTimersByTimeAsync(10_000)

    expect(asked).toHaveBeenCalledTimes(1)
  })

  it.each(['/', '/timing'])('shows a settings error from the server on %s', async (address) => {
    stubServer(() => answer({ ...status, settingsError: 'runnersdesk.toml: line 3' }))

    const { app } = await open(address)

    expect(app.get('[role="alert"]').text()).toContain('runnersdesk.toml: line 3')
  })

  it('says on the overview that a device is missing and leads to the code', async () => {
    stubServer(undefined, [device({ connected: false })])

    const { app } = await open()
    expect(app.get('header').text()).toContain('Kein Gerät verbunden')
    expect(app.get('main').text()).toContain('Noch kein Gerät verbunden')

    await app.get('main a.button').trigger('click')
    await flushPromises()

    expect(app.get('main h1').text()).toBe('Zeitnahme')
    expect(app.get('main').text()).toContain('Handy oder Tablet verbinden')
    expect(app.get('main').text()).toContain('Noch keine Zeiten')
  })

  // Browser and app on one phone share the number and are one device for people; a disconnected one does not count.
  it('counts the connected devices in the header', async () => {
    stubServer(undefined, [device(), device({ deviceId: 'b' }), device({ deviceId: 'c', number: 2 }), device({ deviceId: 'd', number: 3, connected: false })])

    const { app } = await open()

    expect(app.get('header').text()).toContain('2 Geräte verbunden')
    expect(app.get('main').text()).toContain('Nichts zu tun.')
  })

  // The page may be open on another computer whose clock is wrong; the times in the lists follow the server.
  it('shows the time of the server and keeps it going', async () => {
    const serverTime = new Date(2026, 11, 24, 9, 7, 30).getTime()
    vi.setSystemTime(serverTime - 3_600_000)
    stubServer(undefined, [], serverTime)

    const { app } = await open()
    await vi.advanceTimersByTimeAsync(1000)
    expect(app.get('.clock').text()).toBe('09:07 Uhr')

    await vi.advanceTimersByTimeAsync(30_000)
    expect(app.get('.clock').text()).toBe('09:08 Uhr')
  })

  it.each([
    [{ checkedAt: new Date(2026, 11, 24, 9, 7).getTime() }, 'Gesichert 09:07'],
    [{ backups: [{ name: 'a', createdAt: new Date(2026, 11, 23, 18, 42).getTime(), size: 1 }] }, 'Gesichert 23.12.2026'],
    [{}, 'Noch nicht gesichert'],
    [{ failed: true, checkedAt: 1 }, 'Sicherung fehlgeschlagen'],
  ])('tells in the header when the data was backed up: %j', async (state, text) => {
    const now = new Date(2026, 11, 24, 10, 0).getTime()
    vi.setSystemTime(now)
    stubServer(undefined, [], now, backups(state))

    const { app, router } = await open()
    const link = app.get('header a.backup')
    expect(link.text()).toBe(text)
    await link.trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.path).toBe('/settings/backup')
    expect(app.get('header [aria-current="true"]').text()).toBe('Einstellungen')
  })

  it('has no backups in the header with a database the operator backs up', async () => {
    stubServer(undefined, [], 0, backups({ supported: false }))

    const { app } = await open('/settings/backup')

    expect(app.find('header a.backup').exists()).toBe(false)
    expect(app.get('main').text()).toContain('Dort sichert sie der Betreiber.')
  })

  it.each([
    [{ failed: true }, 'Die letzte Sicherung ist fehlgeschlagen'],
    [{ copyDue: true }, 'Noch keine Kopie auf einem USB-Stick'],
    [{ copyDue: true, copiedAt: new Date(2026, 10, 20, 18, 0).getTime() }, 'Letzte Kopie: 20.11.2026, 18:00'],
  ])('reminds of backups on the overview: %j', async (state, text) => {
    const now = new Date(2026, 11, 24, 10, 0).getTime()
    vi.setSystemTime(now)
    stubServer(undefined, [device()], now, backups(state))

    const { app } = await open()

    expect(app.findAll('main li')).toHaveLength(1)
    expect(app.get('main li').text()).toContain(text)
    expect(app.get('main li a').attributes('href')).toBe('/settings/backup')
  })

  it('lets the mark run in again on a click on it, but not on the way to another page', async () => {
    stubServer()
    const { app, router } = await open('/settings')
    const mark = () => app.get('header .logo svg').element
    const first = mark()
    await app.get('nav a[href="/timing"]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/timing')
    expect(mark()).toBe(first)

    await app.get('header .logo').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.path).toBe('/')
    expect(mark()).not.toBe(first)
  })

  it('opens the dialog about the program from the header, never by itself', async () => {
    stubServer()
    const { app } = await open()
    const dialog = () => app.get('dialog[aria-label="Über RunnersDesk"]')
    expect(dialog().attributes('open')).toBeUndefined()

    await app.get('header a[href="/settings"] + button').trigger('click')

    expect(dialog().attributes('open')).toBeDefined()
    // Its mark stays still: the movement belongs to the one in the header.
    expect(dialog().get('svg').classes()).toContain('still')
    expect(app.get('header .logo svg').classes()).not.toContain('still')
  })

  it('opens the settings with their pages and marks the current one', async () => {
    stubServer()
    const { app } = await open('/settings')
    const current = () => app.get('main nav [aria-current="page"]').text()
    expect(current()).toBe('Sicherungen')

    await app.get('main nav a[href="/settings/backup/retention"]').trigger('click')
    await flushPromises()

    expect(current()).toBe('Aufbewahrung')
    expect(app.get('main h1').text()).toBe('Aufbewahrung')
    expect(document.title).toBe('Aufbewahrung – RunnersDesk')
  })

  // A click on a link loads no new document, so without this nothing tells a screen reader that the page is another one.
  it('marks the current page, names the tab after it and moves the focus there', async () => {
    stubServer()
    const { app, router } = await open('/timing')
    expect(document.title).toBe('Zeitnahme – RunnersDesk')
    expect(document.activeElement).toBe(document.body)

    await router.push('/')
    await flushPromises()

    expect(app.get('nav [aria-current="page"]').text()).toBe('Übersicht')
    expect(document.title).toBe('Übersicht – RunnersDesk')
    expect(document.activeElement).toBe(app.get('main').element)
    expect(app.get('#help').text()).toContain('was noch zu tun ist')
  })

  it('leads an unknown address to the overview', async () => {
    stubServer()

    const { app } = await open('/no/such/page')

    expect(app.get('main h1').text()).toBe('Übersicht')
  })
})
