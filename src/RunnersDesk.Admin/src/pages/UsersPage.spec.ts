import { flushPromises, mount } from '@vue/test-utils'
import { encode } from 'uqr'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { computed, defineComponent, h, ref } from 'vue'
import { createMemoryHistory } from 'vue-router'
import { createAppRouter } from '../router'
import { sessionKey, type Session, type SessionView } from '../session'
import { provideTiming } from '../timing'
import UsersPage from './UsersPage.vue'

/** Now, on the server and here. */
const now = new Date(2026, 11, 25, 10, 0).getTime()
const alex = { id: 'a', name: 'Alex', tasks: ['Administration'], lastSignInAt: new Date(2026, 11, 25, 9, 7).getTime(), hasPassword: true, invitedUntil: null, isSelf: true, runsClub: true }
const kim = { id: 'k', name: 'Kim', tasks: ['Registration', 'Results'], lastSignInAt: null, hasPassword: false, invitedUntil: new Date(2027, 0, 1, 10, 0).getTime(), isSelf: false, runsClub: false }
const robin = { ...alex, id: 'r', name: 'Robin', isSelf: false }

/** The users on the server; the test changes them. */
let users: object[]
/** Every change that was sent: method, address and body. */
let sent: unknown[][]
/** What the server answers to a change. */
let reply: () => Response
/** What it says about its network. */
let network: () => Response
/** Asks for the session again. */
const reload = vi.fn(() => Promise.resolve())
/** The session of the page; a new object is what an answer of the server looks like. */
const session = ref<SessionView | null>(null)

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

async function open() {
  const provided: Session = { session: computed(() => session.value), failed: ref(false), notice: ref(''), warning: ref(''), newPassword: ref(null), stopped: ref(false), stop: () => {}, reload, can: () => true }
  const frame = defineComponent(() => {
    provideTiming(() => ({ on: () => {}, onreconnecting: () => {}, onreconnected: () => {}, onclose: () => {}, start: () => Promise.resolve(), stop: () => Promise.resolve() }))
    return () => h(UsersPage)
  })
  const page = mount(frame, { global: { plugins: [createAppRouter(createMemoryHistory())], provide: { [sessionKey as symbol]: provided } }, attachTo: document.body })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

/** Clicks the button with this text or label; in an open dialog if there is one, like a person. */
async function click(page: Page, name: string) {
  const dialog = page.findAll('dialog').find((d) => (d.element as HTMLDialogElement).open)
  const button = (dialog ?? page).findAll('button').find((b) => b.text() === name || b.attributes('aria-label') === name)
  if (!button) throw new Error(`No button "${name}"`)
  await button.trigger('click')
  await flushPromises()
}

const dialogOf = (page: Page, title: string) => page.get(`[aria-labelledby="${title}"]`)
const isOpen = (page: Page, title: string) => (dialogOf(page, title).element as HTMLDialogElement).open
/** The SVG path of a QR code with this text. */
const pathOf = (text: string) => encode(text, { ecc: 'M', border: 4 }).data.flatMap((row, y) => row.flatMap((dark, x) => (dark ? [`M${x} ${y}h1v1h-1z`] : []))).join('')

beforeEach(() => {
  vi.useFakeTimers({ now, toFake: ['Date'] })
  document.body.innerHTML = ''
  users = [alex, kim]
  sent = []
  reload.mockClear()
  session.value = null
  reply = () => new Response(null, { status: 204 })
  network = () => json({ code: 'K7QF2M9XPT', port: 5080, addresses: [{ network: 'WLAN', address: '192.0.2.10' }, { network: 'LAN', address: '192.0.2.20' }] })
  vi.stubGlobal('fetch', vi.fn((url: string, init?: RequestInit) => {
    if (init?.method) {
      sent.push([init.method, url, ...(init.body ? [JSON.parse(init.body as string)] : [])])
      return Promise.resolve(reply())
    }
    if (url === '/api/timing/join-code') return Promise.resolve(network())
    if (url === '/api/users') return Promise.resolve(json({ users, tasks: ['Registration', 'Results', 'Administration'] }))
    return Promise.resolve(json({ taps: [], devices: [], now }))
  }))
})
afterEach(() => {
  vi.useRealTimers()
  Reflect.deleteProperty(navigator, 'clipboard')
})

describe('UsersPage', () => {
  it('shows who may sign in and with which tasks', async () => {
    users = [alex, kim, { ...kim, id: 'm', name: 'Mika', tasks: ['Future'], invitedUntil: null }, { ...robin, lastSignInAt: null }]
    const page = await open()
    const rows = page.findAll('.rows > div').map((row) => row.text())
    expect(rows[0]).toMatch(/Alex\(du\).*Vereinsverwaltung.*Zuletzt angemeldet: heute, 09:07\./)
    expect(rows[1]).toMatch(/Kim.*Meldestelle, Auswertung.*Eingeladen, der Link gilt bis 01\.01\.2027, 10:00\./)
    expect(rows[2]).toMatch(/Mika.*Future.*gilt nicht mehr/)
    expect(rows[3]).toMatch(/Robin.*Noch nicht angemeldet/)
  })

  it.each([
    ['alone', [alex, kim], true],
    ['with an expired invitation', [alex, { ...robin, hasPassword: false }], true],
    ['with a second person', [alex, robin], false],
    ['with a second person who is invited', [alex, { ...robin, hasPassword: false, invitedUntil: now + 1 }], false],
  ])('advises a second person to run the club: %s', async (_, list, expected) => {
    users = list
    const page = await open()
    expect(page.find('.note').exists()).toBe(expected)
  })

  it('invites a person and shows the link once', async () => {
    reply = () => json({ id: 'n', secret: 'geheim' })
    const page = await open()
    await click(page, 'Person einladen')
    await page.get('#user-name').setValue(' Mika ')
    await page.get('input[value="Results"]').setValue(true)
    await page.get('form').trigger('submit')
    await flushPromises()

    expect(sent).toEqual([['POST', '/api/users', { name: 'Mika', tasks: ['Results'] }]])
    expect(isOpen(page, 'user-title')).toBe(false)
    const link = dialogOf(page, 'link-title')
    expect(isOpen(page, 'link-title')).toBe(true)
    expect(link.text()).toContain('Link für Mika')
    // The tests run on localhost, which means nothing to a phone.
    expect((link.get('input').element as HTMLInputElement).value).toBe('http://192.0.2.10:5080/invite#geheim')
    expect(link.get('svg path').attributes('d')).toBe(pathOf('http://192.0.2.10:5080/invite#geheim'))
    await link.get('select').setValue('192.0.2.20')
    expect((link.get('input').element as HTMLInputElement).value).toBe('http://192.0.2.20:5080/invite#geheim')
    expect(link.get('a').attributes('href')).toBe('/invite#geheim')

    await click(page, 'Fertig')

    expect(page.html()).not.toContain('geheim')
  })

  it.each([
    ['no network', () => json({ port: 5080, addresses: [] })],
    ['no answer', () => json({ port: 5080, addresses: [{ network: 'WLAN', address: '192.0.2.10' }] }, 500)],
  ])('still lets the person choose here with %s', async (_, answer) => {
    network = answer
    reply = () => json({ id: 'k', secret: 'geheim' })
    const page = await open()
    await click(page, 'Kim bearbeiten')
    await click(page, 'Neuer Link für das Passwort')

    const link = dialogOf(page, 'link-title')
    expect(sent).toEqual([['POST', '/api/users/k/invitation']])
    expect(link.get('[role="alert"]').text()).toContain('fehlt ein Netzwerk')
    expect(link.find('svg').exists()).toBe(false)
    expect(link.get('a').attributes('href')).toBe('/invite#geheim')
  })

  it.each([
    ['clipboard', true, false, 'Der Link ist kopiert.'],
    ['selection', false, true, 'Der Link ist kopiert.'],
    ['neither', false, false, 'Das Kopieren hat nicht geklappt.'],
  ])('copies the link with the %s', async (_, clipboard, command, text) => {
    const writeText = vi.fn(() => (clipboard ? Promise.resolve() : Promise.reject(new Error('no'))))
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
    document.execCommand = vi.fn(() => command)
    reply = () => json({ id: 'k', secret: 'geheim' })
    const page = await open()
    await click(page, 'Kim bearbeiten')
    await click(page, 'Neuer Link für das Passwort')

    await click(page, 'Kopieren')

    expect(writeText).toHaveBeenCalledWith('http://192.0.2.10:5080/invite#geheim')
    expect(dialogOf(page, 'link-title').get('[role="status"]').text()).toContain(text)
  })

  it('changes a user', async () => {
    const page = await open()
    await click(page, 'Kim bearbeiten')
    expect((page.get('#user-name').element as HTMLInputElement).value).toBe('Kim')
    expect(page.findAll('fieldset input').map((box) => (box.element as HTMLInputElement).checked)).toEqual([true, true, false])

    users = [alex, { ...kim, name: 'Kim M.' }]
    await page.get('#user-name').setValue('Kim M.')
    await page.get('input[value="Registration"]').setValue(false)
    await page.get('form').trigger('submit')
    await flushPromises()

    expect(sent).toEqual([['PUT', '/api/users/k', { name: 'Kim M.', tasks: ['Results'] }]])
    expect(isOpen(page, 'user-title')).toBe(false)
    expect(page.get('.rows').text()).toContain('Kim M.')
    expect(page.text()).toContain('Kim M. ist gespeichert.')
    expect(reload).not.toHaveBeenCalled()
  })

  // Otherwise the page would stay open without the right for it.
  it('asks for the session again after changing the own user', async () => {
    users = [alex, robin]
    const page = await open()
    await click(page, 'Alex bearbeiten')
    await page.get('form').trigger('submit')
    await flushPromises()
    expect(reload).toHaveBeenCalledOnce()
  })

  it('needs at least one task', async () => {
    const page = await open()
    await click(page, 'Person einladen')
    await page.get('#user-name').setValue('Mika')
    await page.get('form').trigger('submit')
    expect(dialogOf(page, 'user-title').get('[role="alert"]').text()).toBe('Bitte wähle mindestens eine Aufgabe.')
    expect(sent).toEqual([])
  })

  it.each([
    [409, 'NameTaken', 'gibt es schon'],
    [409, 'LastAdministrator', 'Mindestens eine Person'],
    [404, '', 'inzwischen entfernt'],
    [500, '', 'Das hat nicht geklappt'],
  ])('says in the form why a change is refused: %i %s', async (status, reason, text) => {
    reply = () => json({ reason }, status)
    const page = await open()
    await click(page, 'Alex bearbeiten')
    await page.get('form').trigger('submit')
    await flushPromises()
    expect(page.findAll('[role="alert"]').map((alert) => alert.text())).toEqual([expect.stringContaining(text)])
    expect(isOpen(page, 'user-title')).toBe(true)

    await click(page, 'Abbrechen')

    expect(page.find('[role="alert"]').exists()).toBe(false)
  })

  // The warning about a missing network would flash up every time.
  it('waits for the network before it says that there is none', async () => {
    reply = () => json({ id: 'k', secret: 'geheim' })
    let found: (response: Response) => void = () => {}
    const answered = vi.mocked(fetch).getMockImplementation()!
    vi.mocked(fetch).mockImplementation((url, init) => (url === '/api/timing/join-code' ? new Promise((resolve) => (found = resolve)) : answered(url, init)))
    const page = await open()
    await click(page, 'Kim bearbeiten')
    await click(page, 'Neuer Link für das Passwort')
    expect(isOpen(page, 'link-title')).toBe(true)
    expect(dialogOf(page, 'link-title').find('[role="alert"]').exists()).toBe(false)

    found(json({ code: 'K7QF2M9XPT', port: 5080, addresses: [] }))
    await flushPromises()
    expect(dialogOf(page, 'link-title').get('[role="alert"]').text()).toContain('fehlt ein Netzwerk')
  })

  // The link would lead to this computer, where no other device gets in yet.
  it('offers to let devices in instead of a link while Windows keeps them out', async () => {
    vi.useFakeTimers({ now })
    // The link is shown only once, so one answer has to be enough.
    const answers = [true, false]
    network = () => {
      if (answers.length === 0) throw new TypeError('Failed to fetch')
      return json({ code: 'K7QF2M9XPT', port: 5080, addresses: [{ network: 'WLAN', address: '192.0.2.10' }], isBlocked: answers.shift() })
    }
    reply = () => json({ id: 'k', secret: 'geheim' })
    const page = await open()
    await click(page, 'Kim bearbeiten')
    await click(page, 'Neuer Link für das Passwort')
    expect(dialogOf(page, 'link-title').find('input').exists()).toBe(false)
    expect(dialogOf(page, 'link-title').text()).toContain('Windows lässt Handys und Tablets noch nicht')

    reply = () => new Response(null, { status: 204 })
    await click(page, 'Geräte zulassen')
    await vi.advanceTimersByTimeAsync(1000)

    expect(sent.at(-1)).toEqual(['POST', '/api/network-access'])
    expect((dialogOf(page, 'link-title').get('input').element as HTMLInputElement).value).toBe('http://192.0.2.10:5080/invite#geheim')
  })

  it('removes a user only after asking', async () => {
    const page = await open()
    await click(page, 'Kim bearbeiten')
    await click(page, 'Entfernen')
    expect(dialogOf(page, 'removal-title').text()).toContain('Kim entfernen?')
    await click(page, 'Abbrechen')
    expect(sent).toEqual([])

    await click(page, 'Kim bearbeiten')
    await click(page, 'Entfernen')
    users = [alex]
    await click(page, 'Entfernen')

    expect(sent).toEqual([['DELETE', '/api/users/k']])
    expect(page.get('.rows').text()).not.toContain('Kim')
    expect(page.text()).toContain('Kim ist entfernt.')
    expect(isOpen(page, 'removal-title')).toBe(false)
  })

  // That person may know the key on paper and links that were made for others.
  it.each([
    ['remove', robin, true],
    ['remove', kim, false],
    // Has never been in.
    ['remove', { ...robin, hasPassword: false }, false],
    ['change', robin, true],
    ['change', { ...robin, hasPassword: false }, false],
    ['rename', robin, false],
  ])('advises a new key for the emergency when somebody no longer runs the club: %s', async (what, person, expected) => {
    users = [alex, person]
    const page = await open()
    await click(page, `${person.name} bearbeiten`)
    if (what === 'remove') {
      await click(page, 'Entfernen')
      expect(dialogOf(page, 'removal-title').text().includes('Offene Einladungen gelten danach nicht mehr')).toBe(person.runsClub && person.hasPassword)
      users = [alex]
      await click(page, 'Entfernen')
    } else {
      users = [alex, { ...person, runsClub: what !== 'change' }]
      await page.get('form').trigger('submit')
      await flushPromises()
    }
    expect(page.text()).toContain(what === 'remove' ? 'ist entfernt' : 'ist gespeichert')
    expect(page.find('.left').exists()).toBe(expected)
    if (!expected) return
    expect(page.get('.left').text()).toContain('Robin kennt vielleicht noch den Schlüssel')
    expect(page.get('.left a').attributes('href')).toBe('/settings/backup/recovery-key')

    // Something else is done now.
    await click(page, 'Alex bearbeiten')
    await page.get('form').trigger('submit')
    await flushPromises()
    expect(page.find('.left').exists()).toBe(false)
  })

  // The server tells every page to ask again, and that overtakes the list this page asks for itself.
  it('advises it as well when the list is asked for twice at once', async () => {
    users = [alex, robin]
    const page = await open()
    await click(page, 'Robin bearbeiten')
    users = [alex, { ...robin, runsClub: false }]
    const answer = vi.mocked(fetch).getMockImplementation()!
    let first = true
    vi.mocked(fetch).mockImplementation(async (url, init) => {
      if (url === '/api/users' && !init && first) {
        first = false
        session.value = {} as SessionView
        await new Promise((resolve) => setTimeout(resolve, 20))
      } else if (url === '/api/users' && !init) await new Promise((resolve) => setTimeout(resolve, 60))
      return answer(url, init)
    })
    await page.get('form').trigger('submit')

    await vi.waitFor(() => expect(page.find('.left').exists()).toBe(true))
  })

  it('says on the page why the last person cannot be removed', async () => {
    reply = () => json({ reason: 'LastAdministrator' }, 409)
    const page = await open()
    await click(page, 'Alex bearbeiten')
    await click(page, 'Entfernen')
    await click(page, 'Entfernen')
    expect(isOpen(page, 'removal-title')).toBe(false)
    expect(page.get('[role="alert"]').text()).toContain('Mindestens eine Person')
  })

  // The server makes every page ask again when somebody has accepted an invitation.
  it('follows the server', async () => {
    const page = await open()
    users = [alex, { ...kim, hasPassword: true, invitedUntil: null, lastSignInAt: now }]
    session.value = {} as SessionView
    await flushPromises()
    expect(page.findAll('.rows > div')[1].text()).toContain('Zuletzt angemeldet: heute, 10:00.')
  })
})
