import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { RunnerSummary } from '../runners'
import { sessionKey, type Right } from '../session'
import RunnersPage from './RunnersPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real runner data.
const runner = (over: Partial<RunnerSummary>): RunnerSummary => ({
  id: 'a', firstName: 'Anna', lastName: 'Muster', birthYear: 1987, club: null, town: null, agreed: false, lastEvent: null, lastDay: null, due: false, ...over,
})
const people = [
  runner({ id: 't', firstName: 'Ida', lastName: 'Test', birthYear: null, lastEvent: 'Herbstlauf 2026', lastDay: '2026-10-10' }),
  runner({ id: 'a', club: 'SV Musterdorf', agreed: true, lastEvent: 'Osterlauf 2026', lastDay: '2026-04-05' }),
  runner({ id: 'o', firstName: 'Özlem', lastName: 'Öhm-Weg', birthYear: 1950, town: 'Altdorf' }),
]
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** Everybody as the server has them, and the status of that answer. */
let list: RunnerSummary[]
let loading: number
/** After how many years the club is asked; 0 for an answer that fails. */
let years: number
let askedForYears: number
/** Bodies of the requests that add somebody, and the answer to them. */
let sent: unknown[]
let reply: () => Response

async function open(rights: Right[] = ['ManageRunners', 'DeleteRunners']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/runners/keeping') {
      askedForYears++
      return json({ years, fewestYears: 1, mostYears: 10 }, years ? 200 : 500)
    }
    if (!init) return json(list, loading)
    sent.push(JSON.parse(init.body as string))
    return reply()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const page = mount(RunnersPage, {
    attachTo: document.body,
    global: { plugins: [router], provide: { [sessionKey as symbol]: { session: ref({ club: 'SV Musterdorf' }), notice: ref(''), can: (right: Right) => rights.includes(right) } } },
  })
  await flushPromises()
  return { page, router }
}
type Page = Awaited<ReturnType<typeof open>>['page']

const rows = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))
const names = (page: Page) => rows(page).map((cells) => cells[0])
const button = (page: Page, text: string) => page.findAll('button').find((b) => b.text() === text)!
/** Types into the search and waits until the list follows. */
async function searchFor(page: Page, text: string) {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
  await page.get('#search').setValue(text)
  vi.advanceTimersByTime(200)
  vi.useRealTimers()
  await nextTick()
}

// Proves that everybody can be found and sorted, and that nobody is added twice without noticing.
describe('RunnersPage', () => {
  beforeEach(() => {
    list = structuredClone(people)
    loading = 200
    years = 3
    askedForYears = 0
    sent = []
    reply = () => json({ id: 'new' })
  })

  it('offers the Excel file only to those who may give out data', async () => {
    const offered = async (rights: Right[]) => (await open(rights)).page.findAll('button').map((one) => one.text()).includes('Läufer (Excel)')
    expect(await offered(['ManageRunners', 'DeleteRunners'])).toBe(false)
    expect(await offered(['ManageRunners', 'ExportRunners'])).toBe(true)
    list = []
    expect(await offered(['ManageRunners', 'ExportRunners'])).toBe(false)
  })

  it('suggests only those who agreed, and everybody if nobody did', async () => {
    const choices = async () => {
      const { page } = await open(['ManageRunners', 'ExportRunners'])
      await button(page, 'Läufer (Excel)').trigger('click')
      const select = page.get<HTMLSelectElement>('dialog[open] select')
      return [select.element.selectedOptions[0]!.text, ...select.findAll('option').map((one) => one.text())]
    }
    expect(await choices()).toEqual(['Nur wer zugestimmt hat (1)', 'Nur wer zugestimmt hat (1)', 'Alle (3)'])
    list = list.map((one) => ({ ...one, agreed: false }))
    expect(await choices()).toEqual(['Alle (3)', 'Alle (3)'])
  })

  it('lists everybody by name, with the last event and the consent', async () => {
    const { page } = await open()
    expect(rows(page)).toEqual([
      ['Muster, Anna', '1987', 'SV Musterdorf', 'Osterlauf 2026', 'Ja'],
      ['Öhm-Weg, Özlem', '1950', 'Altdorf', '', 'Nein'],
      ['Test, Ida', '', '', 'Herbstlauf 2026', 'Nein'],
    ])
    expect(page.get('.lead').text()).toBe('3 Personen aus allen Veranstaltungen. 1 hat zugestimmt, dass ihr die Daten für künftige Läufe merkt.')
    expect(page.get('tbody a').attributes('href')).toBe('/runners/a')
  })

  it.each([
    [1, 3, '1 Person war seit 3 Jahren nicht mehr dabei.'],
    [2, 1, '2 Läufer waren seit 1 Jahr nicht mehr dabei.'],
  ])('invites to tidy up with %i due after %i years', async (due, after, expected) => {
    for (const one of list.slice(0, due)) one.due = true
    years = after
    const { page } = await open()
    expect(page.get('.tidy').text()).toContain(expected)
    expect(page.get('.tidy a').attributes('href')).toBe('/runners/tidy')
  })

  it('does not speak of tidying up if there is nothing to do, or somebody else does it', async () => {
    expect((await open()).page.find('.tidy').exists()).toBe(false)
    list[0]!.due = true
    expect((await open(['ManageRunners'])).page.find('.tidy').exists()).toBe(false)
    expect(askedForYears).toBe(0)
  })

  it('shows the list also if the reminder fails', async () => {
    list[0]!.due = true
    years = 0
    const { page } = await open()
    expect(rows(page)).toHaveLength(3)
    expect(page.find('.tidy').exists()).toBe(false)
    expect(page.find('[role="alert"]').exists()).toBe(false)
  })

  it.each([
    ['name', ['Muster, Anna', 'Öhm-Weg, Özlem', 'Test, Ida']],
    ['year', ['Öhm-Weg, Özlem', 'Muster, Anna', 'Test, Ida']],
    ['club', ['Öhm-Weg, Özlem', 'Muster, Anna', 'Test, Ida']],
    ['last', ['Test, Ida', 'Muster, Anna', 'Öhm-Weg, Özlem']],
  ])('sorts by %s and puts people without the value at the end', async (order, expected) => {
    const { page } = await open()
    await page.get('#order').setValue(order)
    expect(names(page)).toEqual(expected)
  })

  it.each([
    ['anna muster', ['Muster, Anna']],
    ['Muster, Anna', ['Muster, Anna']],
    ['ohm weg', ['Öhm-Weg, Özlem']],
    ['musterdorf', ['Muster, Anna']],
    ['altdorf', ['Öhm-Weg, Özlem']],
    ['1987', ['Muster, Anna']],
  ])('finds „%s“', async (text, expected) => {
    const { page } = await open()
    await searchFor(page, text)
    expect(names(page)).toEqual(expected)
    expect(page.get('.found').text()).toBe('1 von 3')
  })

  it('shows who agreed or not, and leads back to everybody', async () => {
    const { page } = await open()
    await page.get('#consent').setValue('yes')
    expect(names(page)).toEqual(['Muster, Anna'])
    await page.get('#consent').setValue('no')
    expect(names(page)).toEqual(['Öhm-Weg, Özlem', 'Test, Ida'])

    await searchFor(page, 'anna')
    expect(page.text()).toContain('Dazu passt niemand.')
    await button(page, 'Alle Läufer anzeigen').trigger('click')
    expect(names(page)).toHaveLength(3)
    expect(document.activeElement?.id).toBe('search')
  })

  it('says when there is nobody yet, and when loading failed', async () => {
    list = []
    expect((await open()).page.text()).toContain('Noch niemand.')

    loading = 500
    const { page } = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Läufer konnten nicht geladen werden.')
    loading = 200
    list = structuredClone(people)
    await button(page, 'Noch einmal versuchen').trigger('click')
    await flushPromises()
    expect(names(page)).toHaveLength(3)
  })

  it('adds a person and opens their page', async () => {
    const { page, router } = await open()
    await button(page, 'Läufer anlegen').trigger('click')
    await page.get('#new-first').setValue('Kim')
    await page.get('dialog form').trigger('submit')
    await flushPromises()
    expect(sent).toEqual([])
    expect(document.activeElement?.id).toBe('new-last')

    await page.get('#new-last').setValue('Probe')
    await page.get('#new-birth').setValue('31.2.90')
    reply = () => json({ reason: 'Birth' }, 422)
    await page.get('dialog form').trigger('submit')
    await flushPromises()
    expect(page.get('#new-birth').attributes('aria-invalid')).toBe('true')

    await page.get('#new-birth').setValue('1990')
    reply = () => json({ id: 'new' })
    await page.get('dialog form').trigger('submit')
    await flushPromises()
    expect(sent.at(-1)).toEqual({ firstName: 'Kim', lastName: 'Probe', birth: '1990' })
    expect(router.currentRoute.value.path).toBe('/runners/new')
  })

  it.each([
    ['ANNA', 'muster', '', true],
    ['Anna', 'Muster', '3.10.1987', true],
    ['Anna', 'Muster', '1957', false],
    ['Anna', 'Muste', '1987', false],
    // Nobody knows Ida's year, so she can be meant.
    ['Ida', 'Test', '2001', true],
  ])('says for %s %s %s whether the person could be there already', async (first, last, birth, there) => {
    const { page } = await open()
    await button(page, 'Läufer anlegen').trigger('click')
    await page.get('#new-first').setValue(first)
    await page.get('#new-last').setValue(last)
    await page.get('#new-birth').setValue(birth)
    expect(page.find('dialog .note').exists()).toBe(there)
  })

  it('leads to the clubs, but only those who may join them', async () => {
    const { page } = await open(['ManageRunners', 'ManageTeams'])
    expect(page.get('a[href="/runners/clubs"]').text()).toBe('Vereine')
    page.unmount()
    expect((await open()).page.find('a[href="/runners/clubs"]').exists()).toBe(false)
  })
})
