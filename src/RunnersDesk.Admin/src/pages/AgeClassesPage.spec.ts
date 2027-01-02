import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter, type Router } from 'vue-router'
import type { AgeClassOverview, AgeClassRow, AgeClassSet } from '../ageClasses'
import AgeClassesPage from './AgeClassesPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club data.
const row = (minAge: number, more: Partial<AgeClassRow>): AgeClassRow => ({ minAge, female: null, male: null, nonBinary: null, everybody: null, ...more })
const dlv: AgeClassSet = { id: null, name: 'DLV', reference: 'CalendarYear', rows: [row(6, { female: 'WU8', male: 'MU8' }), row(30, { female: 'W30', male: 'M30' })], usedBy: [] }
const wma: AgeClassSet = { id: null, name: 'WMA', reference: 'EventDate', rows: [row(35, { female: 'W35', male: 'M35' })], usedBy: [] }
const walking: AgeClassSet = {
  id: 'w', name: 'Walking', reference: 'EventDate', rows: [row(0, { everybody: 'bis 64' }), row(65, { everybody: 'ab 65' })],
  usedBy: [{ eventId: 'e1', name: 'Herbstlauf', races: ['Walking', 'Kinder'], entries: 3 }, { eventId: 'e2', name: 'Osterlauf', races: [], entries: 0 }],
}
const plain: AgeClassSet = { ...dlv, id: 'p', name: 'Unsere Klassen' }

/** What the server has. */
let stored: AgeClassOverview
/** Every change with its body. */
let sent: [string, unknown][]
/** The status of every change, and of loading. */
let status: number
let loading: number
let router: Router

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return new Response(JSON.stringify(stored), { status: loading })
    sent.push([`${init.method} ${url}`, init.body ? JSON.parse(init.body as string) : undefined])
    if (status >= 400) return new Response(status === 409 ? '{"reason":"NameTaken"}' : null, { status })
    if (init.method === 'DELETE') stored.own = stored.own.filter((one) => !url.endsWith(`/${one.id}`))
    return new Response(JSON.stringify({ id: 'new' }))
  }))
  router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const page = mount(AgeClassesPage, { attachTo: document.body, global: { plugins: [router] } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>
const dialog = (page: Page) => page.get('dialog[open]')
async function click(page: Page, name: string) {
  await page.findAll('button').find((one) => (one.attributes('aria-label') ?? one.text()) === name)!.trigger('click')
  await flushPromises()
}
async function create(page: Page, name: string, start?: string) {
  await page.get('#classes-name').setValue(name)
  if (start) await page.get('#classes-start').setValue(start)
  await dialog(page).get('form').trigger('submit')
  await flushPromises()
}

// Proves that the list tells what exists and who uses it, and that new age classes start exactly with what was chosen.
describe('AgeClassesPage', () => {
  beforeEach(() => {
    stored = { own: [plain, walking], delivered: [dlv, wma] }
    sent = []
    status = loading = 200
  })

  it('describes all age classes, and only those of the club can be changed', async () => {
    const page = await open()
    const rows = page.findAll('li').map((one) => [one.get('strong').text(), ...one.findAll('p').map((p) => p.text()), one.findAll('.actions > *').length])
    expect(rows).toEqual([
      ['Unsere Klassen', '2 Klassen ab 6 Jahren, die letzte ist W30, M30.', 3],
      ['Walking', '2 Klassen ab 0 Jahren, die letzte ist ab 65. Es zählt das Alter am Tag des Laufs.', 'Verwendet von: Herbstlauf (Walking, Kinder); Osterlauf', 3],
      ['DLV', '2 Klassen ab 6 Jahren, die letzte ist W30, M30.', 1],
      ['WMA', '1 Klasse, ab 35 Jahren. Es zählt das Alter am Tag des Laufs.', 1],
    ])
    expect(page.get('a[aria-label="Bearbeiten: Walking"]').attributes('href')).toBe('/settings/age-classes/w')
  })

  it('leaves out the heading of the own ones as long as there are none', async () => {
    stored.own = []
    expect((await open()).findAll('h2').slice(0, 1).map((one) => one.text())).toEqual(['Mitgeliefert'])
  })

  it('copies the chosen ones with their rule for the age', async () => {
    const page = await open()
    await click(page, 'Kopieren: WMA')
    expect(page.get<HTMLInputElement>('#classes-name').element.value).toBe('Kopie von WMA')
    await create(page, ' Senioren ')
    expect(sent).toEqual([['POST /api/age-classes', { name: 'Senioren', reference: 'EventDate', rows: wma.rows }]])
    expect(router.currentRoute.value.path).toBe('/settings/age-classes/new')
  })

  it.each([
    ['walking', [row(0, { everybody: 'bis 64' }), row(65, { everybody: 'ab 65' })]],
    ['genders', [row(0, { female: 'Frauen', male: 'Männer', nonBinary: 'Nicht-binär' })]],
    ['Walking', walking.rows],
  ])('starts with %s', async (start, rows) => {
    const page = await open()
    await click(page, 'Eigene Altersklassen')
    expect(page.get<HTMLSelectElement>('#classes-start').element.value).toBe('DLV')
    await create(page, 'Neu', start)
    expect(sent[0]![1]).toMatchObject({ name: 'Neu', rows })
  })

  it('asks for a name, and for another one if it exists', async () => {
    const page = await open()
    await click(page, 'Eigene Altersklassen')
    await create(page, '  ')
    expect(page.get('#classes-name-hint').text()).toBe('Bitte einen Namen eintragen.')
    expect(sent).toEqual([])
    status = 409
    await create(page, 'Walking')
    expect(page.get('#classes-name-hint').text()).toBe('Altersklassen mit diesem Namen gibt es schon. Bitte wähle einen anderen.')
    expect(document.activeElement).toBe(page.get('#classes-name').element)
    expect(router.currentRoute.value.path).toBe('/')
  })

  it('deletes after a question that names the events', async () => {
    const page = await open()
    await click(page, 'Löschen: Walking')
    expect(dialog(page).text()).toContain('Diese Veranstaltungen behalten sie trotzdem: Herbstlauf, Osterlauf.')
    expect(sent).toEqual([])
    await click(page, 'Löschen')
    expect(sent).toEqual([['DELETE /api/age-classes/w', undefined]])
    expect(page.findAll('li strong').map((one) => one.text())).toEqual(['Unsere Klassen', 'DLV', 'WMA'])
    expect(page.get('[role="status"]').text()).toContain('„Walking“ ist gelöscht.')
  })

  it('keeps the question open when deleting fails', async () => {
    const page = await open()
    await click(page, 'Löschen: Unsere Klassen')
    expect(dialog(page).text()).not.toContain('behalten')
    status = 500
    await click(page, 'Löschen')
    expect(dialog(page).get('[role="alert"]').text()).toBe('Das hat nicht geklappt. Bitte versuche es noch einmal.')
  })

  it('says when nothing could be loaded, and loads again', async () => {
    loading = 500
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Altersklassen konnten nicht geladen werden.')
    loading = 200
    await click(page, 'Noch einmal versuchen')
    expect(page.findAll('li')).toHaveLength(4)
  })
})
