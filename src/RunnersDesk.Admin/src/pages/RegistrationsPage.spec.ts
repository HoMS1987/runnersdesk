import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView } from '../events'
import type { Registration } from '../registrations'
import { sessionKey, type Right } from '../session'
import RegistrationsPage from './RegistrationsPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0 })
const autumn: EventView = { id: 'e1', name: 'Herbstlauf', day: '2027-10-09', location: null, state: 'Planned', ageClasses: 'DLV', ageClassChoices: ['DLV'], races: [race('r1', '10 km'), race('r2', '5 km')] }
const person = (over: Partial<Registration>): Registration => ({
  id: 'a', raceId: 'r1', number: null, firstName: 'Anna', lastName: 'Muster', gender: 'Female', birthYear: 1987, birthDate: null, club: null, town: null, ageClass: 'W40', hasTime: false, deletesPerson: true, version: 1, ...over,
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

async function open(rights: Right[] = ['SeeEvents', 'SeeRegistrations', 'ManageRegistrations']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return url.endsWith('/registrations') ? json(list, loading) : json(stored)
    sent.push([`${init.method} ${url}`, init.body ? JSON.parse(init.body as string) : undefined])
    return reply()
  }))
  const session = { session: ref(null), notice: ref(''), can: (right: Right) => rights.includes(right) }
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  // The frame around the page loads the event.
  const Frame = defineComponent({ setup: () => (provideEvent(() => 'e1'), () => h(RegistrationsPage)) })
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
    expect(page.get('a.primary').attributes('href')).toBe('/events/e1/registrations/new')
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
    await page.get('#search').setValue(text)
    expect(names(page)).toEqual(expected)
    expect(page.get('.found').text()).toBe(`${expected.length} von 4`)
  })

  it.each(['strass', 'Straß'])('finds "ß" as "%s"', async (text) => {
    list = [person({ lastName: 'Straßen' }), person({ id: 'b', lastName: 'Strand' })]
    const page = await open()
    await page.get('#search').setValue(text)
    expect(names(page)).toEqual(['Straßen, Anna'])
  })

  // Unlike "ü", these letters are no letter with an accent for the browser.
  it.each(['Łukasz', 'lukasz', 'sørensen', 'Sorensen'])('finds "ł" and "ø" as "%s"', async (text) => {
    list = [person({ firstName: 'Łukasz', lastName: 'Sørensen' }), person({ id: 'b', firstName: 'Kim', lastName: 'Probe' })]
    const page = await open()
    await page.get('#search').setValue(text)
    expect(names(page)).toEqual(['Sørensen, Łukasz'])
  })

  it('shows one race alone and together with the search', async () => {
    const page = await open()
    expect(page.get('.found').text()).toBe('')
    await page.get('#race').setValue('r2')
    expect(names(page)).toEqual(['Test, Ida', 'Gelöschte Person'])
    await page.get('#search').setValue('a')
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
    expect(page.find('dialog .note').exists()).toBe(false)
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
    expect(page.find('dialog form').exists()).toBe(false)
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
})
