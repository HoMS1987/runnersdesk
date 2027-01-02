import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView, type Race } from '../events'
import { keepLeftOut } from '../registrationFile'
import type { Registration } from '../registrations'
import { sessionKey, type Right } from '../session'
import { keepLeftOutTimes, type LeftOutTimes } from '../timeFile'
import { provideTiming } from '../timing'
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
  ageClasses: null, certificateDesignId: null,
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
  status: 'Regular',
  sameTime: false,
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
/** The file with times that can be undone, and how the server answers to undoing it. */
let last: { id: string; fileName: string; importedAt: number; added: number; replaced: number } | null
let undoing: () => Response
/** Addresses the page has deleted something at. */
let deleted: string[]
/** What was sent to get invented times, and the status of the answer. */
let filled: unknown[]
let filling: number
const notice = ref('')

async function open(rights: Right[] = desk) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/timing/events') return json({ taps: [], devices: [], now: Date.now() })
    if (init?.method === 'DELETE') {
      deleted.push(url)
      return undoing()
    }
    if (url === '/api/practice/times') {
      filled.push(JSON.parse(init!.body as string))
      return new Response(null, { status: filling })
    }
    if (url === '/api/events/e1/times/last') return last ? json(last) : new Response(null, { status: 204 })
    return url.endsWith('/registrations') ? json(list, loading) : json(stored)
  }))
  const session = { session: ref({ user: 'Alex' }), notice, can: (right: Right) => rights.includes(right) }
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  // The frame around the page loads the event.
  const hub = { on: () => {}, onreconnecting: () => {}, onreconnected: () => {}, onclose: () => {}, start: () => Promise.resolve(), stop: () => Promise.resolve() }
  const Frame = defineComponent({ setup: () => (provideTiming(() => hub), provideEvent(() => 'e1'), () => h(EventOverviewPage)) })
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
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
  afterEach(() => {
    vi.useRealTimers()
  })

  beforeEach(() => {
    // Long before the event, whose next step depends on the day.
    vi.setSystemTime(new Date('2027-10-01T12:00:00'))
    keepLeftOutTimes(null)
    filled = []
    filling = 204
    stored = {
      id: 'e1',
      name: 'Herbstlauf',
      day: '2027-10-09',
      location: 'Musterdorf',
      state: 'Planned',
      ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' },
      ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }],
      closedAt: null, isPractice: false,
      races: [race('r1', '10 km'), race('r2', 'Bambinilauf', true)],
    }
    list = [person({}), person({ id: 'b', number: 2, lastName: 'Probe' })]
    loading = 200
    last = null
    undoing = () => new Response(null, { status: 204 })
    deleted = []
    notice.value = ''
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

  it('offers invented times while practising, and shows where the event stands then', async () => {
    stored.isPractice = true
    list = [person({})]
    const page = await open(['SeeEvents', 'SeeRegistrations', 'ManageTimes'])
    expect(page.get('.next p').text()).toBe('Alle sind angemeldet. Lass erfundene Zeiten eintragen oder lies die Übungsdatei mit Zeiten ein.')
    expect(page.findAll('.next .primary').map((way) => way.text())).toEqual(['Erfundene Zeiten eintragen'])
    expect(ways(page)).toEqual([['Zeiten einlesen', '/events/e1/times/file']])

    list = [person({ hasTime: true })]
    await page.get('.next button.primary').trigger('click')
    await flushPromises()

    expect(filled).toEqual([{ fileName: 'Übungsdatei.csv' }])
    expect(notice.value).toBe('Die erfundenen Zeiten sind eingetragen.')
    expect(heading(page)).not.toContain('Lauftag')
    expect(document.activeElement).toBe(page.get('h1').element)
  })

  it('saves the practice file with times', async () => {
    const saved: string[] = []
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:csv', revokeObjectURL: () => undefined }))
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
    stored.isPractice = true
    list = [person({})]
    const page = await open(['SeeEvents', 'ManageTimes'])
    await page.findAll('.next button').find((one) => one.text() === 'Übungsdatei herunterladen')!.trigger('click')
    await flushPromises()
    click.mockRestore()

    expect(saved).toEqual(['Übungsdatei.csv'])
    expect(vi.mocked(fetch).mock.calls.map(([address]) => address)).toContain('/api/practice/times.csv?language=de')
  })

  it('says if the invented times could not be entered', async () => {
    filling = 500
    stored.isPractice = true
    list = [person({})]
    const page = await open(['SeeEvents', 'ManageTimes'])
    await page.get('.next button.primary').trigger('click')
    await flushPromises()
    expect(page.get('.next [role="alert"]').text()).toBe('Die Zeiten konnten nicht eingetragen werden. Bitte versuche es noch einmal.')
  })

  it('names those without a time once there are some', async () => {
    list = [
      person({ hasTime: true }),
      // Without a start number as well: giving one out now would not help.
      person({ id: 'b', number: null }),
      // Neither a race without scoring nor a deleted person needs a time.
      person({ id: 'c', number: 3, raceId: 'r2' }),
      person({ id: 'd', number: 4, firstName: null, lastName: null }),
      // The club has said already why there is none.
      person({ id: 'e', number: 5, status: 'DidNotStart' }),
    ]
    const page = await open([...desk, 'ManageTimes'])
    expect(heading(page)).toBe('Als Nächstes: Offene Fälle klären')
    expect(page.get('.next p').text()).toBe('1 Person in der Wertung hat noch keine Zeit.')
    expect(ways(page)).toEqual([
      ['Zeiten einlesen', '/events/e1/times/file'],
      ['Offene Fälle klären', '/events/e1/times/open'],
    ])
    expect(current(page)).toEqual(['Lauftag'])
    expect(steps(page)[2]).toEqual(['Lauftag', '1 Zeit'])
  })

  it('names those with a time about whom something is open', async () => {
    list = [
      person({ hasTime: true, sameTime: true }),
      person({ id: 'b', number: 2, hasTime: true, sameTime: true }),
      person({ id: 'c', number: 3, hasTime: true, status: 'DidNotStart' }),
      person({ id: 'd', number: 4, hasTime: true, status: 'Disqualified' }),
    ]
    expect((await open()).get('.next p').text()).toBe('Bei 3 Personen mit Zeit ist noch etwas zu klären.')
    list.push(person({ id: 'e', number: 5 }))
    expect((await open()).get('.next p').text()).toBe(
      '1 Person in der Wertung hat noch keine Zeit. Bei 3 Personen mit Zeit ist noch etwas zu klären.',
    )
  })

  it('goes on to the results once everybody has a time', async () => {
    list = [person({ hasTime: true }), person({ id: 'b', number: 2, hasTime: true })]
    const page = await open()
    expect(heading(page)).toBe('Als Nächstes: Auswertung')
    expect(ways(page)).toEqual([['Zu den Ergebnissen', '/events/e1/results']])
    expect(ways(await open([...desk, 'ManageTimes']))[0]).toEqual(['Entscheidungen ändern', '/events/e1/times/open'])
    expect(current(page)).toEqual(['Auswertung'])
    expect(steps(page)[3]).toEqual(['Auswertung', 'nichts offen'])
    expect(steps(page)[2]).toEqual(['Lauftag', '2 Zeiten'])
  })

  it('goes on to the closing from the day after the race on', async () => {
    list = [person({ hasTime: true })]
    vi.setSystemTime(new Date('2027-10-09T23:59:59'))
    expect(heading(await open([...desk, 'ManageTimes']))).toBe('Als Nächstes: Auswertung')
    vi.setSystemTime(new Date('2027-10-10T00:00:00'))
    const page = await open([...desk, 'ManageTimes'])
    expect(heading(page)).toBe('Als Nächstes: Abschluss')
    expect(ways(page)).toEqual([
      ['Zu den Ergebnissen', '/events/e1/results'],
      ['Zum Abschluss', '/events/e1/closing'],
    ])
    expect(current(page)).toEqual(['Abschluss'])
    // The registration desk cannot close it, but may still print a certificate.
    const other = await open()
    expect(other.get('.next > strong').text()).toBe('Das macht die Auswertung.')
    expect(ways(other)).toEqual([['Zu den Ergebnissen', '/events/e1/results']])
    // What is still open comes first, no matter how late it is.
    list.push(person({ id: 'b', number: 2 }))
    expect(heading(await open())).toBe('Als Nächstes: Offene Fälle klären')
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
      eventId: 'e1', user: 'Alex', fileName: 'zeiten.trz', fileId: 'f1', kind: 'TimeOfDay', moreRows: 3,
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

  it('undoes the last file with times after a question', async () => {
    list = [person({ hasTime: true }), person({ id: 'b', number: 2, hasTime: true })]
    last = { id: 'f1', fileName: 'zeiten.csv', importedAt: Date.now(), added: 2, replaced: 1 }
    keepLeftOutTimes({ eventId: 'e1', user: 'Alex', fileName: 'zeiten.csv', fileId: 'f1', kind: 'RaceTime', moreRows: 1, rows: [], several: [] })
    const page = await open([...desk, 'ManageTimes'])
    expect(page.get('.last > .text').text()).toMatch(/^zeiten\.csv eingelesen heute, \d\d:\d\d: 3 Zeiten$/)
    expect(openItems(page)).toHaveLength(1)

    await page.get('.last > button').trigger('click')
    const text = page.get('.last dialog').text()
    expect(text).toContain('2 Zeiten aus zeiten.csv werden entfernt.')
    expect(text).toContain('1 ersetzte Zeit bekommt ihren früheren Wert zurück.')
    expect(deleted).toEqual([])

    list = [person({}), person({ id: 'b', number: 2 })]
    last = { id: 'f0', fileName: 'vorher.csv', importedAt: 0, added: 1, replaced: 0 }
    await page.get('.last dialog .primary').trigger('click')
    await flushPromises()
    expect(deleted).toEqual(['/api/events/e1/times/f1'])
    expect(notice.value).toBe('Das Einlesen von zeiten.csv ist rückgängig gemacht. Die Datei auf deinem Computer ist unverändert.')
    expect(heading(page)).toBe('Als Nächstes: Lauftag')
    expect(page.get('.last strong').text()).toBe('vorher.csv')
    expect(openItems(page)).toEqual([])
    expect(document.activeElement?.tagName).toBe('H1')
    page.unmount()
    expect(openItems(await open([...desk, 'ManageTimes']))).toEqual([])
  })

  it('keeps what another file has left out', async () => {
    last = { id: 'f1', fileName: 'zeiten.csv', importedAt: 0, added: 1, replaced: 0 }
    keepLeftOutTimes({ eventId: 'e1', user: 'Alex', fileName: 'neu.csv', fileId: null, kind: 'RaceTime', moreRows: 1, rows: [], several: [] })
    const page = await open([...desk, 'ManageTimes'])
    await page.get('.last > button').trigger('click')
    await page.get('.last dialog .primary').trigger('click')
    await flushPromises()
    expect(openItems(page)).toHaveLength(1)
  })

  it.each([
    ['another file came later', () => json({ reason: 'ChangedMeanwhile' }, 409), 'Inzwischen wurde eine weitere Datei mit Zeiten eingelesen.'],
    ['the event was closed', () => json({ reason: 'Closed' }, 409), 'Die Veranstaltung wurde inzwischen abgeschlossen.'],
    ['the server has a problem', () => json({}, 500), 'Das hat nicht geklappt.'],
  ])('says why nothing was undone if %s', async (_, answer, expected) => {
    last = { id: 'f1', fileName: 'zeiten.csv', importedAt: 0, added: 1, replaced: 0 }
    undoing = answer
    const page = await open([...desk, 'ManageTimes'])
    await page.get('.last > button').trigger('click')
    await page.get('.last dialog .primary').trigger('click')
    await flushPromises()
    expect(page.get('.last [role="alert"]').text()).toContain(expected)
    expect(page.get<HTMLDialogElement>('.last dialog').element.open).toBe(true)
    expect(notice.value).toBe('')
  })

  it('is content if somebody else has undone the file already', async () => {
    last = { id: 'f1', fileName: 'zeiten.csv', importedAt: 0, added: 1, replaced: 0 }
    undoing = () => new Response(null, { status: 404 })
    const page = await open([...desk, 'ManageTimes'])
    last = null
    await page.get('.last > button').trigger('click')
    await page.get('.last dialog .primary').trigger('click')
    await flushPromises()
    expect(page.find('.last').exists()).toBe(false)
    expect(notice.value).toContain('rückgängig gemacht')
  })

  it('offers undoing only to those who may, and not in a closed event', async () => {
    last = { id: 'f1', fileName: 'zeiten.csv', importedAt: 0, added: 1, replaced: 0 }
    expect((await open()).find('.last').exists()).toBe(false)
    stored.state = 'Closed'
    expect((await open([...desk, 'ManageTimes'])).find('.last').exists()).toBe(false)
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
    expect(steps(page).slice(-2)).toEqual([
      ['Auswertung', 'steht fest'],
      ['Abschluss', 'abgeschlossen'],
    ])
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
