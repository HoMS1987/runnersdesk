import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView, type Race } from '../events'
import { keepLeftOut } from '../registrationFile'
import type { Registration } from '../registrations'
import { sessionKey, type Right } from '../session'
import { keepLeftOutTimes, type LeftOutTimes } from '../timeFile'
import EventOverviewPage from './EventOverviewPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string, withoutScoring = false): Race => ({
  id,
  name,
  distanceMeters: null,
  plannedStart: null,
  withoutScoring,
  entries: 0,
})
const person = (over: Partial<Registration>): Registration => ({
  id: 'a',
  raceId: 'r1',
  number: 1,
  firstName: 'Anna',
  lastName: 'Muster',
  gender: 'Female',
  birthYear: 1987,
  birthDate: null,
  club: null,
  town: null,
  ageClass: 'W40',
  hasTime: false,
  deletesPerson: true,
  version: 1,
  ...over,
})
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const desk: Right[] = ['SeeEvents', 'SeeRegistrations', 'ManageRegistrations']

let stored: EventView
let list: Registration[]
/** Status of the answer with the registrations. */
let loading: number

async function open(rights: Right[] = desk) {
  vi.stubGlobal('fetch', vi.fn(async (url: string) => {
    return url.endsWith('/registrations') ? json(list, loading) : json(stored)
  }))
  const session = { session: ref({ user: 'Alex' }), notice: ref(''), can: (right: Right) => rights.includes(right) }
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  // The frame around the page loads the event.
  const Frame = defineComponent({ setup: () => (provideEvent(() => 'e1'), () => h(EventOverviewPage)) })
  const page = mount(Frame, { global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

const heading = (page: Page) => page.get('.next h2').text()
/** Text and address of the links in the box with the next step. */
const ways = (page: Page) => page.findAll('.next a').map((link) => [link.text(), link.attributes('href')])
const steps = (page: Page) => page.findAll('ol li').map((step) => step.findAll('strong, span').map((part) => part.text()))
const current = (page: Page) => page.findAll('ol [aria-current="step"] strong').map((step) => step.text())
/** Title and way out of everything that is still open: an address or the text of a button. */
const openItems = (page: Page) =>
  page.findAll('ul li').map((item) => {
    const link = item.find('a')
    return [item.get('strong').text(), link.exists() ? link.attributes('href') : item.get('button').text()]
  })

// Proves that the page names the step that is really next, and that nothing optional stands in the way of it.
describe('EventOverviewPage', () => {
  beforeEach(() => {
    keepLeftOutTimes(null)
    stored = {
      id: 'e1',
      name: 'Herbstlauf',
      day: '2027-10-09',
      location: 'Musterdorf',
      state: 'Planned',
      ageClasses: 'DLV',
      ageClassChoices: ['DLV'],
      races: [race('r1', '10 km'), race('r2', 'Bambinilauf', true)],
    }
    list = [person({}), person({ id: 'b', number: 2, lastName: 'Probe' })]
    loading = 200
    keepLeftOut(null)
  })

  it('begins with the races', async () => {
    stored.races = []
    list = []
    const page = await open([...desk, 'ManageEvents'])
    expect(page.get('.lead').text()).toBe('Sa., 09.10.2027 in Musterdorf')
    expect(heading(page)).toBe('Als Nächstes: Wettbewerbe anlegen')
    expect(ways(page)).toEqual([['Zum Vorbereiten', '/events/e1/prepare']])
    expect(current(page)).toEqual(['Vorbereiten'])
    expect(steps(page).slice(0, 2)).toEqual([
      ['Vorbereiten', 'noch kein Wettbewerb'],
      ['Anmeldung', 'noch keine Meldung'],
    ])
  })

  it('goes on with the registrations, from a file or typed', async () => {
    list = []
    const page = await open()
    expect(heading(page)).toBe('Als Nächstes: Meldungen aufnehmen')
    expect(ways(page)).toEqual([
      ['Meldung eintippen', '/events/e1/registrations/new'],
      ['Datei einlesen', '/events/e1/registrations/file'],
    ])
    expect(current(page)).toEqual(['Anmeldung'])
  })

  it('then wants start numbers and does not list them a second time', async () => {
    list = [person({ number: null }), person({ id: 'b', number: 2 })]
    const page = await open()
    expect(heading(page)).toBe('Als Nächstes: Startnummern vergeben')
    expect(page.get('.next p').text()).toBe('1 Meldung hat noch keine Startnummer.')
    expect(ways(page)).toEqual([['Startnummern vergeben', '/events/e1/registrations/numbers']])
    expect(openItems(page)).toEqual([])
    expect(page.text()).not.toContain('Noch offen')
  })

  it('is ready for race day once everybody who needs a number has one', async () => {
    const page = await open()
    expect(heading(page)).toBe('Als Nächstes: Lauftag')
    expect(ways(page)).toEqual([['Zur Meldeliste', '/events/e1/registrations']])
    expect(current(page)).toEqual(['Lauftag'])
    expect(steps(page)).toEqual([
      ['Vorbereiten', '2 Wettbewerbe'],
      ['Anmeldung', '2 Meldungen'],
      ['Lauftag', 'noch keine Zeiten'],
      ['Auswertung', 'nach den Zeiten'],
      ['Abschluss', 'zum Schluss'],
    ])
  })

  it('leads to the times, but keeps the way to the list for late entries', async () => {
    const page = await open([...desk, 'ManageTimes'])
    expect(ways(page)).toEqual([
      ['Zur Meldeliste', '/events/e1/registrations'],
      ['Zeiten einlesen', '/events/e1/times/file'],
    ])
    expect((await open()).get('.next > strong').text()).toBe('Das macht die Auswertung.')
  })

  it('names those without a time once there are some', async () => {
    list = [
      person({ hasTime: true }),
      // Without a start number as well: giving one out now would not help.
      person({ id: 'b', number: null }),
      // Neither a race without scoring nor a deleted person needs a time.
      person({ id: 'c', number: 3, raceId: 'r2' }),
      person({ id: 'd', number: 4, firstName: null, lastName: null }),
    ]
    const page = await open([...desk, 'ManageTimes'])
    expect(heading(page)).toBe('Als Nächstes: Fehlende Zeiten')
    expect(page.get('.next p').text()).toBe('1 Person in der Wertung hat noch keine Zeit.')
    expect(ways(page)).toEqual([['Zeiten einlesen', '/events/e1/times/file']])
    expect(current(page)).toEqual(['Lauftag'])
    expect(steps(page)[2]).toEqual(['Lauftag', '1 Zeit'])
  })

  it('goes on to the results once everybody has a time', async () => {
    list = [person({ hasTime: true }), person({ id: 'b', number: 2, hasTime: true })]
    const page = await open()
    expect(heading(page)).toBe('Als Nächstes: Auswertung')
    expect(current(page)).toEqual(['Auswertung'])
    expect(steps(page)[2]).toEqual(['Lauftag', '2 Zeiten'])
  })

  it('lists what is missing without holding up race day, and leads to exactly these people', async () => {
    list = [
      person({}),
      person({ id: 'b', number: null, raceId: 'r2', ageClass: null }),
      person({ id: 'c', number: 3, ageClass: null }),
      person({ id: 'd', number: 4, ageClass: null }),
      // A deleted person lacks everything, but nothing can be completed.
      person({ id: 'e', number: null, firstName: null, lastName: null, ageClass: null }),
    ]
    const page = await open()
    expect(heading(page)).toBe('Als Nächstes: Lauftag')
    expect(openItems(page)).toEqual([
      ['1 Meldung ohne Startnummer', '/events/e1/registrations?only=number'],
      ['2 Meldungen ohne Altersklasse', '/events/e1/registrations?only=ageClass'],
    ])
    expect(page.get('ul a').attributes('aria-label')).toBe('Ansehen: 1 Meldung ohne Startnummer')
  })

  it('names the rows of the last file that were not taken over', async () => {
    const row = { line: 7, firstName: 'Kim', lastName: null, outcome: 'Skipped' as const, problems: [] }
    keepLeftOut({ eventId: 'e1', importId: 'i1', fileName: 'herbst.xlsx', user: 'Alex', rows: [row, { ...row, line: 9 }] })
    const page = await open()
    expect(openItems(page)).toEqual([['2 Zeilen wurden nicht übernommen', 'Nicht übernommene Zeilen ansehen (2)']])
    expect(page.get('ul li').text()).toContain('Aus herbst.xlsx')
    await page.get('ul button').trigger('click')
    expect(page.get<HTMLDialogElement>('dialog').element.open).toBe(true)

    const reader = await open(['SeeEvents', 'SeeRegistrations'])
    expect(openItems(reader)).toEqual([])
  })

  it('names the rows with times that were not taken over', async () => {
    const times = [{ line: 2, timeMs: 1_200_000 }, { line: 5, timeMs: 1_260_000 }]
    const left: LeftOutTimes = {
      eventId: 'e1', user: 'Alex', fileName: 'zeiten.trz', kind: 'TimeOfDay', moreRows: 3,
      rows: [{ line: 4, number: 9, firstName: null, lastName: null, timeMs: null, storedMs: null, problems: [{ field: 'Time', kind: 'Invalid', text: '10:48' }] }],
      several: [{ number: 12, firstName: 'Anna', lastName: 'Muster', picked: null, storedMs: null, times }],
    }
    keepLeftOutTimes(left)
    const page = await open([...desk, 'ManageTimes'])
    expect(openItems(page)).toEqual([['5 Zeiten wurden nicht übernommen', 'Nicht übernommene Zeiten ansehen (5)']])
    expect(page.get('ul li').text()).toContain('Aus zeiten.trz')
    await page.get('ul button').trigger('click')
    expect(page.get<HTMLDialogElement>('dialog').element.open).toBe(true)
    expect(page.findAll('dialog tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))).toEqual([
      ['2', '12', '', 'Für Anna Muster gibt es mehrere Zeiten: 20:00 und 21:00.'],
      ['4', '9', '', '„10:48“ ist keine Uhrzeit mit Sekunden.'],
    ])
    expect(page.get('dialog').text()).toContain('Hier stehen nur die ersten 2 Zeilen.')

    expect(openItems(await open())).toEqual([])
    keepLeftOutTimes({ ...left, user: 'Kim' })
    expect(openItems(await open([...desk, 'ManageTimes']))).toEqual([])
  })

  it.each([
    ['races', () => (stored.races = [], list = []), 'Das macht die Vereinsverwaltung.'],
    ['registrations', () => (list = []), 'Das macht die Meldestelle.'],
    ['numbers', () => (list = [person({ number: null })]), 'Das macht die Meldestelle.'],
  ])('says who does it if somebody may not (%s)', async (_, prepare, expected) => {
    prepare()
    const page = await open(['SeeEvents', 'SeeRegistrations'])
    expect(page.get('.next > strong').text()).toBe(expected)
    expect(ways(page)).toEqual([])
  })

  it('asks for nothing any more once the event is closed', async () => {
    stored.state = 'Closed'
    list = [person({ number: null, ageClass: null })]
    const page = await open()
    expect(page.get('.note').text()).toContain('abgeschlossen')
    expect(page.find('.next').exists()).toBe(false)
    expect(openItems(page)).toEqual([])
    expect(current(page)).toEqual(['Abschluss'])
    expect(steps(page).at(-1)).toEqual(['Abschluss', 'abgeschlossen'])
  })

  it('names no step while the registrations are missing, and tries again', async () => {
    loading = 500
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Meldungen konnten nicht geladen werden.')
    expect(page.find('.next, ol').exists()).toBe(false)
    loading = 200
    await page.get('button').trigger('click')
    await flushPromises()
    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(heading(page)).toBe('Als Nächstes: Lauftag')
  })
})
