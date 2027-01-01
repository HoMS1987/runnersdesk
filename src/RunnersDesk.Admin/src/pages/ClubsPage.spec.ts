import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { RunnersClub } from '../clubs'
import ClubsPage from './ClubsPage.vue'

enableAutoUnmount(afterEach)

// Invented clubs only.
const club = (id: string, name: string, runners: number, spellings: string[] = []): RunnersClub => ({ id, name, runners, spellings })
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** The clubs and suggestions as the server has them, and the status of that answer. */
let clubs: RunnersClub[]
let similar: string[][]
let loading: number
/** What was sent, and the answer to it. */
let sent: [string, unknown][]
let reply: () => Response
/** What changes on the server with the next request. */
let effect: () => void

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init && url === '/api/teams') return json({ teams: clubs, similar }, loading)
    sent.push([`${init?.method} ${url}`, JSON.parse(init?.body as string)])
    effect()
    return reply()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const page = mount(ClubsPage, { attachTo: document.body, global: { plugins: [router] } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

const rows = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td').slice(1, 4).map((cell) => cell.text()))
const names = (page: Page) => rows(page).map((cells) => cells[0])
const tick = (page: Page, name: string) => page.findAll<HTMLInputElement>('tbody input').find((box) => box.element.labels![0]!.textContent === `${name} auswählen`)!
const button = (page: Page, text: string, within = '') => page.findAll(`${within} button`).find((one) => one.text() === text)!
async function press(page: Page, text: string, within = '') {
  await button(page, text, within).trigger('click')
  await flushPromises()
}
const hints = (page: Page) => page.findAll('.suggestion p').map((one) => one.text())
const said = (page: Page) => page.findAll('[role="status"]').at(-1)!.text()
/** Types into the search and waits until the list follows. */
async function searchFor(page: Page, text: string) {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
  await page.get('#search').setValue(text)
  vi.advanceTimersByTime(200)
  vi.useRealTimers()
  await flushPromises()
}

// Proves that clubs are joined only after a question, with the name somebody has chosen, and that suggestions are only suggestions.
describe('ClubsPage', () => {
  beforeEach(() => {
    clubs = [
      club('v', 'SV Musterdorf', 58),
      club('k', 'Musterdorf SV', 1),
      club('l', 'Lauftreff Beispielsee', 1038, ['LT Beispielsee', 'Beispielsee-Läufer']),
      club('j', 'SV Musterdorf 1920 e. V.', 3),
    ]
    similar = [['v', 'j', 'k']]
    loading = 200
    sent = []
    reply = () => new Response(null, { status: 204 })
    effect = () => {}
  })

  it('lists the clubs by name with their other spellings', async () => {
    const page = await open()
    expect(rows(page)).toEqual([
      ['Lauftreff Beispielsee', '1.038', 'LT Beispielsee, Beispielsee-Läufer'],
      ['Musterdorf SV', '1', ''],
      ['SV Musterdorf', '58', ''],
      ['SV Musterdorf 1920 e. V.', '3', ''],
    ])
    expect(hints(page)).toEqual(['Vielleicht derselbe Verein: SV Musterdorf, SV Musterdorf 1920 e. V., Musterdorf SV'])
  })

  it('joins a suggestion after a question and keeps the most frequent name', async () => {
    const page = await open()
    effect = () => {
      clubs = [club('v', 'SV Musterdorf', 62, ['Musterdorf SV', 'SV Musterdorf 1920 e. V.']), clubs[2]!]
      similar = []
    }
    await press(page, 'Zusammenführen', '.suggestion')
    const dialog = page.get('dialog[open]')
    expect(dialog.get('h2').text()).toBe('3 Vereine zusammenführen?')
    expect(dialog.findAll('label').map((one) => one.text())).toEqual(['SV Musterdorf (58 Läufer)', 'SV Musterdorf 1920 e. V. (3 Läufer)', 'Musterdorf SV (1 Läufer)'])
    expect(dialog.findAll<HTMLInputElement>('input').map((one) => one.element.checked)).toEqual([true, false, false])
    expect(dialog.text()).toContain('unter „SV Musterdorf“')
    expect(sent).toEqual([])

    await press(page, 'Zusammenführen', 'dialog[open]')

    expect(sent).toEqual([['POST /api/teams/merge', { into: 'v', from: ['j', 'k'] }]])
    expect(page.find('dialog[open]').exists()).toBe(false)
    expect(names(page)).toEqual(['Lauftreff Beispielsee', 'SV Musterdorf'])
    expect(hints(page)).toEqual([])
    expect(said(page)).toContain('Alle Läufer stehen jetzt unter „SV Musterdorf“.')
    // The pressed button is gone with the suggestion.
    expect(document.activeElement).toBe(page.get('h1').element)
  })

  it('joins ticked clubs under another name', async () => {
    const page = await open()
    expect(button(page, '2 Vereine zusammenführen')).toBeUndefined()
    await tick(page, 'Musterdorf SV').setValue(true)
    expect(page.get('.found').text()).toBe('„Musterdorf SV“ ist ausgewählt. Wähle mindestens einen weiteren Verein zum Zusammenführen.')
    expect(page.find('button.primary[aria-haspopup="dialog"]').exists()).toBe(false)
    // The tick stays while the search hides the club.
    await searchFor(page, 'beispiel')
    await tick(page, 'Lauftreff Beispielsee').setValue(true)
    await press(page, '2 Vereine zusammenführen')
    expect(page.findAll('dialog[open] label').map((one) => one.text())).toEqual(['Lauftreff Beispielsee (1.038 Läufer)', 'Musterdorf SV (1 Läufer)'])
    await page.findAll('dialog[open] input')[1]!.setValue(true)
    expect(page.get('dialog[open]').text()).toContain('unter „Musterdorf SV“')
    effect = () => (clubs = clubs.filter((one) => one.id !== 'l'))

    await press(page, 'Zusammenführen', 'dialog[open]')

    expect(sent).toEqual([['POST /api/teams/merge', { into: 'k', from: ['l'] }]])
    await press(page, 'Alle Vereine anzeigen')
    expect(tick(page, 'Musterdorf SV').element.checked).toBe(true)
    await tick(page, 'Musterdorf SV').setValue(false)
    expect(page.get('.found').text()).toBe('')
  })

  it('suggests the name most runners have, wherever it stands in the list', async () => {
    const page = await open()
    await tick(page, 'Musterdorf SV').setValue(true)
    await tick(page, 'SV Musterdorf').setValue(true)
    await press(page, '2 Vereine zusammenführen')
    const choices = page.findAll<HTMLInputElement>('dialog[open] input')
    expect(choices.map((one) => [one.element.labels![0]!.textContent!.trim(), one.element.checked])).toEqual([
      ['SV Musterdorf (58 Läufer)', true],
      ['Musterdorf SV (1 Läufer)', false],
    ])
  })

  it('changes nothing after "Abbrechen" and sends a double click only once', async () => {
    const page = await open()
    await press(page, 'Zusammenführen', '.suggestion')
    await press(page, 'Abbrechen', 'dialog[open]')
    expect(page.find('dialog[open]').exists()).toBe(false)
    expect(sent).toEqual([])

    await press(page, 'Zusammenführen', '.suggestion')
    const really = button(page, 'Zusammenführen', 'dialog[open]')
    void really.trigger('click')
    void really.trigger('click')
    await flushPromises()
    expect(sent).toHaveLength(1)
  })

  it('remembers that clubs are different', async () => {
    const page = await open()
    effect = () => (similar = [])
    await press(page, 'Verschiedene Vereine')
    expect(sent).toEqual([['POST /api/teams/different', { teams: ['v', 'j', 'k'] }]])
    expect(hints(page)).toEqual([])
    expect(names(page)).toHaveLength(4)
    expect(said(page)).toBe('Gemerkt. RunnersDesk schlägt diese Vereine nicht mehr zum Zusammenführen vor.')
  })

  it('shows only the first suggestions until somebody wants all', async () => {
    similar = [['v', 'k'], ['v', 'l'], ['v', 'j'], ['k', 'j'], ['k', 'l']]
    const page = await open()
    expect(hints(page)).toHaveLength(3)
    await press(page, 'Alle 5 Vorschläge anzeigen')
    expect(hints(page)).toHaveLength(5)
    expect(button(page, 'Alle 5 Vorschläge anzeigen')).toBeUndefined()
    expect(document.activeElement).toBe(page.findAll('.suggestion')[3]!.get('button').element)
  })

  it('finds a club by another spelling', async () => {
    const page = await open()
    await searchFor(page, 'lt beisp')
    expect(names(page)).toEqual(['Lauftreff Beispielsee'])
    expect(page.get('.found').text()).toBe('1 von 4')
    await searchFor(page, 'gibt es nicht')
    expect(page.text()).toContain('Kein Verein passt dazu.')
    await press(page, 'Alle Vereine anzeigen')
    expect(names(page)).toHaveLength(4)
  })

  it('renames a club', async () => {
    const page = await open()
    await page.findAll('tbody button')[1]!.trigger('click')
    const field = page.get<HTMLInputElement>('#club-name')
    expect(field.element.value).toBe('Musterdorf SV')
    await field.setValue('  ')
    await page.get('dialog[open] form').trigger('submit')
    await flushPromises()
    expect(page.get('#club-name-problem').text()).toBe('Bitte gib einen Namen ein.')
    expect(sent).toEqual([])

    reply = () => json({ name: 'SV Musterdorf' }, 409)
    await field.setValue('sv musterdorf')
    await page.get('dialog[open] form').trigger('submit')
    await flushPromises()
    expect(page.get('#club-name-problem').text()).toContain('So heißt schon „SV Musterdorf“')
    expect(field.attributes('aria-describedby')).toContain('club-name-problem')
    expect(document.activeElement).toBe(field.element)

    reply = () => new Response(null, { status: 204 })
    effect = () => (clubs = clubs.map((one) => (one.id === 'k' ? club('k', 'SV Neu', 1, ['Musterdorf SV']) : one)))
    await field.setValue(' SV Neu ')
    await page.get('dialog[open] form').trigger('submit')
    await flushPromises()
    expect(sent.at(-1)).toEqual(['PUT /api/teams/k', { name: 'SV Neu' }])
    expect(page.find('dialog[open]').exists()).toBe(false)
    expect(names(page)).toContain('SV Neu')
    expect(said(page)).toBe('Der Verein heißt jetzt „SV Neu“.')
  })

  // The button on the page, and whether a dialog asks before anything is sent.
  it.each([
    ['Zusammenführen', true],
    ['Umbenennen', true],
    ['Verschiedene Vereine', false],
  ])('"%s" says that it has failed, and that somebody else was faster', async (text, asks) => {
    const page = await open()
    const act = async () => {
      if (!page.find('dialog[open]').exists()) await press(page, text)
      if (asks) await page.get('dialog[open] .primary').trigger('click')
      await flushPromises()
    }
    reply = () => new Response(null, { status: 500 })
    await act()
    expect(page.get('[role="alert"]').text()).toBe('Das hat nicht geklappt. Bitte versuche es noch einmal.')
    expect(names(page)).toHaveLength(4)

    reply = () => new Response(null, { status: 404 })
    effect = () => {
      clubs = clubs.slice(0, 1)
      similar = []
    }
    await act()
    expect(page.find('dialog[open]').exists()).toBe(false)
    expect(page.get('[role="alert"]').text()).toContain('inzwischen an einem anderen Computer geändert')
    expect(names(page)).toEqual(['SV Musterdorf'])
  })

  it('says that there is no club yet, and can be loaded again after a failure', async () => {
    loading = 500
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Vereine konnten nicht geladen werden.')
    loading = 200
    clubs = []
    similar = []
    await press(page, 'Noch einmal versuchen')
    expect(page.text()).toContain('Noch kein Verein.')
  })
})
