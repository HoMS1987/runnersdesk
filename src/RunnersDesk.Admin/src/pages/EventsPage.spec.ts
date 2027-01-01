import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { sessionKey, type Right } from '../session'
import EventsPage from './EventsPage.vue'

enableAutoUnmount(afterEach)
afterEach(() => vi.useRealTimers())

// Test data only; no real club or runner data.
const event = { id: 'e1', name: 'Herbstlauf 2027', day: '2027-10-09', location: 'Musterdorf', state: 'Planned', runners: 1183, hasTimes: false, isPractice: false }
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
/** The bodies that were sent. */
let sent: unknown[]

/** What the server knows about practising. */
let practice: { isOffered: boolean; eventId: string | null }

/** The open message of the frame that stays. */
const warning = ref('')
/** The races of each event; without an entry the server cannot say them. */
let races: Record<string, { name: string; plannedStart: string | null }[]>

/** Answers reading one event. */
function one(url: string): Response {
  const found = races[url.replace('/api/events/', '')]
  return found ? json({ races: found }) : json({}, 503)
}

async function open(answer: () => Response, rights: Right[] = ['SeeEvents', 'ManageEvents'], reply = () => json({ id: 'e9' })) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return url === '/api/practice' ? json(practice) : url === '/api/events' ? answer() : one(url)
    sent.push(JSON.parse(init.body as string))
    return reply()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const session = { session: ref(null), failed: ref(false), notice: ref(''), warning, newPassword: ref(null), reload: () => Promise.resolve(), can: (right: Right) => rights.includes(right) }
  const page = mount(EventsPage, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return { page, router }
}
type Page = Awaited<ReturnType<typeof open>>['page']

const button = (page: Page, text: string) => page.findAll('button').find((one) => one.text() === text)
/** The texts of all rows, cell by cell. */
const rows = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))

// Proves that the list says what matters about each event and that a new one can be created with the least that is needed.
describe('EventsPage', () => {
  beforeEach(() => {
    sent = []
    races = {}
    warning.value = ''
    practice = { isOffered: false, eventId: null }
  })

  it('creates the practice event after explaining it, and opens it', async () => {
    practice.isOffered = true
    const { page, router } = await open(() => json([]))
    await button(page, 'Übungslauf anlegen')!.trigger('click')
    const dialog = page.get<HTMLDialogElement>('dialog[aria-labelledby="practice-create"]')
    expect(dialog.element.open).toBe(true)
    expect(dialog.text()).toContain('Eure echten Veranstaltungen und die Läuferdatei ändern sich dabei nicht.')
    expect(sent).toEqual([])

    await dialog.get('.primary').trigger('click')
    await flushPromises()
    expect(sent).toEqual([{ name: 'Übungslauf', again: false }])
    expect(router.currentRoute.value.path).toBe('/events/e9')
  })

  it.each([
    ['switched off', false, null, ['SeeEvents', 'ManageEvents']],
    ['there already', true, 'e1', ['SeeEvents', 'ManageEvents']],
    ['not for this person', true, null, ['SeeEvents']],
  ] as [string, boolean, string | null, Right[]][])('offers no practice event if it is %s', async (_, isOffered, eventId, rights) => {
    practice = { isOffered, eventId }
    const { page } = await open(() => json([event]), rights)
    expect(button(page, 'Übungslauf anlegen')).toBeUndefined()
  })

  it('marks the practice event in the list', async () => {
    const { page } = await open(() => json([{ ...event, name: 'Übungslauf', isPractice: true }, { ...event, id: 'e2' }]))
    expect(page.findAll('tbody tr').map((row) => row.find('.mark').exists())).toEqual([true, false])
    expect(page.get('.mark').text()).toBe('Übung')
  })

  it('lists the events with day, place, people and state', async () => {
    const { page } = await open(() => json([
      event,
      { ...event, id: 'e2', name: 'Osterlauf 2027', day: '2027-03-28', location: null, runners: 142, hasTimes: true },
      { ...event, id: 'e3', name: 'Herbstlauf 2026', day: '2026-10-10', runners: 0, state: 'Closed', hasTimes: true },
    ]))

    expect(rows(page)).toEqual([
      ['Herbstlauf 2027', 'Sa., 09.10.2027', 'Musterdorf', '1.183', 'Geplant'],
      ['Osterlauf 2027', 'So., 28.03.2027', '', '142', 'Ergebnisse da, noch nicht abgeschlossen'],
      ['Herbstlauf 2026', 'Sa., 10.10.2026', 'Musterdorf', '0', 'Abgeschlossen'],
    ])
    expect(page.findAll('tbody a').map((link) => link.attributes('href'))).toEqual(['/events/e1', '/events/e2', '/events/e3'])
    // In a narrow window the heading of a column stands next to each value.
    expect(page.findAll('tbody tr:first-child td').map((cell) => cell.attributes('data-label'))).toEqual(['Veranstaltung', 'Tag', 'Ort', 'Teilnehmer', 'Stand'])
  })

  it('creates an event and opens it', async () => {
    const { page, router } = await open(() => json([]))
    expect(page.text()).toContain('Es gibt noch keine Veranstaltung.')
    await page.get('button').trigger('click')
    await page.get('#new-name').setValue('Osterlauf 2028')
    await page.get('#new-day').setValue('2028-04-16')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(sent).toEqual([{ name: 'Osterlauf 2028', day: '2028-04-16', location: '', templateId: null }])
    expect(warning.value).toBe('')
    expect(router.currentRoute.value.path).toBe('/events/e9/prepare')
    expect(page.get<HTMLDialogElement>('dialog').element.open).toBe(false)
  })

  it.each([
    ['name', '  ', '2028-04-16', '#new-name', 'Bitte einen Namen eintragen.'],
    ['day', 'Osterlauf', '', '#new-day', 'Bitte einen vollständigen Tag eintragen.'],
    ['year', 'Osterlauf', '0202-04-16', '#new-day', 'Bitte einen vollständigen Tag eintragen.'],
  ])('does not create an event without a %s and goes to the field', async (_, name, day, field, message) => {
    const { page } = await open(() => json([]))
    await page.get('button').trigger('click')
    await page.get('#new-name').setValue(name)
    await page.get('#new-day').setValue(day)
    expect(page.find('.invalid').exists()).toBe(false)

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(sent).toEqual([])
    expect(document.activeElement).toBe(page.get(field).element)
    expect(page.get(`#${page.get(field).attributes('aria-describedby')}`).text()).toBe(message)
    expect(page.findAll('.invalid')).toHaveLength(1)
  })

  it('keeps what was typed if creating fails, and starts empty the next time', async () => {
    const { page, router } = await open(() => json([]), undefined, () => json({}, 500))
    await page.get('button').trigger('click')
    await page.get('#new-name').setValue('Osterlauf')
    await page.get('#new-day').setValue('2028-04-16')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(page.get('dialog [role="alert"]').text()).toContain('konnte nicht angelegt werden')
    expect(page.get<HTMLInputElement>('#new-name').element.value).toBe('Osterlauf')
    expect(router.currentRoute.value.path).toBe('/')

    page.get<HTMLDialogElement>('dialog').element.close()
    await page.get('button').trigger('click')
    expect(page.get<HTMLInputElement>('#new-name').element.value).toBe('')
    expect(page.find('dialog [role="alert"]').exists()).toBe(false)
  })

  /** Earlier events, and the invented one, which is no template. */
  const earlier = [
    { ...event, id: 'e0', name: 'Übungslauf', isPractice: true },
    { ...event, id: 'e3', name: 'Herbstlauf 2026', day: '2026-10-10', state: 'Closed' },
    { ...event, id: 'e4', name: 'Osterlauf 2026', day: '2026-04-05', location: null, state: 'Closed' },
  ]
  /** What the three fields hold. */
  const fields = (page: Page) => ['#new-name', '#new-day', '#new-location'].map((field) => page.get<HTMLInputElement>(field).element.value)

  it('fills in a new event from an earlier one, shows what is copied and asks to check it', async () => {
    vi.setSystemTime('2027-01-01T12:00:00')
    races.e3 = [{ name: '10 km', plannedStart: '10:00:00' }, { name: '5 km', plannedStart: null }, { name: 'Bambinilauf', plannedStart: '09:30:00' }]
    const { page, router } = await open(() => json(earlier))
    await button(page, 'Neue Veranstaltung')!.trigger('click')
    const dialog = page.get('dialog[aria-labelledby="new-event-title"]')
    expect(dialog.findAll('option').map((option) => option.text())).toEqual(['Ohne Vorlage', 'Herbstlauf 2026', 'Osterlauf 2026'])
    expect(dialog.get<HTMLSelectElement>('#new-template').element.value).toBe('')
    expect(fields(page)).toEqual(['', '', ''])
    expect(dialog.find('#new-day-hint').exists()).toBe(false)

    await dialog.get('#new-template').setValue('e3')
    await flushPromises()
    expect(fields(page)).toEqual(['Herbstlauf 2027', '2027-10-09', 'Musterdorf'])
    expect(dialog.get('[role="status"]').text()).toBe(
      'Wird übernommen: 10 km (Start 10:00 Uhr), 5 km und Bambinilauf (Start 09:30 Uhr), dazu Streckenlängen und Altersklassen.'
      + 'Meldungen, Startnummern und Zeiten bleiben bei „Herbstlauf 2026“.',
    )
    expect(dialog.get(`#${dialog.get('#new-day').attributes('aria-describedby')}`).text()).toBe('Vorschlag: Samstag wie bei „Herbstlauf 2026“. Bitte prüfen.')

    // Whoever has chosen the day has checked it.
    await dialog.get('#new-day').setValue('2027-10-16')
    expect(dialog.find('#new-day-hint').exists()).toBe(false)
    await dialog.get('form').trigger('submit')
    await flushPromises()
    expect(sent).toEqual([{ name: 'Herbstlauf 2027', day: '2027-10-16', location: 'Musterdorf', templateId: 'e3' }])
    expect(router.currentRoute.value.path).toBe('/events/e9/prepare')
    expect(warning.value).toBe('Aus „Herbstlauf 2026“ übernommen: Wettbewerbe und Altersklassen. Schau bitte kurz, ob Strecken und Startzeiten noch stimmen.')
  })

  it('keeps what somebody has typed when the template changes, and begins without one the next time', async () => {
    vi.setSystemTime('2027-01-01T12:00:00')
    races = { e3: [{ name: '10 km', plannedStart: null }], e4: [] }
    const { page } = await open(() => json(earlier))
    await button(page, 'Neue Veranstaltung')!.trigger('click')
    await page.get('#new-name').setValue('Waldlauf')
    await page.get('#new-template').setValue('e3')
    await page.get('#new-location').setValue('Beispielsee')
    await page.get('#new-template').setValue('e4')
    await flushPromises()
    expect(fields(page)).toEqual(['Waldlauf', '2027-04-04', 'Beispielsee'])
    expect(page.get('dialog [role="status"]').text()).toContain('Nur die Altersklassen, denn dort gibt es keinen Wettbewerb.')

    await page.get('#new-template').setValue('')
    expect(fields(page)).toEqual(['Waldlauf', '', 'Beispielsee'])
    expect(page.get('dialog [role="status"]').text()).toBe('')

    await page.get('#new-template').setValue('e3')
    page.get<HTMLDialogElement>('dialog').element.close()
    await button(page, 'Neue Veranstaltung')!.trigger('click')
    expect(fields(page)).toEqual(['', '', ''])
    expect(page.get<HTMLSelectElement>('#new-template').element.value).toBe('')
    expect(page.get('dialog [role="status"]').text()).toBe('')
  })

  it('does not ask to check races if the template has none', async () => {
    races.e4 = []
    const { page, router } = await open(() => json(earlier))
    await button(page, 'Neue Veranstaltung')!.trigger('click')
    await page.get('#new-template').setValue('e4')
    await flushPromises()
    await page.get('form').trigger('submit')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/events/e9/prepare')
    expect(warning.value).toBe('')
  })

  it('works also if the races of the template cannot be shown', async () => {
    const { page } = await open(() => json(earlier))
    await button(page, 'Neue Veranstaltung')!.trigger('click')
    await page.get('#new-template').setValue('e3')
    await flushPromises()
    expect(page.get('dialog [role="status"]').text()).toContain('Welche das sind, lässt sich gerade nicht anzeigen.')
    await page.get('form').trigger('submit')
    await flushPromises()
    expect(sent).toMatchObject([{ templateId: 'e3' }])
    expect(warning.value).toContain('Aus „Herbstlauf 2026“ übernommen')
  })

  it('shows the races of the template chosen last, also if an earlier answer comes later', async () => {
    const { page } = await open(() => json(earlier))
    const answers: Record<string, (answer: Response) => void> = {}
    vi.stubGlobal('fetch', (url: string) => new Promise<Response>((resolve) => (answers[url] = resolve)))
    await button(page, 'Neue Veranstaltung')!.trigger('click')
    await page.get('#new-template').setValue('e3')
    await page.get('#new-template').setValue('e4')
    answers['/api/events/e4']!(json({ races: [{ name: '7 km', plannedStart: null }] }))
    await flushPromises()
    answers['/api/events/e3']!(json({ races: [{ name: '10 km', plannedStart: null }] }))
    await flushPromises()
    expect(page.get('dialog [role="status"]').text()).toContain('Wird übernommen: 7 km, dazu')
  })

  it('says that somebody has deleted the template meanwhile', async () => {
    const { page, router } = await open(() => json(earlier), undefined, () => json({}, 404))
    await button(page, 'Neue Veranstaltung')!.trigger('click')
    await page.get('#new-template').setValue('e3')
    await page.get('form').trigger('submit')
    await flushPromises()
    expect(page.get('dialog [role="alert"]').text()).toContain('Diese Vorlage gibt es nicht mehr.')
    expect(router.currentRoute.value.path).toBe('/')
    await page.get('#new-template').setValue('')
    expect(page.find('dialog [role="alert"]').exists()).toBe(false)
  })

  it('tells templates with the same name apart by their day, and offers none without an earlier event', async () => {
    const same = [{ ...event, id: 'a', name: 'Waldlauf', day: '2026-06-06' }, { ...event, id: 'b', name: 'Waldlauf', day: '2025-06-07' }, event]
    const { page } = await open(() => json(same))
    expect(page.findAll('#new-template option').map((option) => option.text()).slice(1)).toEqual(['Waldlauf (06.06.2026)', 'Waldlauf (07.06.2025)', 'Herbstlauf 2027'])

    const { page: first } = await open(() => json([earlier[0]]))
    expect(first.find('#new-template').exists()).toBe(false)
  })

  it('offers no new event to somebody who may only look, and says who can', async () => {
    const { page } = await open(() => json([event]), ['SeeEvents'])

    expect(rows(page)).toHaveLength(1)
    expect(page.find('button').exists()).toBe(false)
    expect(page.text()).toContain('Neue legt die Vereinsverwaltung an.')
  })

  it('offers another try if the events cannot be loaded', async () => {
    let status = 503
    const { page } = await open(() => json([event], status))
    expect(page.get('[role="alert"]').text()).toContain('konnten nicht geladen werden')
    expect(page.text()).not.toContain('Es gibt noch keine Veranstaltung.')

    status = 200
    await page.findAll('button').find((button) => button.text() === 'Noch einmal versuchen')!.trigger('click')
    await flushPromises()

    expect(rows(page)).toHaveLength(1)
    expect(page.find('[role="alert"]').exists()).toBe(false)
  })
})
