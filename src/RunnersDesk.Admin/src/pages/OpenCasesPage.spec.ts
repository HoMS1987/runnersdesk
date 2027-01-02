import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView } from '../events'
import type { Case, Cases, SameTime } from '../openCases'
import { sessionKey } from '../session'
import OpenCasesPage from './OpenCasesPage.vue'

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
  races: [race('r1', '10 km'), race('r2', '5 km')],
}
const person = (id: string, number: number | null, lastName: string | null, more: Partial<Case> = {}): Case => ({
  id,
  raceId: 'r1',
  number,
  firstName: lastName && 'Kim',
  lastName,
  timeMs: null,
  status: 'Regular',
  isOpen: true,
  reason: null,
  isTimeTyped: false,
  ...more,
})
const runner = (id: string, number: number, lastName: string, position: number | null = null) => ({ id, number, firstName: 'Kim', lastName, position })
const same = (timeMs: number, runners: SameTime['runners'], raceId = 'r1'): SameTime => ({
  raceId,
  timeMs,
  isOpen: runners.some((one) => one.position === null),
  runners,
})
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

let stored: EventView
let cases: Cases
/** Every request that changes something, as address below the cases, with its body. */
let sent: [string, unknown][]
/** Answers a change; it may change `cases` as the server would. */
let reply: () => Response
/** The cases cannot be loaded. */
let broken: boolean
const notice = ref('')

async function open(rights = ['ManageTimes']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return url.endsWith('/cases') ? json(cases, broken ? 500 : 200) : json(stored)
    sent.push([url.replace('/api/events/e1/cases/', ''), JSON.parse(init.body as string)])
    return reply()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const Frame = defineComponent({ setup: () => (provideEvent(() => 'e1'), () => h(OpenCasesPage)) })
  const session = { session: ref(null), notice, can: (right: string) => rights.includes(right) }
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

/** Without the last column, which holds the choice. */
const rows = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td').slice(0, 4).map((cell) => cell.text()))
const left = (page: Page) => page.get('p[role="status"]').text()
const choice = (page: Page, name: string) => page.get<HTMLSelectElement>(`select[aria-label="Entscheidung für ${name}"]`)
async function choose(field: ReturnType<typeof choice>, value: string) {
  await field.setValue(value)
  await flushPromises()
}
const done = () => new Response(null, { status: 204 })

// Proves that the page asks what is open, stores each answer at once and never shows something the server has not stored.
describe('OpenCasesPage', () => {
  beforeEach(() => {
    stored = structuredClone(autumn)
    cases = { cases: [], sameTimes: [] }
    sent = []
    notice.value = ''
    reply = done
    broken = false
  })

  it('lists people by race and number and says why', async () => {
    cases.cases = [
      person('x', 1, 'Zweitens', { raceId: 'r2' }),
      person('n', null, 'Ohne'),
      person('b', 12, 'Spät', { timeMs: 2_922_000, status: 'DidNotStart' }),
      person('a', 5, 'Früh', { timeMs: 2_400_000, status: 'Disqualified', isOpen: false }),
      person('g', 20, null, { status: 'DidNotFinish', isOpen: false }),
    ]
    const page = await open()
    expect(rows(page)).toEqual([
      ['5', 'Kim Früh', '10 km', 'Die Zeit 40:00 zählt nicht'],
      ['12', 'Kim Spät', '10 km', 'Gilt als nicht gestartet, hat aber die Zeit 48:42'],
      ['20', 'Gelöschte Person', '10 km', 'Keine Zeit gespeichert'],
      ['', 'Kim Ohne', '10 km', 'Keine Zeit gespeichert'],
      ['1', 'Kim Zweitens', '5 km', 'Keine Zeit gespeichert'],
    ])
    expect(left(page)).toBe('Noch 3 Fälle offen.')
    expect(page.findAll('th').map((one) => one.text())).toEqual(['Nr.', 'Name', 'Wettbewerb', 'Warum hier', 'Entscheidung'])
    expect(page.get('.heading a').text()).toBe('Später klären')
    expect(choice(page, 'Kim Früh').element.value).toBe('Disqualified')
    expect(choice(page, 'Kim Früh').findAll('option').map((one) => one.text())).toEqual([
      'Zeit 40:00 zählt', 'Nicht gestartet', 'Aufgegeben', 'Disqualifiziert',
    ])
    expect(page.findAll('td button').map((one) => one.attributes('aria-label'))).toEqual([
      'Zeit eintragen für Kim Ohne', 'Zeit eintragen für Kim Zweitens',
    ])
    expect(page.text()).not.toContain('Gleiche Zeit')
  })

  it('stores a decision at once and leaves the row where it is', async () => {
    cases.cases = [person('a', 5, 'Früh'), person('b', 12, 'Spät')]
    const page = await open()
    reply = () => {
      cases.cases[0] = { ...cases.cases[0]!, status: 'DidNotStart', isOpen: false }
      return done()
    }
    await choose(choice(page, 'Kim Früh'), 'DidNotStart')
    expect(sent).toEqual([['a/status', { status: 'DidNotStart' }]])
    expect(left(page)).toBe('Noch 1 Fall offen.')
    expect(rows(page).map((row) => row[0])).toEqual(['5', '12'])
    expect(choice(page, 'Kim Früh').element.value).toBe('DidNotStart')
  })

  it.each([
    ['a refusal', () => json({ reason: 'Closed' }, 409), 'Die Veranstaltung wurde inzwischen abgeschlossen. Deshalb hat sich nichts geändert.'],
    ['a missing registration', () => new Response(null, { status: 404 }), 'Inzwischen hat sich etwas geändert.'],
    ['an error', () => new Response(null, { status: 500 }), 'Das wurde nicht gespeichert.'],
  ])('shows what is stored after %s', async (_, answer, text) => {
    cases.cases = [person('a', 5, 'Früh')]
    const page = await open()
    reply = answer
    await choose(choice(page, 'Kim Früh'), 'DidNotStart')
    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(choice(page, 'Kim Früh').element.value).toBe('Regular')
  })

  it('goes back to what was stored when the server cannot be reached at all', async () => {
    cases.cases = [person('a', 5, 'Früh')]
    cases.sameTimes = [same(100_000, [runner('b', 1, 'B', 1), runner('c', 2, 'C', 2)])]
    const page = await open()
    reply = () => {
      throw new TypeError('Failed to fetch')
    }
    broken = true
    await choose(choice(page, 'Kim Früh'), 'DidNotStart')
    expect(choice(page, 'Kim Früh').element.value).toBe('Regular')
    const first = page.get<HTMLSelectElement>('.group select')
    await choose(first, 'shared')
    expect(first.element.value).toBe('b')
  })

  it('shows that the event is closed when somebody else closed it', async () => {
    cases.cases = [person('a', 5, 'Früh')]
    const page = await open()
    reply = () => {
      stored.state = 'Closed'
      return json({ reason: 'Closed' }, 409)
    }
    await choose(choice(page, 'Kim Früh'), 'DidNotStart')
    expect(page.find('.note').exists()).toBe(true)
    expect(page.find('select').exists()).toBe(false)
  })

  it('moves the focus when a time counts again and its row is gone', async () => {
    cases.cases = [person('a', 5, 'Früh', { timeMs: 2_400_000, status: 'Disqualified', isOpen: false })]
    const page = await open()
    expect(left(page)).toBe('Es ist nichts offen.')
    expect(page.get('.heading a').text()).toBe('Weiter zur Übersicht')
    reply = () => {
      cases.cases = []
      return done()
    }
    await choose(choice(page, 'Kim Früh'), 'Regular')
    expect(page.find('table').exists()).toBe(false)
    expect(document.activeElement).toBe(page.get('h1').element)
  })

  it('stores the reason of a disqualification once, and only there', async () => {
    cases.cases = [
      person('a', 5, 'Früh', { status: 'Disqualified', isOpen: false }),
      person('b', 12, 'Spät', { status: 'DidNotFinish', isOpen: false }),
      person('c', 13, null, { status: 'Disqualified', isOpen: false }),
      person('d', 14, 'Kurz', { status: 'Disqualified', isOpen: false, reason: 'Falsche Strecke' }),
    ]
    const page = await open()
    const fields = page.findAll<HTMLInputElement>('.reason input')
    expect(fields.map((one) => [one.attributes('aria-label'), one.element.value])).toEqual([
      ['Grund (freiwillig) für Kim Früh', ''],
      ['Grund (freiwillig) für Kim Kurz', 'Falsche Strecke'],
    ])
    await fields[0]!.trigger('blur')
    expect(sent).toEqual([])

    // What somebody types elsewhere stays while the answer is under way.
    reply = () => {
      cases.cases[0]!.reason = 'Abgekürzt'
      return done()
    }
    await fields[0]!.setValue(' Abgekürzt ')
    await fields[0]!.trigger('keydown', { key: 'Enter' })
    await fields[0]!.trigger('blur')
    await fields[1]!.setValue('Falsche Runde')
    await flushPromises()
    expect(sent).toEqual([['a/status', { status: 'Disqualified', reason: 'Abgekürzt' }]])
    expect(fields.map((one) => one.element.value)).toEqual(['Abgekürzt', 'Falsche Runde'])

    // After a failure the text is still there, and leaving the field tries again.
    reply = () => new Response(null, { status: 500 })
    await fields[1]!.trigger('blur')
    await flushPromises()
    expect(page.get('[role="alert"]').text()).toContain('Das wurde nicht gespeichert.')
    expect(fields[1]!.element.value).toBe('Falsche Runde')
    await fields[1]!.trigger('blur')
    await flushPromises()
    expect(sent).toHaveLength(3)

    // It belonged to this decision, so it does not come back with a later one.
    for (const status of ['DidNotStart', 'Disqualified'] as const) {
      reply = () => {
        cases.cases[3] = { ...cases.cases[3]!, status, reason: null }
        return done()
      }
      await choose(choice(page, 'Kim Kurz'), status)
    }
    expect(page.findAll<HTMLInputElement>('.reason input')[1]!.element.value).toBe('')

    reply = done
    await fields[0]!.setValue(' ')
    await fields[0]!.trigger('blur')
    await flushPromises()
    expect(sent.at(-1)).toEqual(['a/status', { status: 'Disqualified', reason: null }])
  })

  it('asks who of two was first', async () => {
    cases.sameTimes = [same(2_380_000, [runner('a', 5, 'Früh'), runner('b', 12, 'Spät')])]
    const page = await open()
    expect(page.get('.group label').text()).toBe('10 km, 39:40: Wer war zuerst im Ziel?')
    const first = page.get<HTMLSelectElement>('.group select')
    expect(first.findAll('option').map((one) => one.text())).toEqual(['Noch offen', 'Kim Früh (Nr. 5)', 'Kim Spät (Nr. 12)', 'Gemeinsamer Platz'])
    expect(first.element.value).toBe('')
    const place = (a: number | null, b: number | null) => ({ positions: [{ id: 'a', position: a }, { id: 'b', position: b }] })
    for (const [value, a, b] of [['b', 2, 1], ['a', 1, 2], ['shared', 1, 1], ['', null, null]] as const) {
      reply = () => {
        cases.sameTimes = [same(2_380_000, [runner('a', 5, 'Früh', a), runner('b', 12, 'Spät', b)])]
        return done()
      }
      await choose(first, value)
      expect(sent.pop()).toEqual(['same-time', place(a, b)])
      expect(first.element.value).toBe(value)
    }

    reply = () => json({ reason: 'ChangedMeanwhile' }, 409)
    await choose(first, 'a')
    expect(first.element.value).toBe('')
    expect(page.get('[role="alert"]').text()).toContain('Inzwischen hat sich etwas geändert.')
  })

  it('stores the order of three once all of them have a number', async () => {
    const three = (...at: (number | null)[]) => [same(100_000, [runner('a', 1, 'A', at[0]), runner('b', 2, 'B', at[1]), runner('c', 3, 'C', at[2])])]
    cases.sameTimes = three(null, null, null)
    const page = await open()
    const fields = () => page.findAll<HTMLSelectElement>('fieldset select')
    const values = () => fields().map((one) => one.element.value)
    await choose(fields()[0]!, '2')
    await choose(fields()[1]!, '1')
    expect(sent).toEqual([])
    expect(left(page)).toBe('Noch 1 Fall offen.')
    reply = () => {
      cases.sameTimes = three(2, 1, 2)
      return done()
    }
    await choose(fields()[2]!, '2')
    const order = (...at: (number | null)[]) => ({ positions: at.map((position, i) => ({ id: 'abc'[i], position })) })
    expect(sent.pop()).toEqual(['same-time', order(2, 1, 2)])
    expect(left(page)).toBe('Es ist nichts offen.')

    // Taking back one number opens the case again but keeps the others in their fields.
    reply = () => {
      cases.sameTimes = three(null, null, null)
      return done()
    }
    await choose(fields()[1]!, '')
    expect(sent.pop()).toEqual(['same-time', order(null, null, null)])
    expect(values()).toEqual(['2', '', '2'])

    reply = () => new Response(null, { status: 500 })
    await choose(fields()[1]!, '3')
    expect(values()).toEqual(['', '', ''])

    cases.sameTimes = three(1, 2, 3)
    const decided = await open()
    const last = () => decided.findAll<HTMLSelectElement>('fieldset select').map((one) => one.element.value)
    await choose(decided.findAll<HTMLSelectElement>('fieldset select')[1]!, '')
    expect(last()).toEqual(['1', '2', '3'])
  })

  it('takes a typed time', async () => {
    cases.cases = [person('a', 5, 'Früh')]
    const page = await open()
    await page.get('td button').trigger('click')
    const dialog = page.get<HTMLDialogElement>('dialog')
    expect(dialog.get('h2').text()).toBe('Zeit für Kim Früh')
    const save = async (text: string) => {
      await dialog.get('input').setValue(text)
      await dialog.get('form').trigger('submit')
      await flushPromises()
    }
    reply = () => json({ reason: 'Time' }, 422)
    await save('48')
    expect(dialog.get('.invalid').text()).toContain('Schreib die Laufzeit mit Minuten und Sekunden')
    expect(document.activeElement).toBe(dialog.get('input').element)
    reply = () => json({ reason: 'HasTime' }, 409)
    await save('48:42')
    expect(dialog.get('[role="alert"]').text()).toContain('Inzwischen ist eine Zeit aus einer Datei gespeichert')
    expect(dialog.element.open).toBe(true)

    reply = () => {
      cases.cases = [person('a', 5, 'Früh', { timeMs: 2_922_000, isOpen: false, isTimeTyped: true })]
      return done()
    }
    await save('48:42')
    expect(sent.at(-1)).toEqual(['a/time', { time: '48:42', knownMs: null }])
    expect(dialog.element.open).toBe(false)
    expect(notice.value).toBe('Die Zeit für Kim Früh ist gespeichert.')
    expect(left(page)).toBe('Es ist nichts offen.')
    expect(rows(page)).toEqual([['5', 'Kim Früh', '10 km', 'Zeit 48:42, von Hand eingetragen']])
  })

  it('puts a typed time right and takes it away', async () => {
    cases.cases = [
      person('a', 5, 'Früh', { timeMs: 292_000, isOpen: false, isTimeTyped: true }),
      person('b', 6, 'Datei', { timeMs: 2_400_000, isOpen: false, status: 'Disqualified' }),
    ]
    const page = await open()
    // The time of the other one comes from a file.
    expect(page.findAll('td button').map((one) => one.attributes('aria-label'))).toEqual(['Zeit ändern für Kim Früh'])
    const button = page.get('td button')
    const dialog = page.get<HTMLDialogElement>('dialog')
    const save = async (text: string) => {
      await dialog.get('input').setValue(text)
      await dialog.get('form').trigger('submit')
      await flushPromises()
    }

    await button.trigger('click')
    expect(dialog.get('input').element.value).toBe('4:52')
    // Somebody at another computer was faster.
    reply = () => {
      cases.cases[0]!.timeMs = 2_700_000
      return json({ reason: 'ChangedMeanwhile' }, 409)
    }
    await save('45:20')
    expect(sent.at(-1)).toEqual(['a/time', { time: '45:20', knownMs: 292_000 }])
    expect(dialog.get('[role="alert"]').text()).toContain('an einem anderen Computer geändert')
    expect(rows(page)[0]![3]).toBe('Zeit 45:00, von Hand eingetragen')

    await button.trigger('click')
    expect(dialog.get('input').element.value).toBe('45:00')
    reply = () => {
      cases.cases[0] = person('a', 5, 'Früh')
      return done()
    }
    await save('')
    expect(sent.at(-1)).toEqual(['a/time', { time: '', knownMs: 2_700_000 }])
    expect(notice.value).toBe('Kim Früh hat keine Zeit mehr.')
    expect(left(page)).toBe('Noch 1 Fall offen.')
    expect(page.get('td button').text()).toBe('Zeit eintragen')
  })

  it('shows nothing to decide in a closed event', async () => {
    stored.state = 'Closed'
    cases.cases = [person('a', 5, 'Früh')]
    const page = await open()
    expect(page.find('.note').exists()).toBe(true)
    expect(page.find('select').exists()).toBe(false)
  })

  it('can be loaded again after a failure', async () => {
    cases.cases = [person('a', 5, 'Früh')]
    broken = true
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die offenen Fälle konnten nicht geladen werden.')
    expect(left(page)).toBe('')
    broken = false
    await page.get('button').trigger('click')
    await flushPromises()
    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(left(page)).toBe('Noch 1 Fall offen.')
  })
})
