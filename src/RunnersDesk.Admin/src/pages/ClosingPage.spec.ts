import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView } from '../events'
import { markRuns } from '../mark'
import type { Case, Cases, SameTime } from '../openCases'
import type { Registration } from '../registrations'
import { sessionKey, type Right } from '../session'
import { provideTiming } from '../timing'
import ClosingPage from './ClosingPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const oneCase = (id: string, more: Partial<Case> = {}): Case => ({
  id,
  raceId: 'r1',
  number: 1,
  firstName: 'Kim',
  lastName: 'Probe',
  timeMs: null,
  status: 'Regular',
  isOpen: true,
  reason: null,
  isTimeTyped: false,
  ...more,
})
const sameTime = (isOpen: boolean): SameTime => ({
  raceId: 'r2',
  timeMs: 1_500_000,
  isOpen,
  runners: ['a', 'b', 'c'].map((id, index) => ({ id, number: index + 1, firstName: 'Kim', lastName: 'Probe', position: isOpen ? null : 1 })),
})
const registration: Registration = {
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
  hasTime: true,
  status: 'Regular',
  sameTime: false,
  deletesPerson: true,
  version: 1,
}
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

let stored: EventView
let cases: Cases
let list: Registration[]
/** The cases cannot be loaded. */
let broken: boolean
/** Every request that changes something, with its body. */
let sent: [string, unknown][]
/** Answers a change; it may change `stored` and `cases` as the server would. */
let reply: () => Response
const notice = ref('')
/** The event in the address. */
const shown = ref('e1')
/** Answers the cases of the event e1 only after this. */
let slow: Promise<void>

async function open(rights: Right[] = ['SeeRegistrations', 'ManageTimes', 'ManageEvents']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/timing/events') return json({ taps: [], devices: [], now: Date.now() })
    if (init?.method === 'POST') {
      sent.push([url, JSON.parse(init.body as string)])
      return reply()
    }
    if (url === '/api/events/e2/cases') return json({ cases: [], sameTimes: [] })
    if (url.endsWith('/cases')) {
      const answer = json(cases, broken ? 500 : 200)
      await slow
      return answer
    }
    return json(url.endsWith('/registrations') ? list : { ...stored, id: shown.value })
  }))
  const session = { session: ref({ user: 'Alex' }), notice, can: (right: Right) => rights.includes(right) }
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  // The frame around the page loads the event and knows the clock of the server.
  const hub = { on: () => {}, onreconnecting: () => {}, onreconnected: () => {}, onclose: () => {}, start: () => Promise.resolve(), stop: () => Promise.resolve() }
  const Frame = defineComponent({ setup: () => (provideTiming(() => hub), provideEvent(() => shown.value), () => h(ClosingPage)) })
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

/** The open cases on the page itself, without those in the question. */
const lines = (page: Page) => page.findAll('li').filter((line) => !line.element.closest('dialog')).map((line) => line.text())
const dialog = (page: Page) => page.get<HTMLDialogElement>('dialog[open]')
/** A button somebody can see; the questions are in the page before they are asked. */
const button = (page: Page, text: string) =>
  page.findAll('button').find((one) => one.text() === text && !one.element.closest('dialog:not([open])'))
/** Asks for closing or reopening and says yes. */
async function confirm(page: Page, opener: string) {
  await button(page, opener)!.trigger('click')
  await dialog(page).get('button.primary').trigger('click')
  await flushPromises()
}

// Proves that nobody closes an event without knowing what is open, and that only the administration is offered to reopen it.
describe('ClosingPage', () => {
  beforeEach(() => {
    stored = {
      id: 'e1',
      name: 'Herbstlauf',
      day: '2027-10-09',
      location: null,
      state: 'Planned',
      ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' },
      ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }],
      races: [race('r1', '10 km'), race('r2', '5 km')],
      closedAt: null, isPractice: false,
    }
    cases = { cases: [], sameTimes: [] }
    list = [registration]
    broken = false
    shown.value = 'e1'
    slow = Promise.resolve()
    sent = []
    notice.value = ''
    reply = () => new Response(null, { status: 204 })
  })

  it('says on the page and in the question who misses a place because of the age class', async () => {
    list = [
      { ...registration, ageClass: null },
      { ...registration, id: 'b', ageClass: null, hasTime: false },
      { ...registration, id: 'c', ageClass: null, status: 'Disqualified' },
    ]
    const page = await open()
    const note = page.findAll('.note').find((one) => one.text().includes('Altersklasse') && !one.element.closest('dialog'))!
    expect(note.text()).toContain('Bei 1 Person im Ziel fehlt die Altersklasse')
    expect(note.get('a').attributes('href')).toBe('/events/e1/registrations?only=ageClass')
    await button(page, 'Veranstaltung abschließen')!.trigger('click')
    expect(dialog(page).text()).toContain('Bei 1 Person im Ziel fehlt die Altersklasse')
  })

  it('names what is open race by race, but nothing that is decided', async () => {
    cases = {
      cases: [
        oneCase('a'),
        oneCase('b'),
        oneCase('c', { timeMs: 2_000_000, status: 'DidNotStart' }),
        oneCase('d', { raceId: 'r2' }),
        oneCase('e', { status: 'DidNotFinish', isOpen: false }),
      ],
      sameTimes: [sameTime(true), sameTime(false)],
    }
    const page = await open()
    expect(lines(page)).toEqual([
      '10 km: 2 Personen ohne Zeit',
      '10 km: 1 Person gilt als nicht gestartet, hat aber eine Zeit',
      '5 km: 1 Person ohne Zeit',
      '5 km: 3 Personen mit derselben Zeit 25:00, die Reihenfolge ist offen',
    ])
    expect(page.get('a').attributes('href')).toBe('/events/e1/times/open')

    // Three people with one time are one case, as for the server.
    await confirm(page, 'Veranstaltung abschließen')
    expect(sent).toEqual([['/api/events/e1/close', { openCases: 5 }]])
  })

  it('warns in the question about open cases', async () => {
    cases.cases = [oneCase('a')]
    const page = await open()
    await button(page, 'Veranstaltung abschließen')!.trigger('click')
    expect(dialog(page).get('.note').text()).toContain('1 Fall ist noch offen.')
    expect(dialog(page).get('button.primary').text()).toBe('Trotzdem abschließen')
    await button(page, 'Abbrechen')!.trigger('click')
    expect(page.find('dialog[open]').exists()).toBe(false)
    expect(sent).toEqual([])
  })

  it('closes and then shows since when', async () => {
    const runs = markRuns.value
    const page = await open()
    expect(page.text()).toContain('Es ist nichts offen.')
    const closedAt = new Date()
    closedAt.setHours(14, 12, 0, 0)
    reply = () => {
      stored = { ...stored, state: 'Closed', closedAt: closedAt.getTime() }
      return new Response(null, { status: 204 })
    }
    await button(page, 'Veranstaltung abschließen')!.trigger('click')
    expect(dialog(page).find('.note').exists()).toBe(false)
    expect(dialog(page).get('button.primary').text()).toBe('Abschließen')
    await dialog(page).get('button.primary').trigger('click')
    await flushPromises()

    expect(sent).toEqual([['/api/events/e1/close', { openCases: 0 }]])
    expect(notice.value).toBe('„Herbstlauf“ ist abgeschlossen.')
    expect(markRuns.value).toBe(runs + 1)
    expect(page.find('dialog[open]').exists()).toBe(false)
    expect(document.activeElement).toBe(page.get('h1').element)
    expect(page.get('.lead').text()).toBe('Abgeschlossen: heute, 14:12 Uhr')
    expect(button(page, 'Veranstaltung abschließen')).toBeUndefined()
    expect(page.get('a').attributes('href')).toBe('/events/e1/results')
  })

  it('shows the new cases if something has changed meanwhile, and asks again', async () => {
    const page = await open()
    reply = () => {
      cases = { ...cases, cases: [oneCase('a'), oneCase('b')] }
      return json({ reason: 'ChangedMeanwhile' }, 409)
    }
    await confirm(page, 'Veranstaltung abschließen')
    expect(dialog(page).get('[role="alert"]').text()).toContain('Inzwischen hat sich etwas geändert.')
    expect(dialog(page).get('.note').text()).toContain('2 Fälle sind noch offen.')
    expect(notice.value).toBe('')

    reply = () => new Response(null, { status: 204 })
    await dialog(page).get('button.primary').trigger('click')
    await flushPromises()
    expect(sent.map(([, body]) => body)).toEqual([{ openCases: 0 }, { openCases: 2 }])
  })

  it('lets only the administration reopen the event', async () => {
    stored = { ...stored, state: 'Closed', closedAt: Date.now() }
    const other = await open(['SeeRegistrations', 'ManageTimes'])
    expect(button(other, 'Wieder öffnen')).toBeUndefined()
    expect(other.get('section').text()).toContain('Das macht die Vereinsverwaltung.')

    const page = await open()
    reply = () => {
      stored = { ...stored, state: 'Planned', closedAt: null }
      return new Response(null, { status: 204 })
    }
    await confirm(page, 'Wieder öffnen')
    expect(sent).toEqual([['/api/events/e1/reopen', {}]])
    expect(notice.value).toBe('„Herbstlauf“ ist wieder offen.')
    expect(button(page, 'Veranstaltung abschließen')).toBeDefined()
  })

  it('keeps the question open after a failure', async () => {
    const page = await open()
    reply = () => new Response(null, { status: 500 })
    await confirm(page, 'Veranstaltung abschließen')
    expect(dialog(page).get('[role="alert"]').text()).toContain('Das hat nicht geklappt')
    expect(notice.value).toBe('')
    // The next time it begins without the old message.
    await button(page, 'Abbrechen')!.trigger('click')
    await button(page, 'Veranstaltung abschließen')!.trigger('click')
    expect(dialog(page).find('[role="alert"]').exists()).toBe(false)
  })

  it('never shows the open cases of another event', async () => {
    cases.cases = [oneCase('a')]
    let answer = () => {}
    slow = new Promise((resolve) => (answer = resolve))
    const page = await open()
    shown.value = 'e2'
    await flushPromises()
    answer()
    await flushPromises()
    expect(lines(page)).toEqual([])
    expect(page.text()).toContain('Es ist nichts offen.')
  })

  it('does not offer closing without knowing what is open', async () => {
    broken = true
    const page = await open()
    expect(button(page, 'Veranstaltung abschließen')).toBeUndefined()
    expect(page.text()).not.toContain('Es ist nichts offen.')
    broken = false
    await button(page, 'Noch einmal versuchen')!.trigger('click')
    await flushPromises()
    expect(button(page, 'Veranstaltung abschließen')).toBeDefined()
  })

  it('says that nobody has a time yet', async () => {
    list = [{ ...registration, hasTime: false }]
    const page = await open()
    expect(page.get('.note').text()).toBe('Noch hat niemand eine Zeit.')
    expect(page.text()).not.toContain('Es ist nichts offen.')
  })
})
