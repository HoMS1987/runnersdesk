import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import App from './App.vue'
import { createAppRouter } from './router'

// Test data only; no real club or runner data.
const status = { product: 'RunnersDesk', version: '0.1.0-alpha01', settingsError: null }

// Otherwise the interfaces of earlier tests would go on asking the server of the current one.
enableAutoUnmount(afterEach)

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

/** What the server says about this browser; by default somebody who runs the club. */
function session(over: Record<string, unknown> = {}) {
  return {
    state: 'SignedIn', club: 'SV Musterdorf', user: 'Alex', tasks: ['Administration'], rights: ['ManageDevices', 'SeeBackups', 'ManageBackups', 'ManageUsers', 'SeeEvents', 'ManageEvents', 'SeeRegistrations', 'ManageRegistrations', 'ManageTimes'],
    needsRecoveryKey: false, asksForName: false, minimumPasswordLength: 8, requiredCharacters: [], mayConnectDevices: true, passwordIsExposed: false, canRestore: false, ...over,
  }
}

/** An event as GET /api/events/{id} gives it. */
const autumnRun = { id: 'e1', name: 'Herbstlauf 2027', day: '2027-10-09', location: null, state: 'Planned', ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' }, ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }], closedAt: null, isPractice: false, races: [] }

/** The browser after locking or for a stranger. */
const without = (state: 'Locked' | 'SignedOut' | 'NewClub' | 'Damaged', over: Record<string, unknown> = {}) => session({ state, user: null, tasks: [], rights: [], ...over })

/** What the server says about this browser from now on; the tests change it. */
let current = session()
/** Devices in touch, as GET /api/quit counts them. */
let activeDevices = 0
/** Every request that is no GET, as `METHOD address`, with its body. */
let sent: [string, unknown][] = []
/** Status for these requests, by `METHOD address`. */
let statuses: Record<string, number> = {}
/** Body of the answer to these requests, by `METHOD address`. */
let replies: Record<string, unknown> = {}
/** Changes the session when a request arrives, by `METHOD address`. */
let effects: Record<string, () => void> = {}

/** Answers every address of the server; `statusAnswer` decides what GET /api/status gives. */
/** All events of the club. */
let events: unknown[] = []

/** The event `e1` is the one for practising. */
let practising = false

/** The person behind the address `/runners/a`. */
const runner = { id: 'a', firstName: 'Anna', lastName: 'Muster', agreedOn: null, hideName: false, version: 0, participations: [], clubs: [] }

function stubServer(statusAnswer: () => Promise<Response> = () => answer(status), devices: unknown[] = [], now = 0, backupState = backups()) {
  const asked = vi.fn(statusAnswer)
  vi.stubGlobal('fetch', vi.fn((url: string, init?: RequestInit) => {
    const request = `${init?.method} ${url}`
    if (init?.method && init.method !== 'GET') {
      sent.push([request, typeof init.body === 'string' ? JSON.parse(init.body) : undefined])
      if ((statuses[request] ?? 204) < 400) effects[request]?.()
      if (statuses[request]) return answer(replies[request] ?? { reason: 'Common' }, { status: statuses[request] })
      if (replies[request]) return answer(replies[request])
      if (request === 'POST /api/recovery-key') return answer({ key: '7KQ2-M9XD-4HTR-0PWN-C3VB-6ZFG-1JYE-5SA8-K' })
      return Promise.resolve(new Response(null, { status: 204 }))
    }
    if (url === '/api/session') return answer(current)
    if (url === '/api/timing/events') return answer({ taps: [], devices, now })
    if (url === '/api/timing/join-code') return answer({ code: 'K7QF2M9XPT', port: 5080, addresses: [] })
    if (url === '/api/quit') return answer({ activeDevices })
    if (url === '/api/backups') return answer(backupState)
    if (url === '/api/events') return answer(events)
    if (url === '/api/events/e1') return answer({ ...autumnRun, isPractice: practising })
    if (url === '/api/events/e1/registrations') return answer([])
    if (url === '/api/events/e1/imports/last') return new Response(null, { status: 204 })
    if (url === '/api/runners') return answer([])
    if (url === '/api/teams') return answer({ teams: [], similar: [] })
    if (url === '/api/club') return answer({ name: 'SV Musterdorf', color: null, productColor: '#14206B', logo: null })
    if (url === '/api/certificate-designs') return answer([])
    if (url === '/api/age-classes') return answer({ own: [], delivered: [] })
    if (url === '/api/certificate-designs/samples?language=de') return answer({ ordinary: {}, longest: {} })
    if (url === '/api/certificate-designs/d1') {
      return answer({ id: 'd1', name: 'Herbstlauf', background: 'None', backgroundId: null, template: { fields: [], logo: null, pageWidth: 210, pageHeight: 297 } })
    }
    if (url === '/api/practice') return answer({ isOffered: true, eventId: null })
    if (url === '/api/runners/keeping') return answer({ years: 3, fewestYears: 1, mostYears: 10 })
    if (url === '/api/runners/a') return answer(runner)
    if (url === '/api/users') return answer({ users: [], tasks: ['Registration', 'Results', 'Administration'] })
    return asked()
  }))
  return asked
}

/** Opens the interface at an address, without a real connection for the news of the server. */
async function open(address = '/', start = () => Promise.resolve()) {
  // As in a browser: the address is there first, and the router finds the page only once the app is running.
  const history = createMemoryHistory()
  history.replace(address)
  const router = createAppRouter(history)
  const messages: Record<string, () => void> = {}
  const hub = { on: (name: string, handler: () => void) => { messages[name] = handler }, onreconnecting: (handler: () => void) => { messages.reconnecting = handler }, onreconnected: (handler: () => void) => { messages.reconnected = handler }, onclose: (handler: () => void) => { messages.closed = handler }, start, stop: () => Promise.resolve() }
  const app = mount(App, { props: { connect: () => hub }, global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return { app, router, messages }
}

// Proves the frame around the pages: it shows the server status, retries until the server is there (the browser often
// opens before the server is ready) and surfaces a settings error (ADR 0024).
describe('App', () => {
  // Fake timers make the 2 s retry deterministic.
  beforeEach(() => {
    vi.useFakeTimers()
    current = session()
    sent = []
    events = []
    practising = false
    statuses = {}
    replies = {}
    effects = {}
  })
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

    await app.get('main a.button[href="/timing"]').trigger('click')
    await flushPromises()

    expect(app.get('main h1').text()).toBe('Zeitnahme')
    expect(app.get('main .note').text()).toContain('kommen noch nicht in die Ergebnisse')
    expect(app.get('main').text()).toContain('Handy oder Tablet verbinden')
    expect(app.get('main').text()).toContain('Noch keine Zeiten')
  })

  // On race day the start page must lead into the event, not to the phones first.
  it('leads from the overview into the event that is due', async () => {
    vi.setSystemTime(new Date(2027, 9, 9, 12))
    const event = (id: string, day: string, state = 'Planned') => ({ id, name: `Lauf ${id}`, day, state, races: 1, runners: 0 })
    // The practice event has the day it was created on, so it would often be the next one.
    events = [{ ...event('practice', '2027-10-09'), isPractice: true }, event('later', '2027-12-04'), event('closed', '2027-10-09', 'Closed'), event('today', '2027-10-09'), event('past', '2027-05-01')]
    stubServer()
    const { app } = await open()
    const next = () => app.get('.next')
    expect(next().text()).toContain('Lauf today')
    expect(next().get('a').attributes('href')).toBe('/events/today')

    // Nothing to come: the last one may still need its results.
    events = [event('old', '2026-05-01'), event('past', '2027-05-01'), event('closed', '2027-12-01', 'Closed')]
    expect((await open()).app.get('.next').text()).toContain('Lauf past')
    events = []
    expect((await open()).app.get('.next a').attributes('href')).toBe('/events')
    // Somebody who may not create one gets no such step.
    current = session({ rights: ['SeeEvents'] })
    expect((await open()).app.find('.next').exists()).toBe(false)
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

  it('opens the dialog about the program from the menu, never by itself', async () => {
    stubServer()
    const { app } = await open()
    const dialog = () => app.get('dialog[aria-label="Über RunnersDesk"]')
    expect(dialog().attributes('open')).toBeUndefined()

    await app.findAll('#menu button').find((b) => b.text() === 'Über RunnersDesk')!.trigger('click')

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

  it('has a first stop for the Tab key that leads past the navigation', async () => {
    stubServer()
    const { app } = await open()
    const first = app.get('a, button')
    expect(first.text()).toBe('Zum Inhalt')

    await first.trigger('click')

    expect(document.activeElement).toBe(app.get('main').element)
  })

  it('leads an unknown address to the overview', async () => {
    stubServer()

    const { app } = await open('/no/such/page')

    expect(app.get('main h1').text()).toBe('Übersicht')
  })
})

// Proves what somebody sees who is not signed in, has locked the computer or may not do everything (design "Anmeldung").
describe('App, signing in', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    current = session()
    sent = []
    statuses = {}
    replies = {}
    effects = {}
  })
  afterEach(() => {
    vi.useRealTimers()
    document.body.innerHTML = ''
  })

  const lock = () => 'header [aria-label="Sperren"]'

  it('shows a stranger nothing but the page for signing in, also on a deep address, and asks for nothing else', async () => {
    stubServer(undefined, [device()])
    current = without('SignedOut')

    const { app } = await open('/settings/backup')

    expect(app.get('h1').text()).toBe('Anmelden')
    expect(document.title).toBe('Anmelden – RunnersDesk')
    expect(app.text()).toContain('SV Musterdorf')
    expect(app.find('header').exists()).toBe(false)
    expect(vi.mocked(fetch).mock.calls.map(([url]) => url)).toEqual(['/api/session'])
  })

  // Whoever closes the browser before the key is on paper has to come back to it.
  it('asks for the recovery key before anything else', async () => {
    stubServer()
    current = session({ needsRecoveryKey: true })

    const { app } = await open('/timing')

    expect(app.get('h1').text()).toBe('Schlüssel für den Notfall')
    expect(app.find('header').exists()).toBe(false)
  })

  it('signs in with the password alone if there is one user, and opens the page that was asked for', async () => {
    stubServer()
    current = without('SignedOut')
    effects['POST /api/session'] = () => (current = session())
    const { app } = await open('/settings/backup')
    expect(app.find('#user').exists()).toBe(false)
    expect(document.activeElement).toBe(app.get('#password').element)

    await app.get('#password').setValue('läufer mögen warmen tee')
    await app.get('form').trigger('submit')
    await flushPromises()

    expect(sent).toEqual([['POST /api/session', { user: null, password: 'läufer mögen warmen tee' }]])
    expect(app.get('main h1').text()).toBe('Sicherungen')
    expect(document.title).toBe('Sicherungen – RunnersDesk')
    expect(app.get('header strong').text()).toBe('SV Musterdorf')
    // The form is gone, and with it the button that was pressed.
    expect(document.activeElement).toBe(app.get('main').element)
  })

  it('asks for the name with several users and remembers the last one', async () => {
    stubServer()
    current = without('SignedOut', { asksForName: true })
    const first = await open()
    expect(document.activeElement).toBe(first.app.get('#user').element)
    await first.app.get('#user').setValue('Kim')
    await first.app.get('#password').setValue('geheim')
    await first.app.get('form').trigger('submit')
    await flushPromises()
    expect(sent[0][1]).toEqual({ user: 'Kim', password: 'geheim' })
    first.app.unmount()

    const { app } = await open()

    expect((app.get('#user').element as HTMLInputElement).value).toBe('Kim')
    expect(document.activeElement).toBe(app.get('#password').element)
    localStorage.clear()
  })

  it.each([
    [false, 401, 'Das Passwort stimmt nicht.'],
    [true, 401, 'Benutzername oder Passwort stimmt nicht.'],
    [false, 503, 'Die Anmeldung hat nicht geklappt.'],
  ])('says what went wrong (name asked: %s, status %i)', async (asksForName, status, text) => {
    stubServer()
    current = without('SignedOut', { asksForName })
    statuses['POST /api/session'] = status
    const { app } = await open()

    await app.get('#password').setValue('falsch')
    await app.get('form').trigger('submit')
    await flushPromises()

    expect(app.get('[role="alert"]').text()).toContain(text)
    expect(app.get('button[type="submit"]').attributes('disabled')).toBeUndefined()
  })

  it('shows only the way to a backup while the database is damaged', async () => {
    current = without('Damaged', { club: null, canRestore: true })
    stubServer()

    const { app } = await open('/timing')

    expect(app.get('h1').text()).toBe('Die Daten sind beschädigt')
    expect(document.title).toContain('Die Daten sind beschädigt')
    expect(app.find('nav').exists()).toBe(false)
  })

  it.each(['SignedOut', 'NewClub'] as const)('warns on a connection others can read (%s)', async (state) => {
    stubServer()
    current = without(state, { passwordIsExposed: true })
    const { app } = await open()
    expect(app.get('.note').text()).toContain('nicht verschlüsselt')
    app.unmount()

    current = without(state)
    expect((await open()).app.find('.note').exists()).toBe(false)
  })

  // A-113: locked, the computer goes on taking times; everything else is gone.
  it('locks with one click, keeps timing and leaves the settings', async () => {
    stubServer(undefined, [device()])
    effects['DELETE /api/session'] = () => (current = without('Locked'))
    const { app, router } = await open('/settings/backup')
    expect(app.find('.locked').exists()).toBe(false)

    await app.get(lock()).trigger('click')
    await flushPromises()

    expect(sent.map(([request]) => request)).toEqual(['DELETE /api/session'])
    expect(app.get('.locked').text()).toContain('Gesperrt. Zeiten laufen weiter, Namen sind ausgeblendet.')
    expect(router.currentRoute.value.path).toBe('/')
    expect(app.find('header a.backup, header span.backup').exists()).toBe(false)
    expect(app.find(lock()).exists()).toBe(false)
    expect(app.get('header').text()).toContain('1 Gerät verbunden')
    expect(app.get('#menu').text()).not.toMatch(/Einstellungen|Abmelden|Alex/)
    expect(app.get('#menu').text()).toContain('Dunkles Design')

    await router.push('/timing')
    await flushPromises()
    expect(app.get('main').text()).toContain('Gerät 1')
    expect(app.get('main').text()).toContain('Handy oder Tablet verbinden')
    expect(app.get('main').text()).not.toMatch(/Umbenennen|Trennen|Neuer Code/)
    await router.push('/settings/backup')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/')
  })

  // Whoever walks away after the click must not leave everything open without noticing.
  it('says so if locking fails', async () => {
    stubServer()
    statuses['DELETE /api/session'] = 503
    const { app } = await open()

    await app.get(lock()).trigger('click')
    await flushPromises()

    expect(app.get('main [role="alert"]').text()).toContain('dieser Computer ist noch offen')
  })

  // After the move from a laptop, where shorter passwords are enough (ADR 0053).
  it('asks for a longer password before it signs in, and sends both', async () => {
    stubServer()
    current = without('SignedOut', { asksForName: true, minimumPasswordLength: 15 })
    statuses['POST /api/session'] = 403
    replies['POST /api/session'] = { reason: 'NewPasswordNeeded' }
    const { app } = await open()
    await app.get('#user').setValue('Kim')
    await app.get('#password').setValue('warmer tee')
    await app.get('form').trigger('submit')
    await flushPromises()

    expect(app.get('h1').text()).toBe('Wähle ein längeres Passwort')
    expect(app.find('[role="alert"]').exists()).toBe(false)
    expect(app.get('#replacing-reason').text()).toContain('mindestens 15 Zeichen')
    expect(app.find('#password').exists()).toBe(false)
    expect(document.activeElement).toBe(app.get('#new-password').element)

    statuses['POST /api/session'] = 422
    replies['POST /api/session'] = { reason: 'TooShort' }
    await app.get('#new-password').setValue('zu kurz')
    await app.get('form').trigger('submit')
    await flushPromises()
    expect(app.get('[role="alert"]').text()).toContain('mindestens 15 Zeichen')
    expect(app.get('h1').text()).toBe('Wähle ein längeres Passwort')

    delete statuses['POST /api/session']
    delete replies['POST /api/session']
    effects['POST /api/session'] = () => (current = session())
    await app.get('#new-password').setValue('vier Hasen laufen los')
    await app.get('form').trigger('submit')
    await flushPromises()

    expect(sent.map(([, body]) => body)).toEqual([
      { user: 'Kim', password: 'warmer tee' },
      { user: 'Kim', password: 'warmer tee', newPassword: 'zu kurz' },
      { user: 'Kim', password: 'warmer tee', newPassword: 'vier Hasen laufen los' },
    ])
    expect(app.get('main h1').text()).toBe('Übersicht')
    localStorage.clear()
  })

  it.each([
    ['back by hand', null],
    // Somebody has changed the old password meanwhile.
    ['password no longer right', 401],
    ['password replaced in the same moment', 404],
  ])('returns from the longer password to the sign-in (%s)', async (_, status) => {
    stubServer()
    current = without('SignedOut')
    statuses['POST /api/session'] = 403
    replies['POST /api/session'] = { reason: 'NewPasswordNeeded' }
    const { app } = await open()
    await app.get('#password').setValue('warmer tee')
    await app.get('form').trigger('submit')
    await flushPromises()
    await app.get('#new-password').setValue('vier Hasen laufen los')

    if (status) {
      statuses['POST /api/session'] = status
      await app.get('form').trigger('submit')
    } else await app.findAll('button').find((b) => b.text() === 'Zurück')!.trigger('click')
    await flushPromises()

    expect(app.get('h1').text()).toBe('Anmelden')
    expect(document.activeElement).toBe(app.get('#password').element)
    expect(app.find('[role="alert"]').exists()).toBe(status !== null)
    // What was typed there does not come back.
    statuses['POST /api/session'] = 403
    await app.get('form').trigger('submit')
    await flushPromises()
    expect((app.get('#new-password').element as HTMLInputElement).value).toBe('')
  })

  it('asks for a longer password in the dialog as well, and starts from the beginning the next time', async () => {
    stubServer()
    current = without('Locked')
    statuses['POST /api/session'] = 403
    replies['POST /api/session'] = { reason: 'NewPasswordNeeded' }
    const { app } = await open()
    const dialog = () => app.get('dialog[aria-labelledby="unlock-title"]')
    await app.get('.locked button').trigger('click')
    await flushPromises()
    await dialog().get('#password').setValue('warmer tee')
    await dialog().get('form').trigger('submit')
    await flushPromises()
    expect(dialog().get('h2').text()).toBe('Wähle ein längeres Passwort')
    expect(dialog().find('#new-password').exists()).toBe(true)

    // As with the Escape key.
    ;(dialog().element as HTMLDialogElement).close()
    await flushPromises()
    await app.get('.locked button').trigger('click')
    await flushPromises()

    expect(dialog().get('h2').text()).toBe('Entsperren')
    expect((dialog().get('#password').element as HTMLInputElement).value).toBe('')
  })

  it('unlocks in a dialog, which forgets a typed password when it is closed', async () => {
    stubServer()
    current = without('Locked')
    effects['POST /api/session'] = () => (current = session())
    const { app } = await open('/timing')
    const dialog = () => app.get('dialog[aria-labelledby="unlock-title"]')

    await app.get('.locked button').trigger('click')
    await flushPromises()
    expect(dialog().attributes('open')).toBeDefined()
    await dialog().get('#password').setValue('halb getippt')
    await dialog().get('button[type="button"]').trigger('click')
    await flushPromises()
    expect(dialog().attributes('open')).toBeUndefined()
    expect((dialog().get('#password').element as HTMLInputElement).value).toBe('')

    await app.get('.locked button').trigger('click')
    await flushPromises()
    await dialog().get('#password').setValue('richtig')
    await dialog().get('form').trigger('submit')
    await flushPromises()

    expect(sent.at(-1)).toEqual(['POST /api/session', { user: null, password: 'richtig' }])
    expect(app.find('.locked').exists()).toBe(false)
    expect(app.find('dialog[aria-labelledby="unlock-title"]').exists()).toBe(false)
    expect(app.get('main h1').text()).toBe('Zeitnahme')
    expect(app.find('header a.backup').exists()).toBe(true)
  })

  it('shows in the menu who is signed in, leads to the settings and signs out', async () => {
    stubServer()
    current = session({ tasks: ['Administration', 'Future'] })
    effects['DELETE /api/known-browser'] = () => (current = without('SignedOut'))
    const { app, router } = await open()
    expect(app.get('#menu .who').text()).toContain('Alex')
    expect(app.get('#menu .who').text()).toContain('Vereinsverwaltung, Future')
    await app.get('#menu a').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/settings/backup')

    await app.findAll('#menu button').find((b) => b.text() === 'Abmelden')!.trigger('click')
    await flushPromises()

    expect(app.get('h1').text()).toBe('Anmelden')
  })

  // Tasks that come later see the state of the backup, but have no page for it.
  it('shows only what the rights allow', async () => {
    stubServer(undefined, [device()], 0, backups({ copyDue: true }))
    current = session({ tasks: ['Results'], rights: ['SeeBackups'] })

    const { app, router } = await open('/settings/backup')

    expect(router.currentRoute.value.path).toBe('/')
    expect(app.get('header span.backup').text()).toBe('Noch nicht gesichert')
    expect(app.find('#menu a').exists()).toBe(false)
    expect(app.get('main').text()).toContain('Nichts zu tun.')
  })

  it.each(['SessionChanged', 'EventsStored'])('notices that somebody locked in another window (%s)', async (message) => {
    stubServer()
    const { app, messages } = await open()
    current = without('Locked')
    const answered = vi.mocked(fetch).getMockImplementation()!
    if (message === 'EventsStored') {
      vi.mocked(fetch).mockImplementation((url, init) => (url === '/api/timing/events' ? answer({}, { status: 401 }) : answered(url, init)))
    }

    messages[message]()
    await vi.advanceTimersByTimeAsync(1000)
    await flushPromises()

    expect(app.find('.locked').exists()).toBe(true)
  })

  // A restarted server has forgotten who was signed in. Which way the page finds back to it depends on the moment: the
  // connection comes back by itself, or it is closed for good and started anew after five seconds.
  it.each([['reconnected', 0], ['closed', 5000]])('notices a restart of the server (connection %s)', async (event, wait) => {
    stubServer()
    const { app, messages } = await open()
    current = without('Locked')

    messages[event]()
    await vi.advanceTimersByTimeAsync(wait)
    await flushPromises()

    expect(app.find('.locked').exists()).toBe(true)
  })

  // Otherwise the last times stay on the screen and look as if nobody crossed the line any more.
  it.each(['/', '/timing'])('says on %s that the server is away, until the connection is back', async (address) => {
    stubServer()
    const { app, messages } = await open(address)
    const away = () => app.findAll('[role="alert"]').some((alert) => alert.text().includes('Keine Verbindung zum Server'))
    expect(away()).toBe(false)

    messages.reconnecting()
    await flushPromises()
    expect(away()).toBe(true)

    messages.reconnected()
    await flushPromises()
    expect(away()).toBe(false)

    // Closed for good; the page starts a new connection after five seconds.
    messages.closed()
    await flushPromises()
    expect(away()).toBe(true)
    await vi.advanceTimersByTimeAsync(5000)
    expect(away()).toBe(false)
  })

  it('says that the server is away while the first connection fails', async () => {
    stubServer()
    let up = false
    const { app } = await open('/', () => (up ? Promise.resolve() : Promise.reject(new Error('refused'))))
    expect(app.get('[role="alert"]').text()).toContain('Keine Verbindung zum Server')

    up = true
    await vi.advanceTimersByTimeAsync(5000)
    expect(app.find('[role="alert"]').exists()).toBe(false)
  })

  it('says that the server is away if only the session cannot be asked for', async () => {
    stubServer()
    const { app } = await open()
    const answered = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation((url, init) => (url === '/api/session' ? Promise.reject(new TypeError('Failed to fetch')) : answered(url, init)))

    await vi.advanceTimersByTimeAsync(60_000)

    expect(app.get('[role="alert"]').text()).toContain('Keine Verbindung zum Server')
  })

  // The button that was clicked is gone afterwards, and the keyboard would start at the top again.
  it('moves the focus to the page after locking and unlocking', async () => {
    stubServer()
    const { app } = await open()
    const lock = app.get('[aria-label="Sperren"]')
    ;(lock.element as HTMLElement).focus()
    effects['DELETE /api/session'] = () => (current = without('Locked'))
    await lock.trigger('click')
    await flushPromises()
    expect(document.activeElement).toBe(app.get('main').element)

    await app.get('.locked button').trigger('click')
    await flushPromises()
    const field = app.get('dialog #password')
    ;(field.element as HTMLElement).focus()
    effects['POST /api/session'] = () => (current = session())
    await field.setValue('läufer mögen warmen tee')
    await app.get('dialog form').trigger('submit')
    await flushPromises()
    expect(app.find('.locked').exists()).toBe(false)
    expect(document.activeElement).toBe(app.get('main').element)
  })

  it('leaves the focus where somebody is working when another window locks', async () => {
    stubServer()
    const { app, messages } = await open()
    const menu = app.get('.menu').element as HTMLElement
    menu.focus()
    current = without('Locked')
    messages.SessionChanged()
    await flushPromises()
    expect(app.find('.locked').exists()).toBe(true)
    expect(document.activeElement).toBe(menu)
  })

  // "Nichts zu tun" would hide that nobody knows whether the data are safe.
  it.each([
    ['somebody who looks after the backups', session(), true],
    ['somebody who cannot do anything about it', session({ tasks: ['Results'], rights: ['ManageDevices', 'SeeBackups'] }), false],
  ])('does not say that nothing is to do while the backups are unknown to %s', async (_, person, expected) => {
    current = person
    stubServer(undefined, [device()])
    const answered = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation((url, init) => (url === '/api/backups' ? answer({}, { status: 500 }) : answered(url, init)))

    const { app } = await open()

    expect(app.get('main').text().includes('Die Sicherungen konnten nicht geladen werden')).toBe(expected)
    expect(app.get('main').text().includes('Nichts zu tun')).toBe(!expected)
  })

  // The session ends 12 hours after the last page was closed, so an open one has to report.
  it('tells the server every minute that the page is open, until it is closed', async () => {
    stubServer()
    const { app } = await open()
    const asked = () => vi.mocked(fetch).mock.calls.filter(([url]) => url === '/api/session').length
    expect(asked()).toBe(1)
    await vi.advanceTimersByTimeAsync(180_000)
    expect(asked()).toBe(4)

    app.unmount()
    await vi.advanceTimersByTimeAsync(180_000)

    expect(asked()).toBe(4)
  })

  it('says that the server is away before it knows anything, and goes on by itself', async () => {
    stubServer()
    const answered = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation(() => answer({}, { status: 503 }))
    const { app } = await open()
    expect(app.get('[role="alert"]').text()).toContain('Keine Verbindung zum Server')

    vi.mocked(fetch).mockImplementation(answered)
    await vi.advanceTimersByTimeAsync(2000)
    await flushPromises()

    expect(app.get('main h1').text()).toBe('Übersicht')
  })

  // Proves the way of an invited person (design "Anmeldung", "Benutzer").
  it.each([
    ['NewClub', '/'],
    ['SignedOut', '/'],
    ['SignedOut', '/forgot'],
    ['Locked', '/invite#abc'],
  ] as const)('asks for no password where the server takes none (%s at %s)', async (state, address) => {
    current = without(state, { needsHttps: true })
    stubServer()

    const { app } = await open(address)

    expect(app.get('h1').text()).toBe('Hier fehlt die sichere Verbindung')
    expect(document.title).toContain('Hier fehlt die sichere Verbindung')
    expect(app.find('input').exists()).toBe(false)
    expect(sent).toEqual([])
  })

  it('still shows the times on a locked computer without HTTPS, but cannot unlock it', async () => {
    current = without('Locked', { needsHttps: true })
    stubServer()

    const { app } = await open('/timing')

    expect(app.get('h1').text()).toBe('Zeitnahme')
    expect(app.find('#password').exists()).toBe(false)
    expect(app.text()).toContain('Deshalb nimmt dieser Server hier keines an.')
  })

  it.each([
    ['http:', '', 'https://lauf.example/invite#abc', 'Klappt das nicht'],
    // Without a proxy there is no HTTPS on the port of the server.
    ['http:', '5080', null, 'die mit https:// beginnt. Kennst du sie nicht'],
    ['https:', '', null, 'ASPNETCORE_FORWARDEDHEADERS_ENABLED=true'],
  ])('says what helps at an address with %s and port „%s“', async (protocol, port, link, text) => {
    current = without('SignedOut', { needsHttps: true })
    stubServer()
    vi.stubGlobal('location', { protocol, port, href: `${protocol}//lauf.example${port && ':' + port}/invite#abc` })

    const { app } = await open()
    vi.unstubAllGlobals()

    expect(app.find('a.primary').exists() ? app.get('a.primary').attributes('href') : null).toBe(link)
    expect(app.text()).toContain(text)
  })

  it('says that somebody has to wait after too many attempts', async () => {
    current = without('SignedOut')
    statuses['POST /api/session'] = 429
    stubServer()
    const { app } = await open()

    await app.get('form').trigger('submit')
    await flushPromises()

    expect(app.get('[role="alert"]').text()).toContain('Bitte warte eine Minute')
  })

  it.each(['SignedOut', 'Locked'] as const)('lets an invited person choose a password on a browser that is %s', async (state) => {
    stubServer()
    current = without(state)
    replies['POST /api/invitation'] = { club: 'SV Musterdorf', user: 'Kim' }
    effects['PUT /api/invitation'] = () => (current = session({ user: 'Kim', tasks: ['Results'], rights: ['ManageDevices', 'SeeBackups'] }))
    const { app, router } = await open('/invite#geheim')
    expect(app.get('h1').text()).toBe('Hallo Kim')
    expect(app.find('header').exists()).toBe(false)
    expect(document.title).toBe('Passwort festlegen – RunnersDesk')

    await app.get('#new-password').setValue('kim rennt gern im regen')
    await app.get('form').trigger('submit')
    await flushPromises()

    expect(sent).toEqual([
      ['POST /api/invitation', { secret: 'geheim' }],
      ['PUT /api/invitation', { secret: 'geheim', password: 'kim rennt gern im regen' }],
    ])
    expect(router.currentRoute.value.fullPath).toBe('/')
    expect(app.get('.who').text()).toContain('Kim')
    expect(app.text()).not.toContain('ist festgelegt')
  })

  it('goes back to the users after somebody has chosen a password at the computer of another person', async () => {
    stubServer()
    replies['POST /api/invitation'] = { club: 'SV Musterdorf', user: 'Kim' }
    const { app, router } = await open('/invite#geheim')

    await app.get('#new-password').setValue('kim rennt gern im regen')
    await app.get('form').trigger('submit')
    await flushPromises()

    expect(router.currentRoute.value.fullPath).toBe('/settings/users')
    expect(app.text()).toContain('Das Passwort für Kim ist festgelegt.')
  })

  it.each([
    ['POST /api/invitation', 404, 'Dieser Link gilt nicht mehr.'],
    ['POST /api/invitation', 500, 'Das hat nicht geklappt.'],
    ['PUT /api/invitation', 404, 'Dieser Link gilt nicht mehr.'],
    ['PUT /api/invitation', 422, 'wird sehr oft benutzt'],
    ['PUT /api/invitation', 500, 'Das hat nicht geklappt.'],
  ])('says what is wrong with an invitation after %s gives %i', async (request, status, text) => {
    stubServer()
    current = without('SignedOut')
    replies['POST /api/invitation'] = { club: 'SV Musterdorf', user: 'Kim' }
    statuses[request] = status
    if (status === 422) replies[request] = { reason: 'Common' }
    const { app, router } = await open('/invite#geheim')

    if (request.startsWith('PUT')) await app.get('form').trigger('submit')
    await flushPromises()

    expect(app.get('[role="alert"]').text()).toContain(text)
    expect(router.currentRoute.value.fullPath).toBe('/invite#geheim')
  })

  it('takes over another link that is opened in the same window', async () => {
    stubServer()
    current = without('SignedOut')
    statuses['POST /api/invitation'] = 404
    const { app, router } = await open('/invite#alt')

    statuses = {}
    replies['POST /api/invitation'] = { club: 'SV Musterdorf', user: 'Kim' }
    await router.push('/invite#neu')
    await flushPromises()

    expect(sent.at(-1)).toEqual(['POST /api/invitation', { secret: 'neu' }])
    expect(app.get('h1').text()).toBe('Hallo Kim')
  })

  it('does not ask for an invitation while the club is not set up', async () => {
    stubServer()
    current = without('NewClub', { club: null })
    const { app } = await open('/invite#geheim')
    expect(app.get('h1').text()).toBe('Willkommen')
    expect(sent).toEqual([])
  })

  // The key replaces the password of one of the people who run the club, and a new key has to be printed.
  it('opens the club again with the key for the emergency', async () => {
    stubServer()
    current = without('SignedOut', { asksForName: true })
    replies['POST /api/recovery'] = [{ id: 'a', name: 'Alex' }, { id: 'r', name: 'Robin' }]
    effects['PUT /api/recovery'] = () => (current = session({ user: 'Robin', needsRecoveryKey: true }))
    const { app, router } = await open()
    await app.findAll('a').find((link) => link.text() === 'Passwort vergessen?')!.trigger('click')
    await flushPromises()
    expect(app.get('h1').text()).toBe('Passwort vergessen')

    await app.get('#key').setValue('7kq2 m9xd')
    await app.get('form').trigger('submit')
    await flushPromises()
    await app.get('#administrator').setValue('r')
    await app.get('#new-password').setValue('ein ganz neues passwort')
    await app.get('form').trigger('submit')
    await flushPromises()

    expect(sent.slice(0, 2)).toEqual([
      ['POST /api/recovery', { key: '7kq2 m9xd' }],
      ['PUT /api/recovery', { key: '7kq2 m9xd', userId: 'r', password: 'ein ganz neues passwort' }],
    ])
    expect(router.currentRoute.value.path).toBe('/')
    expect(app.get('h1').text()).toBe('Schlüssel für den Notfall')
  })

  it.each([
    [422, 'Mistyped', 'steckt ein Tippfehler'],
    [422, 'Outdated', 'gibt inzwischen einen neueren'],
    [500, '', 'Das hat nicht geklappt.'],
  ])('says what is wrong with the key: %i %s', async (status, reason, text) => {
    stubServer()
    current = without('Locked')
    statuses['POST /api/recovery'] = status
    replies['POST /api/recovery'] = { reason }
    const { app } = await open('/forgot')

    await app.get('form').trigger('submit')
    await flushPromises()

    expect(app.get('[role="alert"]').text()).toContain(text)
    expect(app.find('#new-password').exists()).toBe(false)
  })

  it('changes the password from the menu', async () => {
    stubServer()
    const { app } = await open()
    const dialog = app.get('[aria-labelledby="password-title"]')
    const openDialog = () => app.findAll('#menu button').find((button) => button.text() === 'Passwort ändern')!.trigger('click')
    await openDialog()
    await flushPromises()
    expect((dialog.element as HTMLDialogElement).open).toBe(true)

    statuses['PUT /api/password'] = 422
    replies['PUT /api/password'] = { reason: 'WrongPassword' }
    await dialog.get('#current-password').setValue('alt')
    await dialog.get('#new-password').setValue('ein ganz neues passwort')
    await dialog.get('form').trigger('submit')
    await flushPromises()
    expect(dialog.get('[role="alert"]').text()).toBe('Das bisherige Passwort stimmt nicht.')

    statuses = {}
    replies = {}
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(sent.at(-1)).toEqual(['PUT /api/password', { current: 'alt', password: 'ein ganz neues passwort' }])
    expect((dialog.element as HTMLDialogElement).open).toBe(false)
    expect(app.text()).toContain('Dein neues Passwort gilt ab jetzt.')
    // Somebody else at this computer must not find it.
    expect((dialog.get('#current-password').element as HTMLInputElement).value).toBe('')
    expect((dialog.get('#new-password').element as HTMLInputElement).value).toBe('')
  })

  it.each([
    ['Rules', 'passt nicht mehr zu den Regeln'],
    ['Age', 'schon lange'],
  ])('asks for a new password after signing in (%s) and lets the person put it off', async (reason, text) => {
    stubServer()
    current = without('Locked')
    effects['POST /api/session'] = () => (current = session())
    replies['POST /api/session'] = { newPassword: reason }
    const { app } = await open()
    const dialog = () => app.get<HTMLDialogElement>('dialog[aria-labelledby="password-title"]')
    const unlock = async () => {
      await app.get('.locked button').trigger('click')
      await flushPromises()
      await app.get('#password').setValue('altes Passwort')
      await app.get('dialog form').trigger('submit')
      await flushPromises()
    }

    await unlock()
    expect(dialog().element.open).toBe(true)
    expect(dialog().get('.note').text()).toContain(text)
    const later = dialog().get('.form-actions button[type="button"]')
    expect(later.text()).toBe('Später')
    await later.trigger('click')
    expect(dialog().element.open).toBe(false)
    // Whoever opens it from the menu now has decided so alone.
    await app.findAll('#menu button').find((b) => b.text() === 'Passwort ändern')!.trigger('click')
    await flushPromises()
    expect(dialog().find('.note').exists()).toBe(false)
    expect(dialog().text()).toContain('Abbrechen')

    // It comes back with the next sign-in, and no longer once the password is fine.
    current = without('Locked')
    window.dispatchEvent(new Event('focus'))
    await flushPromises()
    await unlock()
    expect(dialog().element.open).toBe(true)
    current = without('Locked')
    window.dispatchEvent(new Event('focus'))
    await flushPromises()
    delete replies['POST /api/session']
    await unlock()
    expect(dialog().element.open).toBe(false)
  })

  it('does not ask the next person for a new password after somebody has locked in another window', async () => {
    stubServer()
    current = without('Locked')
    effects['POST /api/session'] = () => (current = session())
    replies['POST /api/session'] = { newPassword: 'Rules' }
    const { app, messages } = await open()
    await app.get('.locked button').trigger('click')
    await flushPromises()
    await app.get('#password').setValue('altes Passwort')
    await app.get('dialog form').trigger('submit')
    await flushPromises()
    expect(app.get('dialog[aria-labelledby="password-title"]').text()).toContain('passt nicht mehr')

    current = without('Locked')
    messages.SessionChanged()
    await flushPromises()
    current = session({ user: 'Kim' })
    messages.SessionChanged()
    await flushPromises()

    const dialog = app.get<HTMLDialogElement>('dialog[aria-labelledby="password-title"]')
    expect(dialog.element.open).toBe(false)
    expect(dialog.text()).not.toContain('passt nicht mehr')
  })

  it('does not leave the question to the next person when it missed the lock in between', async () => {
    stubServer()
    current = without('Locked')
    effects['POST /api/session'] = () => (current = session())
    replies['POST /api/session'] = { newPassword: 'Age' }
    const { app, messages } = await open()
    await app.get('.locked button').trigger('click')
    await flushPromises()
    await app.get('#password').setValue('altes Passwort')
    await app.get('dialog form').trigger('submit')
    await flushPromises()
    expect(app.get<HTMLDialogElement>('dialog[aria-labelledby="password-title"]').element.open).toBe(true)

    current = session({ user: 'Kim' })
    messages.SessionChanged()
    await flushPromises()

    expect(app.get<HTMLDialogElement>('dialog[aria-labelledby="password-title"]').element.open).toBe(false)
  })

  it('shows a locked computer the code for connecting only if the club allows it', async () => {
    stubServer()
    current = without('Locked')
    const { app } = await open('/timing')
    // The test has no network, so the code itself does not show.
    expect(app.text()).toContain('Kein Netzwerk gefunden')

    current = without('Locked', { mayConnectDevices: false })
    window.dispatchEvent(new Event('focus'))
    await flushPromises()

    expect(app.text()).not.toContain('Kein Netzwerk gefunden')
    expect(app.text()).toContain('Neue Geräte verbindet hier nur, wer angemeldet ist.')
    expect(app.text()).toContain('Eingegangene Zeiten')
  })

  it('leads from the users to the rules for passwords, and only people who manage users', async () => {
    stubServer()
    const { app, router } = await open('/settings/users')
    await app.findAll('.settings a').find((a) => a.text() === 'Passwörter und Sperren')!.trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/settings/users/rules')
    expect(app.get('main h1').text()).toBe('Passwörter und Sperren')

    current = session({ rights: ['ManageDevices', 'SeeBackups', 'ManageBackups'] })
    window.dispatchEvent(new Event('focus'))
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/')
  })

  it('offers no change of the password while locked', async () => {
    stubServer()
    current = without('Locked')
    const { app } = await open()
    expect(app.get('#menu').text()).not.toContain('Passwort ändern')
  })

  // Inside an event everything is about this event; its name leads back to the others.
  it('shows the open event in the header and the way through it on the left', async () => {
    stubServer()
    const { app, router } = await open('/events')
    expect(app.findAll('header ~ nav a').map((link) => link.text())).toEqual(['Übersicht', 'Veranstaltungen', 'Zeitnahme'])
    expect(app.get('header strong').text()).toBe('SV Musterdorf')

    await router.push('/events/e1')
    await flushPromises()

    expect(app.findAll('header ~ nav a').map((link) => link.text())).toEqual(['Übersicht', 'Vorbereiten', 'Anmeldung', 'Zeiten', 'Ergebnisse', 'Abschluss'])
    expect(app.findAll('nav [aria-current="page"]').map((link) => link.text())).toEqual(['Übersicht'])
    expect(app.get('header a.event').text()).toBe('Herbstlauf 2027')
    expect(document.title).toBe('Übersicht – RunnersDesk')

    await router.push('/events/e1/prepare')
    await flushPromises()
    expect(app.findAll('nav [aria-current="page"]').map((link) => link.text())).toEqual(['Vorbereiten'])

    await app.get('header a.event').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.path).toBe('/events')
    expect(app.find('header a.event').exists()).toBe(false)
  })

  it('marks the registrations on the left on each of their pages', async () => {
    stubServer()
    const { app, router } = await open('/events/e1/registrations')
    for (const page of ['/events/e1/registrations', '/events/e1/registrations/new', '/events/e1/registrations/file', '/events/e1/registrations/numbers']) {
      await router.push(page)
      await flushPromises()
      expect(app.findAll('nav [aria-current="page"]').map((link) => link.text())).toEqual(['Anmeldung'])
    }
  })

  // The overview only leads there while times are missing. A wrong start is often noticed once everybody has one.
  it('leads to the times at any point, but only those who may take them over', async () => {
    stubServer()
    const { app, router } = await open('/events/e1/times/file')
    const link = () => app.findAll('header ~ nav a').find((one) => one.text() === 'Zeiten')
    expect(link()?.attributes('href')).toBe('/events/e1/times/file')
    expect(app.findAll('nav [aria-current="page"]').map((one) => one.text())).toEqual(['Zeiten'])
    await router.push('/events/e1/times/open')
    await flushPromises()
    expect(app.findAll('nav [aria-current="page"]').map((one) => one.text())).toEqual(['Zeiten'])
    app.unmount()

    current = session({ rights: ['SeeEvents', 'SeeRegistrations', 'ManageRegistrations'] })
    const desk = await open('/events/e1')
    expect(desk.app.findAll('header ~ nav a').map((one) => one.text())).toEqual(['Übersicht', 'Vorbereiten', 'Anmeldung', 'Ergebnisse'])
  })

  it('leads to the runners, but only those who may see them', async () => {
    stubServer()
    current = session({ rights: ['SeeEvents', 'ManageRunners'] })
    const { app, router } = await open('/runners')
    for (const page of ['/runners', '/runners/a']) {
      await router.push(page)
      await flushPromises()
      expect(app.findAll('nav [aria-current="page"]').map((link) => link.text())).toEqual(['Läufer'])
    }
    app.unmount()

    current = session({ rights: ['SeeEvents'] })
    const other = await open('/runners/a')
    expect(other.router.currentRoute.value.path).toBe('/')
    expect(other.app.findAll('nav a').map((link) => link.text())).not.toContain('Läufer')
  })

  it.each(['/runners/tidy', '/settings/runners'])('opens %s only for those who may delete people', async (address) => {
    stubServer()
    current = session({ rights: ['ManageRunners', 'DeleteRunners', 'ManageBackups'] })
    const { app, router } = await open(address)
    expect(router.currentRoute.value.path).toBe(address)
    app.unmount()

    current = session({ rights: ['SeeEvents', 'ManageRunners', 'ManageBackups'] })
    const other = await open(address)
    expect(other.router.currentRoute.value.path).toBe('/')
  })

  it('opens the clubs of the runners only for those who may join them', async () => {
    stubServer()
    current = session({ rights: ['ManageRunners', 'ManageTeams'] })
    const { app, router } = await open('/runners/clubs')
    expect(router.currentRoute.value.path).toBe('/runners/clubs')
    expect(app.get('main h1').text()).toBe('Vereine')
    expect(app.findAll('nav [aria-current="page"]').map((link) => link.text())).toEqual(['Läufer'])
    app.unmount()

    current = session({ rights: ['ManageRunners', 'DeleteRunners'] })
    expect((await open('/runners/clubs')).router.currentRoute.value.path).toBe('/')
  })

  it.each(['', '/prepare', '/registrations', '/results'])('says that nobody is real on the page %s of the practice event only', async (page) => {
    practising = true
    stubServer()
    const { app, router } = await open(`/events/e1${page}`)
    expect(app.get('main .practice').text()).toContain('Übung. Alle Läufer sind erfunden.')
    await router.push('/events')
    await flushPromises()
    expect(app.find('.practice').exists()).toBe(false)
    app.unmount()

    practising = false
    expect((await open(`/events/e1${page}`)).app.find('.practice').exists()).toBe(false)
  })

  it('shows the logo of the club next to the mark, and its name for screen readers where it is not written', async () => {
    current = session({ logo: 'l1', rights: ['ManageClub', 'SeeEvents', 'ManageBackups'] })
    const { app, router } = await open('/settings/club')
    expect(router.currentRoute.value.path).toBe('/settings/club')
    expect(app.get('header img').attributes()).toMatchObject({ src: '/api/club/logo?l1', alt: '' })

    await router.push('/events/e1')
    await flushPromises()
    expect(app.get('header img').attributes('alt')).toBe('SV Musterdorf')
  })

  it('shows no picture without a logo, and the page of the club only to those who may change it', async () => {
    current = session({ logo: null, rights: ['ManageBackups'] })
    const { app, router } = await open('/settings/club')
    expect(app.find('header img').exists()).toBe(false)
    expect(router.currentRoute.value.path).toBe('/')
  })

  it('keeps the certificates open in the settings while somebody designs one, and shows them only to those who may', async () => {
    current = session({ rights: ['ManageCertificates', 'ManageBackups'] })
    const { app, router } = await open('/settings/certificates/d1')
    expect(router.currentRoute.value.path).toBe('/settings/certificates/d1')
    expect(app.findAll('.settings nav .area.open').map((one) => one.text())).toEqual(['Urkunden'])
    app.unmount()

    current = session({ rights: ['ManageBackups'] })
    const list = await open('/settings/certificates')
    expect(list.router.currentRoute.value.path).toBe('/')
    list.app.unmount()
    expect((await open('/settings/certificates/d1')).router.currentRoute.value.path).toBe('/')
  })

  it('keeps the age classes open in the settings while somebody edits some, and shows them only to those who may', async () => {
    current = session({ rights: ['ManageAgeClasses', 'ManageBackups'] })
    const { app, router } = await open('/settings/age-classes/a1')
    expect(router.currentRoute.value.path).toBe('/settings/age-classes/a1')
    expect(app.findAll('.settings nav .area.open').map((one) => one.text())).toEqual(['Altersklassen'])
    app.unmount()

    current = session({ rights: ['ManageBackups', 'ManageCertificates'] })
    const list = await open('/settings/age-classes')
    expect(list.router.currentRoute.value.path).toBe('/')
    list.app.unmount()
    expect((await open('/settings/age-classes/a1')).router.currentRoute.value.path).toBe('/')
  })

  it('opens the setting for practising only for those who may create events', async () => {
    stubServer()
    const { app, router } = await open('/settings/practice')
    expect(router.currentRoute.value.path).toBe('/settings/practice')
    expect(app.get<HTMLInputElement>('#practice-offered').element.checked).toBe(true)
    app.unmount()

    current = session({ rights: ['SeeEvents', 'ManageBackups'] })
    expect((await open('/settings/practice')).router.currentRoute.value.path).toBe('/')
  })

  it('keeps the page for typing away from somebody who only sees registrations', async () => {
    stubServer()
    current = session({ tasks: ['Results'], rights: ['SeeEvents', 'SeeRegistrations'] })
    const { router } = await open('/events/e1/registrations')
    expect(router.currentRoute.value.path).toBe('/events/e1/registrations')
    await router.push('/events/e1/registrations/new')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/')
  })

  it('leads back to the page after unlocking, but only the same person who has not gone on', async () => {
    stubServer()
    effects['DELETE /api/session'] = () => (current = without('Locked'))
    const { app, router } = await open('/events/e1/prepare?only=number')
    const lockAndUnlock = async (user: string, meanwhile?: string) => {
      await app.get('button[aria-label="Sperren"]').trigger('click')
      await flushPromises()
      expect(router.currentRoute.value.path).toBe('/')
      if (meanwhile) await router.push(meanwhile)
      current = session({ user })
      window.dispatchEvent(new Event('focus'))
      await flushPromises()
    }

    await lockAndUnlock('Alex')
    expect(router.currentRoute.value.fullPath).toBe('/events/e1/prepare?only=number')
    await lockAndUnlock('Alex', '/timing')
    expect(router.currentRoute.value.path).toBe('/timing')
    await router.push('/events/e1/prepare')
    await lockAndUnlock('Robin')
    expect(router.currentRoute.value.path).toBe('/')
  })

  // Otherwise it covers the fields of the next page, and on a locked computer it could name somebody.
  it('takes a message away with its page and when somebody locks', async () => {
    stubServer()
    const { app, router } = await open('/events/e1/prepare')
    const say = async () => {
      await app.findAll('button').find((one) => one.text() === 'Veranstaltung löschen')!.trigger('click')
      await app.findAll('dialog[open] button').find((one) => one.text() === 'Löschen')!.trigger('click')
      await flushPromises()
    }
    await say()
    // The message about the change that has led to this page.
    expect(router.currentRoute.value.path).toBe('/events')
    expect(app.get('.message').text()).toContain('„Herbstlauf 2027“ ist gelöscht.')
    await router.push('/timing')
    expect(app.find('.message').exists()).toBe(false)

    await router.push('/events/e1/prepare')
    await flushPromises()
    await say()
    effects['DELETE /api/session'] = () => (current = without('Locked'))
    await app.get('button[aria-label="Sperren"]').trigger('click')
    await flushPromises()
    expect(app.find('.message').exists()).toBe(false)
  })

  // Whoever looks away for a moment must still learn that something was not stored.
  it('lets a message go away by itself, but not the one about a failure', async () => {
    stubServer()
    const { app, router } = await open('/events/e1/prepare')
    const stubbed = fetch
    vi.stubGlobal('fetch', async (url: string, init?: RequestInit) => {
      if (init?.method !== 'PATCH') return stubbed(url, init)
      // The answer comes only after the page was left.
      await new Promise((resolve) => setTimeout(resolve, 1000))
      return new Response(null, { status: 500 })
    })
    await app.get('#event-name').setValue('Winterlauf')
    await router.push('/timing')
    await vi.advanceTimersByTimeAsync(1000)
    const failure = app.get('.message').text()
    expect(failure).toContain('konnte nicht gespeichert werden')
    await vi.advanceTimersByTimeAsync(60_000)
    expect(app.get('.message').text()).toBe(failure)

    await router.push('/events/e1/prepare')
    await flushPromises()
    await app.findAll('button').find((one) => one.text() === 'Veranstaltung löschen')!.trigger('click')
    await app.findAll('dialog[open] button').find((one) => one.text() === 'Löschen')!.trigger('click')
    await flushPromises()
    expect(app.get('.message').text()).toContain('ist gelöscht')
    await vi.advanceTimersByTimeAsync(10_000)
    expect(app.find('.message').exists()).toBe(false)
  })

  it('hides the event when somebody locks', async () => {
    stubServer()
    effects['DELETE /api/session'] = () => (current = without('Locked'))
    const { app, router } = await open('/events/e1/prepare')
    expect(app.get('header').text()).toContain('Herbstlauf 2027')

    await app.get('button[aria-label="Sperren"]').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.path).toBe('/')
    expect(app.text()).not.toContain('Herbstlauf 2027')
    expect(app.findAll('header ~ nav a').map((link) => link.text())).toEqual(['Übersicht', 'Zeitnahme'])
  })

  it('explains the tasks in the help of the users', async () => {
    stubServer()
    const { app } = await open('/settings/users')
    expect(app.get('#help').text()).toContain('MeldestelleAnmeldungen aufnehmen')
    expect(app.get('.settings nav [aria-current="page"]').text()).toBe('Benutzer')
  })

  it('keeps the users away from somebody who may not manage them', async () => {
    stubServer()
    current = session({ tasks: ['Results'], rights: ['ManageDevices', 'SeeBackups'] })
    const { router } = await open('/settings/users')
    expect(router.currentRoute.value.path).toBe('/')
  })
})

/** The entry for ending RunnersDesk in the menu. */
const quitEntry = (app: Awaited<ReturnType<typeof open>>['app']) => app.findAll('#menu button').find((button) => button.text() === 'RunnersDesk beenden')

// Proves that RunnersDesk can be ended without the symbol near the clock, and that nothing asks for the server afterwards.
describe('App, ending RunnersDesk', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    current = session({ canQuit: true })
    activeDevices = 0
    sent = []
    statuses = {}
    replies = {}
    effects = {}
  })
  afterEach(() => {
    vi.useRealTimers()
    document.body.innerHTML = ''
  })

  it('offers it only where the server allows it', async () => {
    stubServer()
    current = session({ canQuit: false })
    const { app } = await open()

    expect(app.findAll('#menu button').length).toBeGreaterThan(0)
    expect(quitEntry(app)).toBeUndefined()
  })

  it('ends at once without devices, says so and asks the server for nothing any more', async () => {
    stubServer()
    const { app } = await open()

    await quitEntry(app)!.trigger('click')
    await flushPromises()

    expect(sent).toEqual([['POST /api/quit', undefined]])
    expect(app.get('main').text()).toContain('RunnersDesk ist beendet')
    expect(document.title).toContain('RunnersDesk ist beendet')
    const calls = vi.mocked(fetch).mock.calls.length
    window.dispatchEvent(new Event('focus'))
    await vi.advanceTimersByTimeAsync(180_000)
    expect(fetch).toHaveBeenCalledTimes(calls)
  })

  it('asks first while devices are in touch', async () => {
    stubServer()
    activeDevices = 3
    const { app } = await open()

    await quitEntry(app)!.trigger('click')
    await flushPromises()

    const dialog = app.get<HTMLDialogElement>('dialog[aria-labelledby="quit-title"]')
    expect(dialog.element.open).toBe(true)
    expect(dialog.text()).toContain('3 Geräte sind verbunden.')
    expect(sent).toEqual([])

    await dialog.get('.primary').trigger('click')
    expect(dialog.element.open).toBe(false)
    expect(sent).toEqual([])

    await quitEntry(app)!.trigger('click')
    await flushPromises()
    await dialog.get('button:not(.primary)').trigger('click')
    await flushPromises()
    expect(sent).toEqual([['POST /api/quit', undefined]])
    expect(app.get('main').text()).toContain('RunnersDesk ist beendet')
  })

  it('says that RunnersDesk is still running if it did not work', async () => {
    stubServer()
    statuses['POST /api/quit'] = 401
    const { app } = await open()

    await quitEntry(app)!.trigger('click')
    await flushPromises()

    const dialog = app.get<HTMLDialogElement>('dialog[aria-labelledby="quit-title"]')
    expect(dialog.element.open).toBe(true)
    expect(dialog.get('[role="alert"]').text()).toContain('RunnersDesk läuft noch')
    expect(app.text()).not.toContain('RunnersDesk ist beendet')
  })
})
