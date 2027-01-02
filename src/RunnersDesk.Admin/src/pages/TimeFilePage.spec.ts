import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView, type Race } from '../events'
import { sessionKey, type Right } from '../session'
import { keepLeftOutTimes, keepTimeFile, keptLeftOutTimes, oddTimes, timeText, type CheckedTime, type TimeCheck, type TimeChoices, type TimeFileView } from '../timeFile'
import TimeFilePage from './TimeFilePage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string): Race => ({ id, name, distanceMeters: null, plannedStart: '09:00:00', withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const looked: TimeFileView = {
  sheets: [''],
  sheet: 0,
  letters: null,
  rows: 160,
  firstRow: 1,
  headingsKnown: true,
  names: [],
  columns: [
    { index: 0, heading: 'Nr.', field: 'Number', samples: ['12', '7'] },
    { index: 2, heading: null, field: null, samples: ['Anna'] },
    { index: 3, heading: 'Zeit', field: 'Time', samples: ['48:42'] },
  ],
}
const nothing: TimeCheck = { added: 0, replaced: 0, present: 0, different: 0, skipped: 0, withoutTime: 0, races: [], several: [], rows: [], moreRows: 0, fileId: null }
const anna = { number: 12, firstName: 'Anna', lastName: 'Muster' }
const deleted = { number: 7, firstName: null, lastName: null }

let stored: EventView
let columns: () => Response
/** The answer to the check, which may take its time. */
let check: (choices: TimeChoices) => Response | Promise<Response>
let store: () => Response
let sent: { step: string; choices: TimeChoices }[]
let user: string
const notice = ref('')
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

async function open(rights: Right[] = ['SeeEvents', 'ManageTimes']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return json(stored)
    const step = url.replace('/api/events/e1/times', '')
    const choices = JSON.parse((init.body as FormData).get('choices') as string) as TimeChoices
    sent.push({ step, choices })
    return step === '/columns' ? columns() : step === '/check' ? check(choices) : store()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const session = { session: ref({ user }), notice, can: (right: Right) => rights.includes(right) }
  const Frame = defineComponent({ setup: () => (provideEvent(() => 'e1'), () => h(TimeFilePage)) })
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return { page, router }
}
type Page = Awaited<ReturnType<typeof open>>['page']

/** Waits for the reading of the file as well, which takes more than one round. */
const settle = () => new Promise((resolve) => setTimeout(resolve, 5)).then(flushPromises)
async function choose(page: Page) {
  const input = page.get<HTMLInputElement>('input[type="file"]')
  Object.defineProperty(input.element, 'files', { value: [new File(['inhalt'], 'zeiten.csv')], configurable: true })
  await input.trigger('change')
  await settle()
}
/** Opens the page, chooses a file and says that it has this kind of times. */
async function openWith(kind: 'RaceTime' | 'TimeOfDay' = 'RaceTime') {
  const opened = await open()
  await choose(opened.page)
  await set(opened.page, `input[value="${kind}"]`)
  return opened
}
/** Chooses a radio button or a checkbox, or fills a field if a value is given. */
async function set(page: Page, selector: string, value?: string) {
  await page.get(selector).setValue(value)
  await settle()
}
const primary = (page: Page) => page.find<HTMLButtonElement>('button.primary')
const status = (page: Page) => page.get('[role="status"]').text()
const table = (page: Page, label: string) =>
  page.findAll(`table[aria-label="${label}"] tbody tr`).map((row) => row.findAll('td').map((cell) => cell.text()))
const last = () => sent.at(-1)!

// Proves that nothing is stored before somebody has said what the times mean, and that what is shown is what is stored.
describe('TimeFilePage', () => {
  beforeEach(() => {
    stored = {
      id: 'e1', name: 'Herbstlauf', day: '2027-10-09', location: null, state: 'Planned', ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' }, ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }], closedAt: null, isPractice: false,
      races: [race('r1', '10 km'), race('r2', '5 km')],
    }
    sent = []
    user = 'Alex'
    notice.value = ''
    keepTimeFile(null)
    keepLeftOutTimes(null)
    columns = () => json(looked)
    check = () => json({ ...nothing, added: 156 })
    store = () => json({ ...nothing, added: 150, replaced: 6 })
  })

  it('stores running times once somebody has said that they are some', async () => {
    const { page, router } = await open()
    await choose(page)
    expect(page.findAll('input[type="radio"]').map((radio) => (radio.element as HTMLInputElement).checked)).toEqual([false, false])
    expect(status(page)).toBe('Wähle aus, dann siehst du, wie RunnersDesk die Zeiten versteht.')
    expect(primary(page).exists()).toBe(false)
    expect(sent.map((one) => one.step)).toEqual(['/columns'])
    expect(document.activeElement?.tagName).toBe('H1')

    await set(page, 'input[value="RaceTime"]')
    expect(last()).toMatchObject({ step: '/check', choices: { kind: 'RaceTime', firstRow: 1, columns: ['Number', null, null, 'Time'], replace: false } })

    const shown = last().choices
    expect(primary(page).text()).toBe('156 Zeiten übernehmen')
    await primary(page).trigger('click')
    await settle()
    expect(last()).toEqual({ step: '', choices: shown })
    expect(notice.value).toBe('156 Zeiten sind übernommen.')
    expect(router.currentRoute.value.path).toBe('/events/e1')
  })

  it('has a start for a race somebody has added elsewhere meanwhile', async () => {
    const { page } = await open()
    await choose(page)
    stored = { ...stored, races: [...stored.races, race('r3', 'Walking')] }
    await set(page, 'input[value="TimeOfDay"]')
    expect(page.find('#start-r3').exists()).toBe(true)
  })

  it('needs a start for times of day and never takes the planned one', async () => {
    const { page } = await openWith('TimeOfDay')
    expect(status(page)).toBe('Trage mindestens eine Startzeit ein, dann werden daraus Laufzeiten.')
    expect(page.findAll<HTMLInputElement>('input[type="time"]').map((field) => field.element.value)).toEqual(['', ''])
    expect(sent.map((one) => one.step)).toEqual(['/columns'])

    // A field of the browser leaves out seconds that are 0.
    await set(page, '#start-r1', '10:00')
    await set(page, '#start-r2', '10:15:30')
    expect(last().choices.starts).toEqual([{ raceId: 'r1', time: '10:00:00' }, { raceId: 'r2', time: '10:15:30' }])
    await set(page, '#ahead', '-30')
    expect(last().choices.clockAheadSeconds).toBe(-30)

    await set(page, '#start-r2', '')
    expect(last().choices.starts).toEqual([{ raceId: 'r1', time: '10:00:00' }])
    expect(primary(page).exists()).toBe(true)

    const requests = sent.length
    for (const wrong of ['1,5', '1.5', '', '86401']) {
      await set(page, '#ahead', wrong)
      expect(status(page)).toContain('ganze Sekunden')
      expect(primary(page).exists()).toBe(false)
    }
    expect(sent.length).toBe(requests)
  })

  it('shows the fastest and the slowest of each race in the order of the event', async () => {
    check = () => json({
      ...nothing,
      added: 2,
      withoutTime: 7,
      races: [
        { raceId: 'r2', times: 1, fastest: { ...deleted, timeMs: 1_075_000 }, slowest: { ...deleted, timeMs: 1_075_000 } },
        { raceId: 'r1', times: 88, fastest: { ...anna, timeMs: 2_052_300 }, slowest: { ...anna, timeMs: 4_900_000 } },
      ],
    })
    const { page } = await openWith()
    expect(table(page, 'Können diese Laufzeiten stimmen?')).toEqual([
      ['10 km', '88', '34:12,3 (Nr. 12, Anna Muster)', '1:21:40 (Nr. 12, Anna Muster)'],
      ['5 km', '1', '17:55 (Nr. 7, Gelöschte Person)', '17:55 (Nr. 7, Gelöschte Person)'],
    ])
    expect(status(page)).toContain('7 Personen in der Wertung bleiben ohne Zeit')
  })

  it.each([
    [10_000, 1_199_000, 'fast'],
    [10_000, 1_560_000, null],
    [10_000, 12_000_000, null],
    [10_000, 12_001_000, 'slow'],
    // Sprints are faster per kilometre than any long race.
    [100, 9_600, null],
    [100, 8_900, 'fast'],
    [null, 60_000, null],
    [null, 21_599_000, null],
    [null, 32_400_000, 'slow'],
  ])('judges %s m in %s ms as %s', (distanceMeters, fastest, odd) => {
    expect(oddTimes({ distanceMeters }, fastest)).toBe(odd)
  })

  it('says so when nobody can have run these times', async () => {
    stored.races[0]!.distanceMeters = 10_000
    const at = (timeMs: number) => ({ ...anna, timeMs })
    check = () => json({
      ...nothing,
      added: 5,
      races: [
        { raceId: 'r1', times: 3, fastest: at(38_400_000), slowest: at(40_000_000) },
        { raceId: 'r2', times: 2, fastest: at(1_200_000), slowest: at(2_000_000) },
      ],
    })
    const { page } = await openWith()
    expect(page.findAll('.note').map((one) => one.text())).toEqual(['Sind das Uhrzeiten? Bei 10 km wäre 10:40:00 die schnellste Laufzeit.'])
    await set(page, 'input[value="TimeOfDay"]')
    await set(page, '#start-r1', '09:00')
    await set(page, '#start-r2', '09:00')
    expect(page.findAll('.note').map((one) => one.text())).toEqual(['Stimmt die Startzeit? Bei 10 km wäre 10:40:00 die schnellste Laufzeit.'])
  })

  it('asks which of several times is right', async () => {
    check = ({ picks }) => json({
      ...nothing,
      added: picks.length,
      several: [{ ...anna, picked: picks[0]?.line ?? null, storedMs: null, times: [{ line: 102, timeMs: 2_945_000 }, { line: 118, timeMs: 3_107_000 }] }],
    })
    const { page } = await openWith()
    expect(page.get('label[for="several-12"]').text()).toBe('Anna Muster (12)')
    // The question is far below the button for taking the times over.
    const undecided = 'Für 1 Startnummer mit mehreren Zeiten ist noch keine gewählt. Sie steht weiter unten.'
    expect(page.findAll('.lead').map((one) => one.text())).toContain(undecided)
    expect(page.findAll('#several-12 option').map((option) => option.text())).toEqual(['Keine übernehmen', '49:05 (Zeile 102)', '51:47 (Zeile 118)'])
    expect(primary(page).exists()).toBe(false)

    await set(page, '#several-12', '118')
    expect(last().choices.picks).toEqual([{ number: 12, line: 118 }])
    expect(page.get<HTMLSelectElement>('#several-12').element.value).toBe('118')
    expect(page.findAll('.lead').map((one) => one.text())).not.toContain(undecided)
    expect(primary(page).text()).toBe('1 Zeit übernehmen')

    await set(page, '#several-12', '')
    expect(last().choices.picks).toEqual([])
  })

  // The stored time stays, so nothing is missing.
  it('does not ask for a choice when a time is stored already', async () => {
    const times = [{ line: 102, timeMs: 2_945_000 }, { line: 118, timeMs: 3_107_000 }]
    check = () => json({ ...nothing, several: [{ ...anna, picked: null, storedMs: 2_900_000, times }] })
    const { page } = await openWith()
    expect(page.find('#several-12').exists()).toBe(true)
    expect(page.text()).not.toContain('noch keine gewählt')
  })

  it('suggests laps if very many numbers have several times', async () => {
    const times = [{ line: 1, timeMs: 1 }, { line: 2, timeMs: 2 }]
    check = () => json({ ...nothing, several: Array.from({ length: 25 }, (_, i) => ({ ...anna, number: i + 1, picked: null, storedMs: null, times })) })
    const { page } = await openWith()
    expect(page.findAll('.several select').length).toBe(20)
    expect(page.text()).toContain('Es gibt noch 5 weitere. Stehen in der Datei vielleicht Rundenzeiten?')
  })

  it('replaces stored times only if somebody wants that', async () => {
    check = ({ replace }) => json({ ...nothing, different: replace ? 0 : 3, replaced: replace ? 3 : 0 })
    const { page } = await openWith()
    expect(primary(page).exists()).toBe(false)
    expect(page.text()).toContain('In dieser Datei ist nichts zu übernehmen.')
    expect(page.get('.replace').text()).toContain('3 Zeiten weichen von den gespeicherten ab.')

    await set(page, '.replace input')
    expect(last().choices.replace).toBe(true)
    expect(primary(page).text()).toBe('3 Zeiten übernehmen')
    // It stays, so that it can be taken back.
    expect(page.get('.replace').text()).toContain('(3 betroffen)')
  })

  it('says for each row why it is left out', async () => {
    const row = (line: number, over: Partial<CheckedTime>): CheckedTime =>
      ({ line, ...anna, timeMs: null, storedMs: null, problems: [], ...over })
    check = () => json({
      ...nothing,
      rows: [
        row(2, { ...deleted, number: 99, problems: [{ field: 'Number', kind: 'Unknown', text: '99' }] }),
        row(3, { timeMs: 2_922_000, storedMs: 3_000_000, problems: [{ field: 'Time', kind: 'Different', text: '12' }] }),
        row(4, { problems: [{ field: 'Time', kind: 'Invalid', text: '10:48' }] }),
        row(5, { problems: [{ field: 'Time', kind: 'StartUnknown', text: '12' }] }),
        row(6, { problems: [{ field: 'Time', kind: 'BeforeStart', text: '12' }] }),
      ],
      moreRows: 1,
    })
    const { page } = await openWith()
    expect(table(page, 'Das wird nicht übernommen')).toEqual([
      ['2', '99', '', 'Die Startnummer 99 ist nicht vergeben.'],
      ['3', '12', '48:42', 'Anna Muster hat schon die Zeit 50:00, und die bleibt.'],
      ['4', '12', '', '„10:48“ ist keine Laufzeit.'],
      ['5', '12', '', 'Für den Wettbewerb von Anna Muster fehlt die Startzeit.'],
      ['6', '12', '', 'Die Uhrzeit von Anna Muster liegt nicht nach dem Start.'],
    ])
    expect(page.text()).toContain('Hier stehen nur die ersten 5 Zeilen.')

    await set(page, 'input[value="TimeOfDay"]')
    await set(page, '#start-r1', '10:00')
    expect(page.text()).toContain('„10:48“ ist keine Uhrzeit mit Sekunden.')
  })

  it('lets somebody say which columns to take', async () => {
    columns = () => json({ ...looked, columns: looked.columns.map((column) => ({ ...column, field: null })) })
    const { page } = await openWith()
    expect(status(page)).toBe('Wähle die Spalten für Startnummer und Zeit.')
    expect(page.findAll('#column-Time option').map((option) => option.text())).toEqual(['Spalte wählen', 'Nr.', 'Spalte 3, zum Beispiel Anna', 'Zeit'])

    await set(page, '#column-Number', '0')
    await set(page, '#column-Time', '2')
    expect(last().choices.columns).toEqual(['Number', null, 'Time', null])
    await set(page, '#column-Time', '3')
    expect(last().choices.columns).toEqual(['Number', null, null, 'Time'])
  })

  it('never stores something else than what is shown', async () => {
    const answers: ((response: Response) => void)[] = []
    check = () => new Promise((resolve) => answers.push(resolve))
    const { page } = await openWith()
    answers[0]!(json({ ...nothing, added: 1, different: 1 }))
    await settle()
    expect(primary(page).element.disabled).toBe(false)

    // Two choices in a row, and the first answer comes last.
    await set(page, '.replace input')
    expect(primary(page).element.disabled).toBe(true)
    await set(page, '#column-Time', '2')
    answers[2]!(json({ ...nothing, added: 22 }))
    await settle()
    answers[1]!(json({ ...nothing, added: 11 }))
    await settle()
    expect(primary(page).text()).toBe('22 Zeiten übernehmen')
    expect(primary(page).element.disabled).toBe(false)
  })

  it('offers no button for an old answer if the check of the new choice got lost', async () => {
    columns = () => json({ ...looked, sheets: ['Lauf', 'Notizen'] })
    check = ({ replace }) => (replace ? new Promise(() => {}) : json({ ...nothing, added: 1, different: 1 }))
    const { page } = await openWith()
    await set(page, '.replace input')
    columns = () => json({}, 500)
    await set(page, '#sheet', '1')
    expect(page.find('[role="alert"]').exists()).toBe(true)
    expect(primary(page).element.disabled).toBe(true)
  })

  it('says that the stored time stays if somebody picks none of several', async () => {
    const times = [{ line: 2, timeMs: 1_200_000 }, { line: 3, timeMs: 1_260_000 }]
    check = () => json({ ...nothing, several: [{ ...anna, picked: null, storedMs: 1_320_000, times }] })
    const { page } = await openWith()
    expect(page.get('#several-12 option').text()).toBe('Gespeicherte Zeit 22:00 behalten')
  })

  it('checks again with a button after the check got lost', async () => {
    check = () => json({}, 500)
    const { page } = await openWith()
    expect(page.get('[role="alert"]').text()).toContain('Das hat nicht geklappt')
    const again = () => page.findAll('button').find((button) => button.text() === 'Noch einmal prüfen')
    check = () => json({ ...nothing, added: 2 })
    await again()!.trigger('click')
    await settle()
    expect(primary(page).text()).toBe('2 Zeiten übernehmen')
    expect(again()).toBeUndefined()
    expect(document.activeElement?.tagName).toBe('H1')
  })

  // What was stored counts, not what the check said: somebody else may have changed a number in between.
  it('keeps what was not taken over for the overview, and forgets it with the next file', async () => {
    const unknown: CheckedTime = {
      line: 9, number: 412, firstName: null, lastName: null, timeMs: null, storedMs: null, problems: [{ field: 'Number', kind: 'Unknown', text: '412' }],
    }
    const times = [{ line: 2, timeMs: 1_200_000 }, { line: 5, timeMs: 1_260_000 }]
    const several = [{ ...anna, picked: null, storedMs: null, times }, { ...deleted, picked: 7, storedMs: null, times }]
    store = () => json({ ...nothing, added: 1, rows: [unknown], moreRows: 3, several, fileId: 'f1' })
    const { page } = await openWith()
    await primary(page).trigger('click')
    await settle()
    expect(keptLeftOutTimes('e1', 'Alex')).toEqual({ eventId: 'e1', user: 'Alex', fileName: 'zeiten.csv', fileId: 'f1', kind: 'RaceTime', rows: [unknown], moreRows: 3, several: [several[0]] })
    expect(keptLeftOutTimes('e2', 'Alex')).toBeNull()
    page.unmount()

    store = () => json({ ...nothing, added: 1 })
    const next = await openWith()
    await primary(next.page).trigger('click')
    await settle()
    expect(keptLeftOutTimes('e1', 'Alex')).toBeNull()
  })

  it('stays and says it if storing does not work', async () => {
    store = () => json({}, 500)
    const { page, router } = await openWith()
    await primary(page).trigger('click')
    await settle()
    expect(page.get('[role="alert"]').text()).toContain('Das hat nicht geklappt')
    expect(router.currentRoute.value.path).toBe('/')
    expect(primary(page).element.disabled).toBe(false)
  })

  it('goes on after the computer was locked, but not for somebody else', async () => {
    const first = await openWith('TimeOfDay')
    await set(first.page, '#start-r1', '10:00')
    await set(first.page, '#ahead', '30')
    const before = last().choices
    first.page.unmount()

    const second = await open()
    await settle()
    expect(last()).toEqual({ step: '/check', choices: before })
    expect(second.page.get<HTMLInputElement>('#ahead').element.value).toBe('30')
    second.page.unmount()

    user = 'Kim'
    const third = await open()
    await settle()
    expect(third.page.text()).toContain('Datei mit den Zeiten')
  })

  it.each([
    ['in a closed event', ['ManageTimes'] as Right[], 'Closed' as const],
    ['without the right', ['SeeEvents'] as Right[], 'Planned' as const],
  ])('offers no file %s', async (_, rights, state) => {
    stored.state = state
    const { page } = await open(rights)
    expect(page.find('input[type="file"]').exists()).toBe(false)
  })

  it.each([
    [0, 'de', '0:00'],
    [2_922_000, 'de', '48:42'],
    [2_922_300, 'de', '48:42,3'],
    [2_922_040, 'en', '48:42.04'],
    [3_724_000, 'de', '1:02:04'],
  ])('writes %i ms in %s as %s', (ms, language, text) => {
    expect(timeText(ms, language)).toBe(text)
  })
})
