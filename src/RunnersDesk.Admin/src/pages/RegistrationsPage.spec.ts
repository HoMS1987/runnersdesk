import { config, enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView } from '../events'
import type { Registration } from '../registrations'
import { keepLeftOut } from '../registrationFile'
import { sessionKey, type Right } from '../session'
import { provideTiming } from '../timing'
import RegistrationsPage from './RegistrationsPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const autumn: EventView = { id: 'e1', name: 'Herbstlauf', day: '2027-10-09', location: null, state: 'Planned', ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' }, ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }], closedAt: null, isPractice: false, races: [race('r1', '10 km'), race('r2', '5 km')] }
const person = (over: Partial<Registration>): Registration => ({
  id: 'a', raceId: 'r1', number: null, firstName: 'Anna', lastName: 'Muster', gender: 'Female', birthYear: 1987, birthDate: null, club: null, town: null, ageClass: 'W40', hasTime: false, status: 'Regular', sameTime: false, deletesPerson: true, version: 1, ...over,
})
const anna = person({ id: 'a', number: 48, birthDate: '1987-10-03', club: 'SV Musterdorf', town: 'Musterdorf' })
const nobody = person({ id: 'n', number: 7, firstName: null, lastName: null, birthYear: null, raceId: 'r2', deletesPerson: false, version: 0 })
const people = [nobody, person({ id: 't', firstName: 'Ida', lastName: 'Test', raceId: 'r2', town: 'Beispielstadt' }), anna, person({ id: 'o', firstName: 'Özlem', lastName: 'Öhm-Weg', club: 'TV Beispiel' })]
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** The event and its registrations as the server has them. */
let stored: EventView
let list: Registration[]
/** Every request that changes something, as `METHOD address`, with its body. */
let sent: [string, unknown][]
/** The answer to these requests. */
let reply: () => Response
/** Status of the answer with the registrations. */
let loading: number
/** The file that can still be undone, and how often the page has asked for it. */
let last: Record<string, unknown> | null
let lastAsked: number

async function open(rights: Right[] = ['SeeEvents', 'SeeRegistrations', 'ManageRegistrations'], address = '/') {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/timing/events') return json({ taps: [], devices: [], now: Date.now() })
    if (url.endsWith('/imports/last')) {
      lastAsked++
      return last ? json(last) : new Response(null, { status: 204 })
    }
    if (!init) return url.endsWith('/registrations') ? json(list, loading) : json(stored)
    sent.push([`${init.method} ${url}`, init.body ? JSON.parse(init.body as string) : undefined])
    return reply()
  }))
  const session = { session: ref({ user: 'Alex' }), notice: ref(''), can: (right: Right) => rights.includes(right) }
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  await router.push(address)
  // The frame around the page loads the event and knows the clock of the server.
  const hub = { on: () => {}, onreconnecting: () => {}, onreconnected: () => {}, onclose: () => {}, start: () => Promise.resolve(), stop: () => Promise.resolve() }
  const Frame = defineComponent({ setup: () => (provideTiming(() => hub), provideEvent(() => 'e1'), () => h(RegistrationsPage)) })
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

const rows = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))
const names = (page: Page) => rows(page).map((cells) => cells[1])
const button = (page: Page, text: string) => page.findAll('dialog button').find((b) => b.text() === text)!
const field = (page: Page, id: string) => page.get<HTMLInputElement>(`#registration-${id}`)
const isOpen = (page: Page) => page.get<HTMLDialogElement>('dialog').element.open
/** Types into the search and waits until the list follows. */
async function searchFor(page: Page, text: string) {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
  await page.get('#search').setValue(text)
  vi.advanceTimersByTime(200)
  vi.useRealTimers()
  await nextTick()
}
async function press(page: Page, label: string) {
  await page.get(`button[aria-label="${label}"]`).trigger('click')
  await flushPromises()
}
async function submit(page: Page) {
  await page.get('dialog form').trigger('submit')
  await flushPromises()
}

// Proves that the list shows and finds everybody, and that changing and removing send the right thing and warn before something is lost.
describe('RegistrationsPage', () => {
  beforeEach(() => {
    stored = structuredClone(autumn)
    list = structuredClone(people)
    sent = []
    loading = 200
    last = null
    lastAsked = 0
    keepLeftOut(null)
    reply = () => new Response(null, { status: 204 })
  })

  it('lists everybody by last name and deleted people at the end', async () => {
    const page = await open()
    expect(rows(page)).toEqual([
      ['48', 'Muster, Anna', '1987', 'SV Musterdorf', 'W40', '10 km', 'Ändern'],
      ['', 'Öhm-Weg, Özlem', '1987', 'TV Beispiel', 'W40', '10 km', 'Ändern'],
      ['', 'Test, Ida', '1987', 'Beispielstadt', 'W40', '5 km', 'Ändern'],
      ['7', 'Gelöschte Person', '', '', 'W40', '5 km', 'Entfernen'],
    ])
    expect(page.get('.lead').text()).toBe('4 Meldungen: 10 km 2, 5 km 2')
    expect(page.findAll('a.primary').map((link) => link.attributes('href'))).toEqual(['/events/e1/registrations/numbers'])
    expect(page.find('.last').exists()).toBe(false)
  })

  it.each([
    ['anna muster', ['Muster, Anna']],
    ['Muster, A', ['Muster, Anna']],
    ['ohmweg', ['Öhm-Weg, Özlem']],
    ['musterdorf', ['Muster, Anna']],
    ['beispielstadt', ['Test, Ida']],
    ['48', ['Muster, Anna']],
    ['niemand', []],
  ])('finds "%s"', async (text, expected) => {
    const page = await open()
    await searchFor(page, text)
    expect(names(page)).toEqual(expected)
    expect(page.get('.found').text()).toBe(`${expected.length} von 4`)
  })

  // With 1500 people each new list takes an old laptop a moment, and the letters would appear late.
  it('searches once somebody stops typing, and not for every letter', async () => {
    // Counts how often the table is drawn again.
    const drawn = vi.fn()
    config.global.mixins = [{ beforeUpdate() { if (this.$options.__name === 'DataTable') drawn() } }]
    const page = await open()
    config.global.mixins = []
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    await page.get('#search').setValue('a')
    vi.advanceTimersByTime(150)
    await page.get('#search').setValue('anna')
    vi.advanceTimersByTime(150)
    await nextTick()
    expect(names(page)).toHaveLength(4)
    expect(page.get('.found').text()).toBe('')
    expect(drawn).not.toHaveBeenCalled()

    vi.advanceTimersByTime(50)
    await nextTick()
    vi.useRealTimers()
    expect(names(page)).toEqual(['Muster, Anna'])
    expect(page.get('.found').text()).toBe('1 von 4')
    expect(drawn).toHaveBeenCalledOnce()
  })

  // Whoever evaluates may only read the list, but can need it on paper as well.
  it('offers the start list of the race that is shown, also to somebody who may only read', async () => {
    const page = await open(['SeeRegistrations'])
    await page.get('#race').setValue('r2')
    await page.findAll('button').find((one) => one.text() === 'Startliste (PDF)')!.trigger('click')
    expect(page.get('dialog[open] h2').text()).toBe('Startliste')
    expect(page.get<HTMLSelectElement>('#start-race').element.value).toBe('r2')
    expect(page.find('a.button').exists()).toBe(false)
  })

  it('offers no lists while nobody is registered', async () => {
    list = []
    const buttons = (await open()).findAll('.heading button').map((one) => one.text())
    expect(buttons).toEqual([])
  })

  it('offers the Excel file of the race that is shown, also to somebody who may only read', async () => {
    const page = await open(['SeeRegistrations'])
    await page.get('#race').setValue('r2')
    await page.findAll('button').find((one) => one.text() === 'Meldeliste (Excel)')!.trigger('click')
    expect(page.get('dialog[open] h2').text()).toBe('Meldeliste (Excel)')
    expect(page.get<HTMLSelectElement>('#excel-race').element.value).toBe('r2')
  })

  it('says that nobody fits the search and shows everybody again', async () => {
    const page = await open()
    await searchFor(page, 'niemand')
    expect(page.find('table').exists()).toBe(false)
    expect(page.get('.nobody').text()).toContain('Zu dieser Suche gibt es keine Meldung. Vielleicht ist der Name anders geschrieben.')

    await page.get('.nobody button').trigger('click')
    expect(names(page)).toHaveLength(4)
    expect(page.find('.nobody').exists()).toBe(false)
    // The button has gone, and the next name is typed here.
    expect(document.activeElement?.id).toBe('search')
  })

  // Anna is registered, only not for this race and not without a number. The search alone would not explain that.
  it('says that a choice hides somebody and undoes all of them together', async () => {
    const page = await open()
    await page.get('#race').setValue('r2')
    await page.get('.check input').setValue(true)
    await searchFor(page, 'anna')
    expect(page.get('.nobody').text()).toContain('Zu dieser Auswahl gibt es keine Meldung.')

    await page.get('.nobody button').trigger('click')
    expect(names(page)).toHaveLength(4)
    expect(page.get<HTMLSelectElement>('#race').element.value).toBe('')
    expect(page.get<HTMLInputElement>('.check input').element.checked).toBe(false)
  })

  it.each(['strass', 'Straß'])('finds "ß" as "%s"', async (text) => {
    list = [person({ lastName: 'Straßen' }), person({ id: 'b', lastName: 'Strand' })]
    const page = await open()
    await searchFor(page, text)
    expect(names(page)).toEqual(['Straßen, Anna'])
  })

  // Unlike "ü", these letters are no letter with an accent for the browser.
  it.each(['Łukasz', 'lukasz', 'sørensen', 'Sorensen'])('finds "ł" and "ø" as "%s"', async (text) => {
    list = [person({ firstName: 'Łukasz', lastName: 'Sørensen' }), person({ id: 'b', firstName: 'Kim', lastName: 'Probe' })]
    const page = await open()
    await searchFor(page, text)
    expect(names(page)).toEqual(['Sørensen, Łukasz'])
  })

  it('shows one race alone and together with the search', async () => {
    const page = await open()
    expect(page.get('.found').text()).toBe('')
    await page.get('#race').setValue('r2')
    expect(names(page)).toEqual(['Test, Ida', 'Gelöschte Person'])
    await searchFor(page, 'a')
    expect(names(page)).toEqual(['Test, Ida'])
  })

  it('changes a registration with all its values', async () => {
    const page = await open()
    await press(page, 'Ändern: Muster, Anna')
    expect(['race', 'first', 'last', 'birth', 'gender', 'club', 'town', 'number'].map((id) => field(page, id).element.value)).toEqual(['r1', 'Anna', 'Muster', '03.10.1987', 'Female', 'SV Musterdorf', 'Musterdorf', '48'])

    await field(page, 'race').setValue('r2')
    await field(page, 'first').setValue('Anne')
    await field(page, 'gender').setValue('')
    await field(page, 'number').setValue('')
    list = [person({ ...anna, firstName: 'Anne', raceId: 'r2', number: null, version: 2 })]
    await submit(page)

    expect(sent).toEqual([['PUT /api/events/e1/registrations/a', { raceId: 'r2', firstName: 'Anne', lastName: 'Muster', birth: '03.10.1987', gender: null, club: 'SV Musterdorf', town: 'Musterdorf', number: null, version: 1 }]])
    expect(isOpen(page)).toBe(false)
    expect(names(page)).toEqual(['Muster, Anne'])
    expect(page.get('.message').text()).toBe('Die Meldung von Anne Muster ist gespeichert.')
  })

  // A time worked out from a time of day counts from the start of the race somebody was in when the file was read.
  it('says that a stored time may be wrong in another race', async () => {
    list = [{ ...anna, hasTime: true }, person({ id: 't', firstName: 'Ida', lastName: 'Test' })]
    const page = await open()
    const hint = () => page.get('#registration-race-time').text()
    await press(page, 'Ändern: Muster, Anna')
    expect(hint()).toBe('')
    await field(page, 'race').setValue('r2')
    expect(hint()).toContain('Die gespeicherte Zeit bleibt.')
    expect(field(page, 'race').attributes('aria-describedby')).toBe('registration-race-time')
    await field(page, 'race').setValue('r1')
    expect(hint()).toBe('')

    await button(page, 'Abbrechen').trigger('click')
    await press(page, 'Ändern: Test, Ida')
    await field(page, 'race').setValue('r2')
    expect(hint()).toBe('')
  })

  it('says who has a start number before anything is sent, but not for the own one', async () => {
    const page = await open()
    await press(page, 'Ändern: Öhm-Weg, Özlem')
    // Still typing: setValue would also leave the field.
    field(page, 'number').element.value = '48'
    await field(page, 'number').trigger('input')
    expect(page.get('#registration-number-hint').text()).toBe('')
    await field(page, 'number').trigger('change')
    expect(page.get('#registration-number-hint').text()).toBe('Die 48 hat schon Anna Muster.')
    expect(field(page, 'number').attributes('aria-invalid')).toBe('true')
    expect(sent).toEqual([])

    await button(page, 'Abbrechen').trigger('click')
    await press(page, 'Ändern: Muster, Anna')
    await field(page, 'number').trigger('change')
    expect(page.get('#registration-number-hint').text()).toBe('')
  })

  it('keeps what was typed when the server refuses, and loads the list again', async () => {
    const page = await open()
    await press(page, 'Ändern: Muster, Anna')
    await field(page, 'first').setValue('Anne')
    reply = () => json({ reason: 'ChangedMeanwhile' }, 409)
    list = [person({ id: 'a', firstName: 'Anja' })]
    await submit(page)

    expect(isOpen(page)).toBe(true)
    expect(page.get('dialog [role="alert"]').text()).toContain('an einem anderen Computer geändert')
    expect(field(page, 'first').element.value).toBe('Anne')
    expect(names(page)).toEqual(['Muster, Anja'])
  })

  it('marks a date of birth the server cannot read until it is changed', async () => {
    const page = await open()
    await press(page, 'Ändern: Muster, Anna')
    await field(page, 'birth').setValue('31.02.1987')
    reply = () => json({ reason: 'Birth' }, 422)
    await submit(page)

    expect(field(page, 'birth').attributes('aria-invalid')).toBe('true')
    expect(document.activeElement?.id).toBe('registration-birth')
    expect(page.get('#registration-birth-hint').text()).toBe('Bitte ein Jahr wie 1987 oder ein Datum wie 03.10.1987 eintragen.')
    await field(page, 'birth').setValue('28.02.1987')
    expect(field(page, 'birth').attributes('aria-invalid')).toBe('false')
  })

  it('removes a registration after a question that says the person is deleted as well', async () => {
    const page = await open()
    await press(page, 'Ändern: Muster, Anna')
    await button(page, 'Meldung entfernen').trigger('click')
    await flushPromises()
    expect(document.activeElement?.textContent).toBe('Abbrechen')
    expect(page.get('dialog').text()).toContain('Anna Muster ist danach nicht mehr für 10 km gemeldet.')
    expect(page.get('dialog').text()).toContain('Damit werden auch die Angaben zur Person gelöscht')
    expect(page.get('dialog').find('.note').exists()).toBe(false)
    expect(sent).toEqual([])

    list = []
    await button(page, 'Entfernen').trigger('click')
    await flushPromises()
    expect(sent).toEqual([['DELETE /api/events/e1/registrations/a', undefined]])
    expect(page.text()).toContain('Noch keine Meldung.')
    expect(page.get('.message').text()).toBe('Die Meldung ist entfernt: Anna Muster.')
    expect(document.activeElement?.textContent).toBe('Meldung eintippen')
  })

  it('says that the person stays if there is another reason to keep it', async () => {
    list = [{ ...anna, deletesPerson: false }]
    const page = await open()
    await press(page, 'Ändern: Muster, Anna')
    await button(page, 'Meldung entfernen').trigger('click')
    expect(page.get('dialog').text()).toContain('Die Angaben zur Person bleiben gespeichert.')
    expect(page.get('dialog').text()).not.toContain('gelöscht')
  })

  it('warns that a time gets lost', async () => {
    list = [{ ...anna, hasTime: true }]
    const page = await open()
    await press(page, 'Ändern: Muster, Anna')
    await button(page, 'Meldung entfernen').trigger('click')
    expect(page.get('dialog .note').text()).toContain('Es gibt schon eine Zeit. Sie geht verloren')
    await button(page, 'Entfernen').trigger('click')
    await flushPromises()
    expect(sent).toEqual([['DELETE /api/events/e1/registrations/a?withTime=true', undefined]])
  })

  it('asks again when a time has arrived since the page was loaded', async () => {
    const page = await open()
    await press(page, 'Ändern: Muster, Anna')
    await button(page, 'Meldung entfernen').trigger('click')
    reply = () => json({ reason: 'HasTime' }, 409)
    await button(page, 'Entfernen').trigger('click')
    await flushPromises()

    expect(isOpen(page)).toBe(true)
    expect(page.get('dialog .note').text()).toContain('Es gibt schon eine Zeit.')
    expect(document.activeElement?.textContent).toBe('Abbrechen')
    reply = () => new Response(null, { status: 204 })
    await button(page, 'Entfernen').trigger('click')
    await flushPromises()
    expect(sent.map(([request]) => request)).toEqual(['DELETE /api/events/e1/registrations/a', 'DELETE /api/events/e1/registrations/a?withTime=true'])
    expect(isOpen(page)).toBe(false)
  })

  it('offers only to remove the registration of a deleted person', async () => {
    const page = await open()
    await press(page, 'Entfernen: Gelöschte Person')
    expect(page.get('dialog').find('form').exists()).toBe(false)
    expect(page.get('dialog').text()).toContain('Gelöschte Person ist danach nicht mehr für 5 km gemeldet.')
    expect(page.get('dialog').text()).not.toContain('Angaben zur Person')
    await button(page, 'Entfernen').trigger('click')
    await flushPromises()
    expect(sent).toEqual([['DELETE /api/events/e1/registrations/n', undefined]])
  })

  it('keeps the question open when removing fails', async () => {
    const page = await open()
    await press(page, 'Ändern: Muster, Anna')
    await button(page, 'Meldung entfernen').trigger('click')
    reply = () => new Response(null, { status: 500 })
    await button(page, 'Entfernen').trigger('click')
    await flushPromises()
    expect(isOpen(page)).toBe(true)
    expect(page.get('dialog [role="alert"]').text()).toBe('Die Meldung konnte nicht entfernt werden. Bitte versuche es noch einmal.')
  })

  it.each<[string, Right[], EventView['state'], string]>([
    ['without the right', ['SeeEvents', 'SeeRegistrations'], 'Planned', 'Meldungen trägt die Meldestelle ein und ändert sie.'],
    ['in a closed event', ['SeeEvents', 'SeeRegistrations', 'ManageRegistrations'], 'Closed', 'Diese Veranstaltung ist abgeschlossen'],
  ])('only shows the list %s', async (_, rights, state, text) => {
    stored.state = state
    const page = await open(rights)
    expect(page.get('.note').text()).toContain(text)
    expect(rows(page)[0]).toEqual(['48', 'Muster, Anna', '1987', 'SV Musterdorf', 'W40', '10 km'])
    expect(page.findAll('tbody button')).toEqual([])
    expect(page.find('a.primary').exists()).toBe(false)
  })

  it('leads to the races first if there are none', async () => {
    stored.races = []
    list = []
    const page = await open()
    expect(page.get('a.button').attributes('href')).toBe('/events/e1/prepare')
    expect(page.text()).toContain('Zuerst braucht die Veranstaltung mindestens einen Wettbewerb.')
  })

  it('says that the list could not be loaded and tries again', async () => {
    loading = 500
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Meldungen konnten nicht geladen werden.')
    loading = 200
    await page.get('button.retry').trigger('click')
    await flushPromises()
    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(names(page)).toHaveLength(4)
  })

  it('begins with a file as long as nobody is registered', async () => {
    list = []
    const page = await open()
    expect(page.findAll('a.primary').map((link) => link.attributes('href'))).toEqual(['/events/e1/registrations/file'])
    expect(page.text()).toContain('Lies eine Datei ein oder tippe die erste ein.')
  })

  it('offers typing first once everybody but a deleted person has a number', async () => {
    list = [anna, { ...nobody, number: null }]
    const page = await open()
    expect(page.findAll('.heading a').map((link) => [link.text(), link.classes('primary')])).toEqual([['Datei einlesen', false], ['Meldung eintippen', true]])
    expect(page.find('.filter .check').exists()).toBe(false)
  })

  // A deleted person gets no number any more, so the list would show more people than the choice announces.
  it('leaves a deleted person out of those without a start number', async () => {
    list = [{ ...anna, number: null }, { ...nobody, number: null }]
    const page = await open()
    expect(page.get('.check').text()).toBe('Nur ohne Startnummer (1)')
    await page.get('.check input').setValue(true)
    expect(page.findAll('tbody tr')).toHaveLength(1)
  })

  it('shows only those without a start number and everybody again once there are none', async () => {
    const page = await open()
    expect(page.get('.check').text()).toBe('Nur ohne Startnummer (2)')
    await page.get('.check input').setValue(true)
    expect(names(page)).toEqual(['Öhm-Weg, Özlem', 'Test, Ida'])
    expect(page.get('.found').text()).toBe('2 von 4')
    await page.get('#race').setValue('r2')
    expect(names(page)).toEqual(['Test, Ida'])
    await page.get('#race').setValue('')

    await press(page, 'Ändern: Test, Ida')
    list = people.map((p, i) => ({ ...p, number: p.number ?? 100 + i }))
    await submit(page)
    expect(names(page).length).toBe(4)
    expect(page.get('.found').text()).toBe('')
  })

  it('shows the last file and what was left out of it', async () => {
    last = { id: 'i1', fileName: 'herbst.xlsx', importedAt: new Date(2027, 8, 1, 9, 7).getTime(), entries: 2, numbers: 1 }
    const skipped = (line: number, lastName: string) => ({ line, firstName: 'Kim', lastName, outcome: 'Skipped' as const, problems: [{ field: 'Race' as const, kind: 'Missing' as const, text: null, otherLine: null }] })
    keepLeftOut({ eventId: 'e1', importId: 'i1', fileName: 'herbst.xlsx', user: 'Alex', rows: [skipped(7, 'Probe'), skipped(9, 'Muster')] })
    const page = await open()
    expect(page.get('.last .text').text()).toBe('herbst.xlsx eingelesen 01.09.2027, 09:07: 2 Meldungen und 1 Startnummer')
    expect(lastAsked).toBe(1)

    await page.findAll('.last button').find((b) => b.text() === 'Nicht übernommene Zeilen ansehen (2)')!.trigger('click')
    expect(page.get<HTMLDialogElement>('dialog.wide').element.open).toBe(true)
    expect(page.get('dialog.wide h2').text()).toBe('Nicht übernommen aus herbst.xlsx')
    expect(page.findAll('dialog.wide tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))).toEqual([['7', 'Kim Probe', 'Es steht kein Wettbewerb dabei.'], ['9', 'Kim Muster', 'Es steht kein Wettbewerb dabei.']])
  })

  it.each([
    ['another file', 'i2', 'Alex'],
    ['somebody else', 'i1', 'Kim'],
  ])('does not show what was left out for %s', async (_, importId, user) => {
    last = { id: 'i1', fileName: 'herbst.xlsx', importedAt: 0, entries: 2, numbers: 0 }
    const row = { line: 7, firstName: 'Kim', lastName: 'Probe', outcome: 'Skipped' as const, problems: [] }
    keepLeftOut({ eventId: 'e1', importId, fileName: 'andere.xlsx', user, rows: [row] })
    const page = await open()
    expect(page.findAll('.last > button').map((b) => b.text())).toEqual(['Einlesen rückgängig machen'])
  })

  it('undoes the last file after a question', async () => {
    last = { id: 'i1', fileName: 'herbst.xlsx', importedAt: 0, entries: 3, numbers: 1 }
    const page = await open()
    await page.get('.last > button').trigger('click')
    const text = page.get('dialog[aria-labelledby="undo-title"]').text()
    expect(text).toContain('3 Meldungen aus herbst.xlsx werden entfernt.')
    expect(text).toContain('1 Startnummer wird bei einer vorhandenen Meldung wieder gelöscht.')
    expect(text).toContain('nicht zugestimmt')
    expect(sent).toEqual([])

    list = [anna]
    last = null
    await button(page, 'Rückgängig machen').trigger('click')
    await flushPromises()

    expect(sent).toEqual([['DELETE /api/events/e1/imports/i1', undefined]])
    expect(names(page)).toEqual(['Muster, Anna'])
    expect(page.find('.last').exists()).toBe(false)
    expect(page.text()).toContain('Das Einlesen von herbst.xlsx ist rückgängig gemacht.')
    expect((document.activeElement as HTMLElement).textContent).toBe('Meldung eintippen')
  })

  it.each([
    [409, { reason: 'HasTime' }, 'Es gibt inzwischen Zeiten.'],
    [409, { reason: 'Closed' }, 'wurde inzwischen abgeschlossen'],
    [500, {}, 'Das hat nicht geklappt.'],
  ])('keeps the question open and says why undoing did not work (%i %j)', async (status, body, expected) => {
    last = { id: 'i1', fileName: 'herbst.xlsx', importedAt: 0, entries: 3, numbers: 0 }
    reply = () => json(body, status)
    const page = await open()
    await page.get('.last > button').trigger('click')
    await button(page, 'Rückgängig machen').trigger('click')
    await flushPromises()
    const question = page.get<HTMLDialogElement>('dialog[aria-labelledby="undo-title"]')
    expect(question.element.open).toBe(true)
    expect(question.get('[role="alert"]').text()).toContain(expected)
    expect(question.text()).not.toContain('Startnummer')
  })

  // Where the overview of the event leads.
  it('shows only those the overview means until somebody undoes the choice', async () => {
    const page = await open(undefined, '/events/e1/registrations?only=number')
    expect(page.get<HTMLInputElement>('.check input').element.checked).toBe(true)
    expect(names(page)).toEqual(['Öhm-Weg, Özlem', 'Test, Ida'])
    await page.get('.check input').setValue(false)
    expect(names(page).length).toBe(4)
  })

  it('shows only those without an age class, but not in a race without scoring', async () => {
    stored.races[1]!.withoutScoring = true
    list = [
      person({ id: 'x', firstName: 'Kim', lastName: 'Probe', ageClass: null, number: 1 }),
      person({ id: 'y', firstName: 'Tom', lastName: 'Probe', ageClass: null, number: 2, raceId: 'r2' }),
      person({ id: 'z', firstName: 'Pia', lastName: 'Probe', number: 3 }),
      { ...nobody, ageClass: null },
    ]
    const page = await open(undefined, '/events/e1/registrations?only=ageClass')
    expect(page.findAll('.filter .check').map((label) => label.text())).toEqual(['Nur ohne Altersklasse (1)'])
    expect(names(page)).toEqual(['Probe, Kim'])
    expect(page.get('.found').text()).toBe('1 von 4')
  })

  // Giving out numbers is the next step after a file, and those rows still have to be typed.
  it('still shows the rows that were left out after start numbers were given out, but not in another event', async () => {
    const row = { line: 7, firstName: 'Kim', lastName: 'Probe', outcome: 'Skipped' as const, problems: [] }
    keepLeftOut({ eventId: 'e1', importId: 'i1', fileName: 'herbst.xlsx', user: 'Alex', rows: [row] })
    last = { id: 'g1', fileName: null, importedAt: 0, entries: 0, numbers: 4 }
    const page = await open()
    expect(page.findAll('.last > button').map((b) => b.text())).toEqual(['Nicht übernommene Zeilen ansehen (1)', 'Vergabe zurücknehmen'])

    keepLeftOut({ eventId: 'e2', importId: 'i1', fileName: 'ostern.xlsx', user: 'Alex', rows: [row] })
    const other = await open()
    expect(other.findAll('.last > button').map((b) => b.text())).toEqual(['Vergabe zurücknehmen'])
  })

  it('forgets the rows that were left out once their file is undone', async () => {
    const row = { line: 7, firstName: 'Kim', lastName: 'Probe', outcome: 'Skipped' as const, problems: [] }
    keepLeftOut({ eventId: 'e1', importId: 'i1', fileName: 'herbst.xlsx', user: 'Alex', rows: [row] })
    last = { id: 'i1', fileName: 'herbst.xlsx', importedAt: 0, entries: 4, numbers: 0 }
    const page = await open()
    await page.findAll('.last > button').at(-1)!.trigger('click')
    // What was done before is offered next.
    last = { id: 'g0', fileName: null, importedAt: 0, entries: 0, numbers: 4 }
    await button(page, 'Rückgängig machen').trigger('click')
    await flushPromises()
    expect(page.findAll('.last > button').map((b) => b.text())).toEqual(['Vergabe zurücknehmen'])
  })

  it('takes back start numbers that were given out together', async () => {
    last = { id: 'g1', fileName: null, importedAt: new Date(2027, 8, 1, 9, 7).getTime(), entries: 0, numbers: 4 }
    const page = await open()
    expect(page.get('.last .text').text()).toBe('Startnummern vergeben 01.09.2027, 09:07: 4 Startnummern')
    expect(page.get('.last > button').text()).toBe('Vergabe zurücknehmen')
    await page.get('.last > button').trigger('click')
    const text = page.get('dialog[aria-labelledby="undo-title"]').text()
    expect(text).toContain('4 Startnummern werden wieder gelöscht.')
    expect(text).toContain('Sind die Nummern schon ausgegeben')
    expect(text).not.toContain('Datei')
    last = null
    await button(page, 'Zurücknehmen').trigger('click')
    await flushPromises()
    expect(sent).toEqual([['DELETE /api/events/e1/imports/g1', undefined]])
    expect(page.text()).toContain('Die Startnummern sind zurückgenommen.')
    expect(page.find('.last').exists()).toBe(false)
  })

  it('says why the start numbers cannot be taken back any more', async () => {
    last = { id: 'g1', fileName: null, importedAt: 0, entries: 0, numbers: 4 }
    const page = await open()
    reply = () => json({ reason: 'HasTime' }, 409)
    await page.get('.last > button').trigger('click')
    await button(page, 'Zurücknehmen').trigger('click')
    await flushPromises()
    expect(page.get('dialog[aria-labelledby="undo-title"] [role="alert"]').text()).toContain('nicht mehr gemeinsam zurücknehmen')
  })

  it('offers neither a file nor undoing to somebody who only sees the list', async () => {
    last = { id: 'i1', fileName: 'herbst.xlsx', importedAt: 0, entries: 3, numbers: 0 }
    const page = await open(['SeeEvents', 'SeeRegistrations'])
    expect(page.findAll('.heading a')).toEqual([])
    // Looking for them is useful for everybody.
    expect(page.find('.check').exists()).toBe(true)
    expect(page.find('.last').exists()).toBe(false)
    expect(lastAsked).toBe(0)
  })
})
