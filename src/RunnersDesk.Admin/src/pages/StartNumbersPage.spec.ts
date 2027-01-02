import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView } from '../events'
import type { Registration } from '../registrations'
import { sessionKey } from '../session'
import StartNumbersPage from './StartNumbersPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const autumn: EventView = {
  id: 'e1',
  name: 'Herbstlauf',
  day: '2027-10-09',
  location: null,
  state: 'Planned',
  ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' },
  ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }],
  closedAt: null, isPractice: false,
  races: [race('r1', '10 km'), race('r2', '5 km'), race('r3', 'Walking')],
}
const person = (id: string, raceId: string, lastName: string, number: number | null = null): Registration => ({
  id,
  raceId,
  number,
  firstName: 'Anna',
  lastName,
  gender: null,
  birthYear: null,
  birthDate: null,
  club: null,
  town: null,
  ageClass: null,
  hasTime: false,
  status: 'Regular',
  sameTime: false,
  deletesPerson: true,
  version: 1,
})
/** Nobody in "Walking" waits for a number. */
const people = [
  person('a3', 'r1', 'Test'),
  person('a1', 'r1', 'Muster'),
  person('b1', 'r2', 'Probe'),
  person('a2', 'r1', 'Öhm'),
  person('w', 'r3', 'Adler', 2),
]
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

let stored: EventView
let list: Registration[]
/** Every request that changes something, as `METHOD address`, with its body. */
let sent: [string, unknown][]
let reply: () => Response
const notice = ref('')

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return json(url.endsWith('/registrations') ? list : stored)
    sent.push([`${init.method} ${url}`, JSON.parse(init.body as string)])
    return reply()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const Frame = defineComponent({ setup: () => (provideEvent(() => 'e1'), () => h(StartNumbersPage)) })
  const session = { session: ref(null), notice, can: () => true }
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return { page, router }
}
type Page = Awaited<ReturnType<typeof open>>['page']

const answer = (page: Page, known: boolean) => page.findAll('input[type="radio"]')[known ? 0 : 1]!.setValue(true)
const field = (page: Page, name: string) => page.get<HTMLInputElement>(`input[aria-label="Erste Nummer für ${name}"]`)
/** The texts of all tables: table, row, cell. */
const tables = (page: Page) =>
  page.findAll('table').map((table) => table.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text())))
const give = (page: Page) => page.find<HTMLButtonElement>('button.primary')
async function press(page: Page) {
  await give(page).trigger('click')
  await flushPromises()
}

// Proves that the numbers shown are the numbers stored, and that nothing is given out before somebody has said that there are none.
describe('StartNumbersPage', () => {
  beforeEach(() => {
    stored = structuredClone(autumn)
    list = structuredClone(people)
    sent = []
    notice.value = ''
    reply = () => new Response(null, { status: 204 })
  })

  it('asks first and leads to the file if the numbers are fixed', async () => {
    const { page } = await open()
    expect(page.get('.lead').text()).toBe('4 Meldungen haben noch keine Startnummer.')
    expect(page.findAll<HTMLInputElement>('input[type="radio"]').map((i) => i.element.checked)).toEqual([false, false])
    expect(page.find('table, button.primary').exists()).toBe(false)
    await answer(page, true)
    expect(page.get('.fixed a').attributes('href')).toBe('/events/e1/registrations/file')
    expect(page.find('table, button.primary').exists()).toBe(false)
  })

  it('gives out the numbers it shows, in the order of the names', async () => {
    const { page, router } = await open()
    await answer(page, false)
    expect(tables(page)).toEqual([
      [['10 km', '3', '', '101 bis 103'], ['5 km', '1', '', '201']],
      [['101', 'Muster, Anna', '10 km'], ['103', 'Test, Anna', '10 km'], ['201', 'Probe, Anna', '5 km']],
    ])
    await field(page, '10 km').setValue('1')
    expect(tables(page)[0]![0]![3]).toBe('1 bis 4 (1 dazwischen ist schon vergeben)')
    expect(give(page).text()).toBe('4 Nummern vergeben')
    await press(page)
    const numbers = [
      { entryId: 'a1', number: 1 },
      { entryId: 'a2', number: 3 },
      { entryId: 'a3', number: 4 },
      { entryId: 'b1', number: 201 },
    ]
    expect(sent).toEqual([['POST /api/events/e1/start-numbers', numbers]])
    expect(router.currentRoute.value.path).toBe('/events/e1')
    expect(notice.value).toBe('4 Startnummern sind vergeben.')
  })

  it('leaves out a race whose field is empty', async () => {
    const { page } = await open()
    await answer(page, false)
    await field(page, '10 km').setValue(' ')
    expect(tables(page)[0]![0]![3]).toBe('keine')
    expect(give(page).text()).toBe('1 Nummer vergeben')
    await press(page)
    expect(sent[0]![1]).toEqual([{ entryId: 'b1', number: 201 }])
    await field(page, '5 km').setValue('')
    expect(give(page).element.disabled).toBe(true)
  })

  it.each(['abc', '0', '-1', '1,5', '999998', '1000000'])('does not take "%s" as first number', async (text) => {
    const { page } = await open()
    await answer(page, false)
    await field(page, '10 km').setValue(text)
    expect(field(page, '10 km').attributes('aria-invalid')).toBe('true')
    expect(page.get('.invalid').text()).toContain('Bitte eine Zahl ab 1')
    expect(give(page).element.disabled).toBe(true)
  })

  it('names races whose numbers overlap and gives out nothing', async () => {
    const { page } = await open()
    await answer(page, false)
    await field(page, '5 km').setValue('102')
    expect(page.get('[role="status"]').text()).toContain('Die Nummern von 10 km und 5 km überschneiden sich.')
    expect(give(page).element.disabled).toBe(true)
    expect(tables(page).length).toBe(1)
  })

  it('shows the new state if another desk was faster, and keeps what was typed', async () => {
    const { page, router } = await open()
    await answer(page, false)
    await field(page, '10 km').setValue('11')
    reply = () => json({ reason: 'NumberTaken' }, 409)
    list = [...list, person('late', 'r2', 'Späth', 12)]
    await press(page)
    expect(page.get('[role="alert"]').text()).toContain('Es ist noch keine Nummer vergeben.')
    expect(router.currentRoute.value.path).toBe('/')
    expect(tables(page)[0]![0]![3]).toBe('11 bis 14 (1 dazwischen ist schon vergeben)')
    reply = () => new Response(null, { status: 204 })
    await press(page)
    expect(sent.length).toBe(2)
    expect(router.currentRoute.value.path).toBe('/events/e1')
  })

  it('says that it did not work and gives the numbers once if somebody presses twice', async () => {
    const { page } = await open()
    await answer(page, false)
    reply = () => json({}, 500)
    give(page).element.click()
    give(page).element.click()
    await flushPromises()
    expect(sent.length).toBe(1)
    expect(page.get('[role="alert"]').text()).toContain('Das hat nicht geklappt.')
    expect(give(page).element.disabled).toBe(false)
  })

  it.each([
    ['everybody has a number', () => (list = [person('w', 'r3', 'Adler', 2)]), 'Alle Meldungen haben eine Startnummer.'],
    ['nobody is registered', () => (list = []), 'Es ist noch niemand gemeldet.'],
    ['the event is closed', () => (stored.state = 'Closed'), 'abgeschlossen'],
  ])('asks nothing when %s', async (_, prepare, expected) => {
    prepare()
    const { page } = await open()
    expect(page.text()).toContain(expected)
    expect(page.find('input, button.primary').exists()).toBe(false)
    expect(page.get('.heading a').text()).toBe('Zur Meldeliste')
  })
})
