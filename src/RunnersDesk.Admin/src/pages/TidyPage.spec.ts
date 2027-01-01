import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { RunnerSummary } from '../runners'
import TidyPage from './TidyPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real runner data.
const runner = (id: string, firstName: string, lastName: string, due = true): RunnerSummary => ({
  id, firstName, lastName, birthYear: 1961, club: null, town: 'Musterdorf', agreed: false, lastEvent: 'Herbstlauf 2023', lastDay: '2023-10-14', due,
})
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** Everybody as the server has them, and the status of that answer. */
let list: RunnerSummary[]
let loading: number
/** What was sent for tidying up. */
let sent: { delete: string[]; keep: string[] }[]
/** Whether tidying up fails. */
let broken: boolean

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (url === '/api/runners/keeping') return json({ years: 3, fewestYears: 1, mostYears: 10 })
    if (!init) return json(list, loading)
    if (`${init.method} ${url}` !== 'POST /api/runners/tidy') throw new Error(`Unexpected: ${init.method} ${url}`)
    const body = JSON.parse(init.body as string)
    sent.push(body)
    if (broken) return new Response(null, { status: 500 })
    list = list.filter((one) => !body.delete.includes(one.id)).map((one) => ({ ...one, due: false }))
    return json({ deleted: body.delete.length })
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const page = mount(TidyPage, { attachTo: document.body, global: { plugins: [router] } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

const names = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td')[1]!.text())
const main = (page: Page) => page.get('.heading button')
/** The box in front of a last name. The comma is part of it, because the town "Musterdorf" begins like a name. */
const tick = (page: Page, name: string) =>
  page.findAll('tbody tr').find((row) => row.text().includes(`${name}, `))!.get<HTMLInputElement>('input')
async function press(page: Page, text: string) {
  await page.findAll('button').find((one) => one.text() === text)!.trigger('click')
  await flushPromises()
}

// Proves that only those on the page are deleted, never without a question, and that the others are kept for a year.
describe('TidyPage', () => {
  beforeEach(() => {
    list = [runner('t', 'Rita', 'Test'), runner('b', 'Olaf', 'Beispiel'), runner('m', 'Petra', 'Muster'), runner('n', 'Anna', 'Neu', false)]
    loading = 200
    sent = []
    broken = false
  })

  it('lists those who are due by name, each of them chosen', async () => {
    const page = await open()
    expect(names(page)).toEqual(['Beispiel, Olaf', 'Muster, Petra', 'Test, Rita'])
    expect(page.findAll<HTMLInputElement>('tbody input').map((one) => one.element.checked)).toEqual([true, true, true])
    expect(page.get('.lead').text()).toBe('Diese Läufer waren seit 3 Jahren nicht mehr dabei. Die Frist steht in den Einstellungen.')
    expect(main(page).text()).toBe('Daten von 3 Läufern löschen')
    // A screen reader hears whose box it is.
    expect(tick(page, 'Muster').element.labels![0]!.textContent).toBe('Daten von Petra Muster löschen?')
  })

  it('asks before, deletes the chosen and keeps the others', async () => {
    const page = await open()
    await tick(page, 'Muster').setValue(false)
    await tick(page, 'Test').setValue(false)
    await tick(page, 'Test').setValue(true)
    expect(main(page).text()).toBe('Daten von 2 Läufern löschen')
    await main(page).trigger('click')
    expect(page.get('dialog[open] h2').text()).toBe('Daten von 2 Läufern löschen?')
    expect(sent).toEqual([])

    await press(page, 'Endgültig löschen')

    expect(sent).toEqual([{ delete: ['b', 't'], keep: ['m'] }])
    expect(page.get('[role="status"]').text()).toBe(
      'Die Daten von 2 Läufern sind gelöscht. Die übrigen Personen stehen in einem Jahr wieder in dieser Liste.',
    )
    expect(page.find('table').exists()).toBe(false)
    expect(page.text()).toContain('Zurzeit gibt es nichts aufzuräumen')
  })

  it('does not speak of others if everybody is deleted', async () => {
    const page = await open()
    await main(page).trigger('click')
    await press(page, 'Endgültig löschen')
    expect(page.get('[role="status"]').text()).toBe('Die Daten von 3 Läufern sind gelöscht.')
  })

  it('sends a double click only once', async () => {
    const page = await open()
    await main(page).trigger('click')
    const really = page.findAll('button').find((one) => one.text() === 'Endgültig löschen')!
    void really.trigger('click')
    void really.trigger('click')
    await flushPromises()
    expect(sent).toHaveLength(1)
  })

  it('changes nothing after "Abbrechen"', async () => {
    const page = await open()
    await main(page).trigger('click')
    await press(page, 'Abbrechen')
    expect(page.find('dialog[open]').exists()).toBe(false)
    expect(sent).toEqual([])
  })

  it('keeps everybody without a question', async () => {
    const page = await open()
    for (const name of ['Beispiel', 'Muster', 'Test']) await tick(page, name).setValue(false)
    expect(main(page).text()).toBe('Alle behalten')
    await main(page).trigger('click')
    await flushPromises()
    expect(sent).toEqual([{ delete: [], keep: ['b', 'm', 't'] }])
    expect(page.get('[role="status"]').text()).toBe('Die übrigen Personen stehen in einem Jahr wieder in dieser Liste.')
  })

  it('says so if it fails, and leaves the choice as it is', async () => {
    broken = true
    const page = await open()
    await tick(page, 'Muster').setValue(false)
    await main(page).trigger('click')
    await press(page, 'Endgültig löschen')
    expect(page.get('dialog[open] [role="alert"]').text()).toBe('Das hat nicht geklappt. Bitte versuche es noch einmal.')
    expect(tick(page, 'Muster').element.checked).toBe(false)

    for (const name of ['Beispiel', 'Test']) await tick(page, name).setValue(false)
    await press(page, 'Abbrechen')
    await main(page).trigger('click')
    await flushPromises()
    expect(page.get('[role="alert"]').text()).toBe('Das hat nicht geklappt. Bitte versuche es noch einmal.')
  })

  it('can be loaded again after a failure', async () => {
    loading = 500
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Läufer konnten nicht geladen werden.')
    loading = 200
    await press(page, 'Noch einmal versuchen')
    expect(names(page)).toHaveLength(3)
  })
})
