import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter, RouterView, type Router } from 'vue-router'
import type { AgeClassRow, AgeClassSet } from '../ageClasses'
import AgeClassPage from './AgeClassPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club data.
const row = (minAge: number, female: string | null, male: string | null, everybody: string | null = null): AgeClassRow => ({ minAge, female, male, nonBinary: null, everybody })
const ours: AgeClassSet = { id: 'a', name: 'Unsere Klassen', reference: 'CalendarYear', rows: [row(8, 'WU14', 'MU14'), row(14, 'WU20', 'MU20'), row(20, 'W20', 'M20'), row(30, 'W30', 'M30')], usedBy: [] }

/** What the server has. */
let stored: AgeClassSet[]
/** What was saved. */
let sent: unknown[]
let status: number
let loading: number
let router: Router

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return new Response(JSON.stringify({ own: stored, delivered: [] }), { status: loading })
    expect(`${init.method} ${url}`).toBe('PUT /api/age-classes/a')
    sent.push(JSON.parse(init.body as string))
    return new Response(null, { status })
  }))
  router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/settings/age-classes/:set', component: AgeClassPage }, { path: '/:rest(.*)*', component: { render: () => null } }],
  })
  await router.push('/settings/age-classes/a')
  const page = mount(RouterView, { attachTo: document.body, global: { plugins: [router] } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>
const dialog = (page: Page, title: string) => page.get<HTMLDialogElement>(`dialog[aria-labelledby="${title}"]`)
const field = (page: Page, label: string) => page.get<HTMLInputElement>(`input[aria-label="${label}"]`)
/** The lines of the table: what is in the fields, and the ages in words. */
const lines = (page: Page) => page.findAll('tbody tr').map((line) => [line.findAll('td')[1]!.text(), ...line.findAll('input').map((one) => one.element.value)])
async function click(page: Page, name: string, within = 'body') {
  const scope = within === 'body' ? page : dialog(page, within)
  await scope.findAll('button').find((one) => (one.attributes('aria-label') ?? one.text()) === name)!.trigger('click')
  await flushPromises()
}
async function save(page: Page) {
  await page.get('form').trigger('submit')
  await flushPromises()
}
/** The fields of the dialog for a new class. */
const added = (page: Page) => ['female', 'male', 'nonBinary'].map((key) => page.get<HTMLInputElement>(`#new-class-${key}`).element.value)
async function add(page: Page) {
  await dialog(page, 'add-class-title').get('form').trigger('submit')
  await flushPromises()
}

// Proves that the page shows what each class means, stores nothing contradictory, and never changes an event without asking.
describe('AgeClassPage', () => {
  beforeEach(() => {
    stored = [structuredClone(ours), { ...structuredClone(ours), id: 'b', name: 'Andere' }]
    sent = []
    status = 204
    loading = 200
  })

  it('shows every class with the ages it applies to', async () => {
    const page = await open()
    expect(page.get('h1').text()).toBe('Altersklassen „Unsere Klassen“')
    expect(lines(page)).toEqual([
      ['8 bis 13', '8', 'WU14', 'MU14', ''],
      ['14 bis 19', '14', 'WU20', 'MU20', ''],
      ['20 bis 29', '20', 'W20', 'M20', ''],
      ['ab 30', '30', 'W30', 'M30', ''],
    ])
    expect(page.text()).toContain('Wer jünger als 8 ist, bekommt keine Altersklasse.')
    await field(page, 'Ab Alter: W30, M30').setValue('35')
    expect(lines(page)[2]![0]).toBe('20 bis 34')
  })

  it('saves at once when no event uses them', async () => {
    const page = await open()
    await page.get('#set-name').setValue(' Neue Klassen ')
    await page.get('#set-reference').setValue('EventDate')
    await field(page, 'Männer, Klasse ab 30').setValue('Herren')
    expect(page.text()).toContain('Noch nicht gespeichert')
    await save(page)
    expect(sent).toEqual([{
      name: 'Neue Klassen', reference: 'EventDate',
      rows: [
        { minAge: 8, female: 'WU14', male: 'MU14', nonBinary: '', everybody: null },
        { minAge: 14, female: 'WU20', male: 'MU20', nonBinary: '', everybody: null },
        { minAge: 20, female: 'W20', male: 'M20', nonBinary: '', everybody: null },
        { minAge: 30, female: 'W30', male: 'Herren', nonBinary: '', everybody: null },
      ],
    }])
    expect(page.get('h1').text()).toBe('Altersklassen „Neue Klassen“')
    expect(page.text()).toContain('„Neue Klassen“ ist gespeichert.')
    expect(page.text()).not.toContain('Noch nicht gespeichert')
  })

  it('names the events that change, with what has come in meanwhile, and waits for the answer', async () => {
    const page = await open()
    stored[0]!.usedBy = [{ eventId: 'e1', name: 'Herbstlauf', races: [], entries: 1234 }, { eventId: 'e2', name: 'Osterlauf', races: ['Walking'], entries: 1 }]
    await field(page, 'Frauen, Klasse ab 30').setValue('Damen')
    await save(page)
    expect(dialog(page, 'save-classes-title').findAll('li').map((one) => one.text())).toEqual(['Herbstlauf: 1.234 Meldungen', 'Osterlauf (Walking): 1 Meldung'])
    await click(page, 'Abbrechen', 'save-classes-title')
    expect(sent).toEqual([])
    await save(page)
    await click(page, 'Speichern', 'save-classes-title')
    expect(sent).toHaveLength(1)
    expect(dialog(page, 'save-classes-title').element.open).toBe(false)
  })

  it('suggests names that follow the age until somebody types one', async () => {
    const page = await open()
    await click(page, 'Klasse hinzufügen')
    await page.get('#new-class-age').setValue('40')
    expect(added(page)).toEqual(['W40', 'M40', ''])
    await page.get('#new-class-male').setValue('Herren')
    await page.get('#new-class-age').setValue('35')
    expect(added(page)).toEqual(['W35', 'Herren', ''])
    expect(page.get('.effect').text()).toBe('Gilt für das Alter: ab 35Die Klasse davor (W30, M30) gilt dann für 30 bis 34.')
    await add(page)
    expect(lines(page).slice(3)).toEqual([['30 bis 34', '30', 'W30', 'M30', ''], ['ab 35', '35', 'W35', 'Herren', '']])
    expect(page.text()).toContain('W35, Herren ist hinzugefügt.')
    expect(sent).toEqual([])
    // What was typed for one class is not meant for the next.
    await click(page, 'Klasse hinzufügen')
    expect(added(page)).toEqual(['', '', ''])
    await page.get('#new-class-age').setValue('40')
    expect(added(page)[1]).not.toBe('Herren')
  })

  it('says that the younger part of a class gets another name', async () => {
    const page = await open()
    await click(page, 'Klasse hinzufügen')
    await page.get('#new-class-age').setValue('12')
    expect(page.get('.effect').text()).toContain('Die Klasse davor (WU14, MU14) gilt dann für 8 bis 11 und heißt WU12, MU12.')
    await add(page)
    expect(lines(page).slice(0, 2)).toEqual([['8 bis 11', '8', 'WU12', 'MU12', ''], ['12 bis 13', '12', 'WU14', 'MU14', '']])
  })

  it('refuses an age and a name that exist', async () => {
    const page = await open()
    await click(page, 'Klasse hinzufügen')
    await add(page)
    expect(page.get('#new-class-age-hint').text()).toBe('Bitte ein Alter von 0 bis 120 eintragen.')
    await page.get('#new-class-age').setValue('30')
    expect(page.get('#new-class-age-hint').text()).toBe('In diesem Alter beginnt schon eine Klasse.')
    await page.get('#new-class-age').setValue('40')
    await page.get('#new-class-female').setValue('w30')
    expect(page.get('#new-class-names-hint').text()).toBe('Den Namen w30 gibt es schon.')
    await page.get('#new-class-female').setValue('m40')
    expect(page.get('#new-class-names-hint').text()).toBe('Den Namen m40 gibt es schon.')
    await add(page)
    expect(dialog(page, 'add-class-title').element.open).toBe(true)
    expect(document.activeElement).toBe(page.get('#new-class-female').element)
    expect(lines(page)).toHaveLength(4)
  })

  it('does not save what contradicts itself', async () => {
    const page = await open()
    await field(page, 'Ab Alter: W30, M30').setValue('20')
    await field(page, 'Frauen, Klasse ab 14').setValue('WU14')
    await page.get('#set-name').setValue(' ')
    await save(page)
    expect(sent).toEqual([])
    expect(page.get('#set-name-hint').text()).toBe('Bitte einen Namen eintragen.')
    expect(page.findAll('div[role="alert"] li').map((one) => one.text())).toEqual([
      'WU14, MU14: Jeder Name darf nur einmal vorkommen.',
      'WU14, MU20: Jeder Name darf nur einmal vorkommen.',
      'W20, M20: In diesem Alter beginnt schon eine andere Klasse.',
      'W30, M30: In diesem Alter beginnt schon eine andere Klasse.',
    ])
    expect(document.activeElement).toBe(page.get('#set-name').element)
  })

  it('removes classes, but does not save without any', async () => {
    const page = await open()
    await click(page, 'Entfernen: W20, M20')
    expect(lines(page).map((line) => line[0])).toEqual(['8 bis 13', '14 bis 29', 'ab 30'])
    expect(document.activeElement?.textContent).toBe('Klasse hinzufügen')
    for (const name of ['WU14, MU14', 'WU20, MU20', 'W30, M30']) await click(page, `Entfernen: ${name}`)
    await save(page)
    expect(page.text()).toContain('Noch keine Klasse. Füge mindestens eine hinzu.')
    expect(sent).toEqual([])
  })

  it('scores everybody together with one name for each class', async () => {
    const page = await open()
    await page.get('#set-apart').setValue(false)
    expect(lines(page)[3]).toEqual(['ab 30', '30', '30'])
    await save(page)
    expect(sent[0]).toMatchObject({ rows: [{ everybody: 'U14', female: null }, { everybody: 'U20' }, { everybody: '20' }, { everybody: '30' }] })
    await page.get('#set-apart').setValue(true)
    expect(lines(page)[3]).toEqual(['ab 30', '30', 'W30', 'M30', ''])
  })

  it('tries out a year of birth', async () => {
    const page = await open()
    const year = new Date().getFullYear()
    const result = () => page.get('.try [role="status"]').text()
    await page.get('#try-year').setValue(String(year - 30))
    expect(result()).toBe(`Läuft ${year} in: W30, M30`)
    await page.get('#set-reference').setValue('EventDate')
    expect(result()).toBe('Vor dem Geburtstag: W20, M20. Danach: W30, M30.')
    await page.get('#try-year').setValue(String(year - 5))
    expect(result()).toBe(`Läuft ${year} in: keine Altersklasse`)
    await page.get('#try-year').setValue(String(year + 1))
    expect(result()).toBe('')
  })

  it('asks before somebody leaves without saving', async () => {
    const page = await open()
    await page.get('#set-name').setValue('Neu')
    await router.push('/settings/age-classes')
    expect(router.currentRoute.value.path).toBe('/settings/age-classes/a')
    await click(page, 'Weiter bearbeiten', 'leave-classes-title')
    expect(page.get<HTMLInputElement>('#set-name').element.value).toBe('Neu')
    const closing = new Event('beforeunload', { cancelable: true })
    window.dispatchEvent(closing)
    expect(closing.defaultPrevented).toBe(true)

    await router.push('/settings/age-classes')
    await click(page, 'Änderungen verwerfen', 'leave-classes-title')
    expect(router.currentRoute.value.path).toBe('/settings/age-classes')
    expect(sent).toEqual([])
  })

  it('lets somebody leave who has changed nothing', async () => {
    await open()
    await router.push('/settings/age-classes')
    expect(router.currentRoute.value.path).toBe('/settings/age-classes')
  })

  it.each([
    [409, 'Altersklassen mit diesem Namen gibt es schon. Bitte wähle einen anderen.'],
    [404, 'Diese Altersklassen gibt es nicht mehr.'],
    [500, 'Das konnte nicht gespeichert werden. Bitte versuche es noch einmal.'],
  ])('says why saving failed with %s', async (answer, text) => {
    status = answer
    const page = await open()
    await page.get('#set-name').setValue('Andere')
    await save(page)
    expect(page.get('p[role="alert"]').text()).toBe(text)
    expect(page.text()).not.toContain('ist gespeichert')
  })

  it('says when they are gone or cannot be loaded', async () => {
    stored = []
    const gone = await open()
    expect(gone.get('p[role="alert"]').text()).toBe('Diese Altersklassen gibt es nicht mehr.')
    expect(gone.find('#set-name').exists()).toBe(false)
    gone.unmount()
    loading = 500
    expect((await open()).get('p[role="alert"]').text()).toBe('Die Altersklassen konnten nicht geladen werden.')
  })
})
