import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { sessionKey, type Right } from '../session'
import EventsPage from './EventsPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const event = { id: 'e1', name: 'Herbstlauf 2027', day: '2027-10-09', location: 'Musterdorf', state: 'Planned', runners: 1183, hasTimes: false }
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
/** The bodies that were sent. */
let sent: unknown[]

async function open(answer: () => Response, rights: Right[] = ['SeeEvents', 'ManageEvents'], reply = () => json({ id: 'e9' })) {
  vi.stubGlobal('fetch', vi.fn(async (_: string, init?: RequestInit) => {
    if (!init) return answer()
    sent.push(JSON.parse(init.body as string))
    return reply()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const session = { session: ref(null), failed: ref(false), notice: ref(''), newPassword: ref(null), reload: () => Promise.resolve(), can: (right: Right) => rights.includes(right) }
  const page = mount(EventsPage, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return { page, router }
}
type Page = Awaited<ReturnType<typeof open>>['page']

/** The texts of all rows, cell by cell. */
const rows = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))

// Proves that the list says what matters about each event and that a new one can be created with the least that is needed.
describe('EventsPage', () => {
  beforeEach(() => (sent = []))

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

    expect(sent).toEqual([{ name: 'Osterlauf 2028', day: '2028-04-16', location: '' }])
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
