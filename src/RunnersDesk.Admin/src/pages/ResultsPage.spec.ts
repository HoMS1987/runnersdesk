import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView } from '../events'
import type { Result } from '../results'
import { sessionKey } from '../session'
import ResultsPage from './ResultsPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string, withoutScoring = false) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring, entries: 0, ageClasses: null, certificateDesignId: null })
const autumn: EventView = {
  id: 'e1',
  name: 'Herbstlauf',
  day: '2027-10-09',
  location: null,
  state: 'Planned',
  ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' },
  ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }],
  closedAt: null, isPractice: false,
  races: [race('r0', 'Bambini', true), race('r1', '10 km'), race('r2', '5/2 km')],
}
const result = (id: string, number: number | null, lastName: string | null, more: Partial<Result> = {}): Result => ({
  id,
  number,
  firstName: lastName && 'Kim',
  lastName,
  birthYear: 1990,
  club: null,
  town: null,
  ageClass: 'M35',
  place: null,
  genderPlace: null,
  ageClassPlace: null,
  timeMs: null,
  status: 'Regular',
  sameTime: false,
  ...more,
})
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

let stored: EventView
/** The results of each race. */
let results: Record<string, Result[]>
/** The results cannot be loaded. */
let broken: boolean
/** Addresses of the PDFs somebody has asked for, below the event. */
let pdfs: string[]
/** Answers for a PDF. */
let pdf: () => Response | Promise<Response>
/** Every change, with its body. */
let sent: [string, unknown][]
/** Answers a change; it may change `results` as the server would. */
let reply: () => Response
/** What the club leaves out of its lists; null if the server cannot say. */
let hidden: string[] | null
/** The logo of the club. */
let logo: string | null
/** The designs of the club for certificates; null if the server cannot say. */
let designs: { id: string; name: string; namesPlace: boolean }[] | null
/** Names of the files the browser has saved. */
let saved: string[]
const notice = ref('')

async function open(rights = ['SeeRegistrations', 'ManageTimes']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    const path = url.replace('/api/events/e1/', '')
    if (init) {
      sent.push([path, JSON.parse(init.body as string)])
      return reply()
    }
    if (path.includes('.pdf')) {
      pdfs.push(path)
      return pdf()
    }
    if (path === '/api/certificate-designs') return json(designs, designs ? 200 : 500)
    if (path === '/api/club/list-columns') return json({ hidden }, hidden ? 200 : 500)
    return path.endsWith('/results') ? json(results[path.split('/')[1]!], broken ? 500 : 200) : json(stored)
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const Frame = defineComponent({ setup: () => (provideEvent(() => 'e1'), () => h(ResultsPage)) })
  const session = { session: ref({ logo }), notice, can: (right: string) => rights.includes(right) }
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

const rows = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))
const lead = (page: Page) => page.get('.lead').text()
const buttons = (page: Page) => page.findAll('.heading button').map((one) => one.text())
const button = (page: Page, name: string) => page.findAll('button').find((one) => one.text() === name)!
async function click(page: Page, name: string) {
  await button(page, name).trigger('click')
  await flushPromises()
}
/** The dialog that is open. */
const dialog = (page: Page) => page.get('dialog[open]')
async function submit(page: Page) {
  await dialog(page).get('form').trigger('submit')
  await flushPromises()
}
/** The boxes to tick in the open dialog. */
const ticks = (page: Page) => dialog(page).findAll('label.check')
const boxes = (page: Page) => ticks(page).map((one) => one.text())
const box = (page: Page, text: string) => ticks(page).find((one) => one.text() === text)!.get<HTMLInputElement>('input')
/** The headings in the preview of a line. */
const preview = (page: Page) => dialog(page).findAll('.preview strong').map((one) => one.text())
/** The choices in the address of the last PDF. */
const asked = () => Object.fromEntries(new URLSearchParams(pdfs.at(-1)!.split('?')[1]))

// Proves that the page never shows a place that is not decided, asks for exactly the PDF somebody has chosen, and keeps its lists up to date.
describe('ResultsPage', () => {
  beforeEach(() => {
    stored = structuredClone(autumn)
    designs = []
    results = {
      r0: [result('k', 1, 'Kind'), result('l', 2, 'Kinder')],
      r1: [
        result('a', 5, 'Erste', { place: 1, genderPlace: 1, ageClassPlace: 1, timeMs: 2_400_000, club: 'SV Musterdorf', town: 'Musterdorf' }),
        result('b', 12, 'Gleich', { sameTime: true, timeMs: 2_922_000, ageClassPlace: 2, town: 'Beispielstadt' }),
        result('c', 4, 'Genauso', { sameTime: true, timeMs: 2_922_000, ageClass: null, birthYear: null }),
      ],
      r2: [],
    }
    broken = false
    hidden = []
    logo = null
    pdfs = []
    pdf = () => new Response('%PDF', { status: 200 })
    sent = []
    reply = () => new Response(null, { status: 204 })
    saved = []
    notice.value = ''
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:pdf', revokeObjectURL: () => undefined }))
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
  })
  afterEach(() => vi.restoreAllMocks())

  it('begins with a race that has places and shows them in the order of the server', async () => {
    const page = await open()
    expect(lead(page)).toBe('10 km: 3 Personen im Ziel')
    expect(page.findAll('th').map((one) => one.text())).toEqual(['Platz', 'Nr.', 'Name', 'Jg.', 'Verein/Ort', 'AK', 'Platz AK', 'Platz m/w', 'Zeit'])
    expect(rows(page)).toEqual([
      ['1', '5', 'Kim Erste', '1990', 'SV Musterdorf', 'M35', '1', '1', '40:00'],
      ['offen', '12', 'Kim Gleich', '1990', 'Beispielstadt', 'M35', '2', 'offen', '48:42'],
      ['offen', '4', 'Kim Genauso', '', '', '', '–', 'offen', '48:42'],
    ])
  })

  it('shows those without a place with the reason', async () => {
    results.r1 = [
      result('x', 7, 'Raus', { status: 'Disqualified', timeMs: 2_000_000 }),
      result('y', null, null, { status: 'DidNotFinish', ageClass: null }),
      result('z', 9, 'Hase', { timeMs: 3_000_000 }),
      result('o', 10, 'Offen'),
    ]
    const page = await open()
    expect(rows(page).map((row) => [row[0], row[2], row[8]])).toEqual([
      ['–', 'Kim RausDisqualifiziert', '33:20'],
      ['–', 'Gelöschte PersonAufgegeben', '–'],
      ['–', 'Kim Hase', '50:00'],
      ['–', 'Kim Offen', 'fehlt'],
    ])
    expect(lead(page)).toBe('10 km: noch niemand im Ziel')
    expect(page.get('.note').text()).toBe('1 Person in der Wertung hat noch keine Zeit. Jetzt klären')
  })

  // Without this, a finisher without a year of birth is missing in the lists for the prizes and nobody notices.
  it('says how many at the finish have no age class', async () => {
    results.r1!.push(
      result('d', 8, 'Fehlt', { ageClass: null }),
      result('e', 9, null, { ageClass: null, timeMs: 3_000_000, place: 4 }),
      result('f', 10, 'Raus', { ageClass: null, timeMs: 3_100_000, status: 'Disqualified' }),
    )
    const page = await open()
    const note = page.findAll('.note').find((one) => one.text().includes('Altersklasse'))!
    expect(note.text()).toContain('Bei 1 Person im Ziel fehlt die Altersklasse')
    expect(note.get('a').attributes('href')).toBe('/events/e1/registrations?only=ageClass')
    expect(page.findAll('a').find((one) => one.text() === 'Entscheidungen ändern')!.attributes('href')).toBe('/events/e1/times/open')
  })

  it('says what is still open and leads there, but only those who may decide', async () => {
    results.r1!.push(result('d', 8, 'Fehlt'), result('e', 9, 'Doch', { status: 'DidNotStart', timeMs: 3_000_000 }))
    const page = await open()
    const text = '1 Person in der Wertung hat noch keine Zeit. Bei 3 Personen mit Zeit ist noch etwas zu klären.'
    expect(page.get('.note').text()).toBe(`${text} Jetzt klären`)
    expect(page.get('.note a').attributes('href')).toBe('/events/e1/times/open')
    await click(page, 'Ergebnisliste (PDF)')
    expect(dialog(page).get('.note').text()).toBe('Noch ist etwas zu klären: Wer keine Zeit hat, fehlt in der PDF. Bei gleicher Zeit fehlt der Platz.')

    const reader = await open(['SeeRegistrations'])
    expect(reader.get('.note').text()).toBe(text)
    expect(button(reader, 'Jemanden disqualifizieren')).toBeUndefined()
    expect(buttons(reader)).toEqual(['Urkunden (PDF)', 'Ergebnisliste (Excel)', 'Ergebnisliste (PDF)'])
  })

  it('changes the race and never shows an old answer below the new name', async () => {
    const page = await open()
    const pressed = () => page.findAll('[aria-pressed="true"]').map((one) => one.text())
    expect(pressed()).toEqual(['10 km'])
    // The answer for the race left comes last.
    let late = () => {}
    const usual = fetch
    vi.stubGlobal('fetch', (url: string) =>
      url.includes('/r0/') ? new Promise((resolve) => (late = () => resolve(json(results.r0)))) : usual(url))
    await click(page, 'Bambini')
    expect(lead(page)).toBe('')
    expect(buttons(page)).toEqual([])
    await click(page, '5/2 km')
    late()
    await flushPromises()
    expect(pressed()).toEqual(['5/2 km'])
    expect(lead(page)).toBe('5/2 km: noch niemand im Ziel')
    expect(page.text()).toContain('Für diesen Wettbewerb ist niemand gemeldet.')
    expect(buttons(page)).toEqual([])
  })

  it('names each dialog after its own heading', async () => {
    const page = await open()
    const names = page.findAll('dialog').map((dialog) => page.get(`[id="${dialog.attributes('aria-labelledby')}"]`).text())
    expect(names).toEqual(expect.arrayContaining(['Ergebnisliste (Excel)']))
    expect(new Set(names).size).toBe(names.length)
  })

  it('offers only certificates for a race without scoring', async () => {
    const page = await open()
    await click(page, 'Bambini')
    expect(lead(page)).toBe('Bambini: 2 Personen, ohne Zeiten und Plätze')
    expect(page.find('table').exists()).toBe(false)
    expect(page.find('.note').exists()).toBe(false)
    expect(buttons(page)).toEqual(['Urkunden (PDF)'])
    expect(button(page, 'Jemanden disqualifizieren')).toBeUndefined()
    await click(page, 'Urkunden (PDF)')
    expect(dialog(page).findAll('select')).toHaveLength(0)
    await submit(page)
    expect(pdfs[0]).toMatch(/^races\/r0\/certificates\.pdf\?/)
    expect(saved).toEqual(['Herbstlauf, Urkunden Bambini.pdf'])
  })

  it('asks for the list as chosen and saves it', async () => {
    // The name of a deleted person never shows, so nobody has to look after it.
    results.r1!.push(result('g', 20, null, { timeMs: 3_000_000, place: 4, birthYear: null }))
    const page = await open()
    await click(page, 'Ergebnisliste (PDF)')
    await submit(page)
    expect(pdfs[0]).toMatch(/^races\/r1\/results\.pdf\?/)
    expect(asked()).toEqual({ kind: 'Overall', names: 'Full', hideMinors: 'false', town: 'true', language: 'de' })
    expect(saved).toEqual(['Herbstlauf, Ergebnisliste 10 km.pdf'])
    expect(notice.value).toBe('„Herbstlauf, Ergebnisliste 10 km.pdf“ ist erstellt und liegt bei den Downloads.')
    expect(page.find('dialog[open]').exists()).toBe(false)

    await click(page, 'Ergebnisliste (PDF)')
    await page.get('#list-kind').setValue('AgeClasses')
    await page.get('#list-names').setValue('Shortened')
    const [minors, town] = dialog(page).findAll('input')
    expect(dialog(page).find('.hint[role="status"]').exists()).toBe(false)
    await minors!.setValue(true)
    expect(dialog(page).get('.hint[role="status"]').text()).toBe('Bei 1 Person ist kein Jahrgang bekannt. Ihr Name bleibt sichtbar.')
    await town!.setValue(false)
    await submit(page)
    expect(asked()).toEqual({ kind: 'AgeClasses', names: 'Shortened', hideMinors: 'true', town: 'false', language: 'de' })
    await click(page, 'Ergebnisliste (PDF)')
    await page.get('#list-names').setValue('None')
    expect(boxes(page)).toEqual(['Startnummer', 'Altersklasse', 'Platz in der Altersklasse'])
    expect(sent).toEqual([])
  })

  it('leaves out the columns the club does not want, and remembers them', async () => {
    hidden = ['Year']
    const page = await open()
    await click(page, 'Ergebnisliste (PDF)')
    expect(preview(page)).toEqual(['Platz', 'Nr.', 'Name', 'Verein/Ort', 'AK', 'Platz AK', 'Zeit'])
    await box(page, 'Verein').setValue(false)
    expect(preview(page)).toEqual(['Platz', 'Nr.', 'Name', 'AK', 'Platz AK', 'Zeit'])
    // Without the column there is no place for the town.
    expect(boxes(page)).not.toContain('Wohnort zeigen, wenn jemand keinen Verein hat')
    await submit(page)
    expect(asked().hide).toBe('Year,Club')
    expect(sent).toEqual([['/api/club/list-columns', { hidden: ['Year', 'Club'] }]])

    // Somebody else has created a list in the meantime.
    hidden = ['AgeClassPlace']
    await click(page, 'Ergebnisliste (PDF)')
    expect(preview(page)).toEqual(['Platz', 'Nr.', 'Name', 'Jg.', 'Verein/Ort', 'AK', 'Zeit'])
    await submit(page)
    expect(asked().hide).toBe('AgeClassPlace')
    expect(sent).toHaveLength(1)
  })

  it('keeps the start number on a list without names', async () => {
    hidden = ['Number']
    const page = await open()
    await click(page, 'Ergebnisliste (PDF)')
    expect(box(page, 'Startnummer').element.checked).toBe(false)
    await page.get('#list-names').setValue('None')
    expect([box(page, 'Startnummer').element.checked, box(page, 'Startnummer').element.disabled]).toEqual([true, true])
    expect(preview(page)).toEqual(['Platz', 'Nr.', 'AK', 'Platz AK', 'Zeit'])
    await submit(page)
    // That was not the choice of the club for its other lists.
    expect(sent).toEqual([])
  })

  it('creates a list even if the columns cannot be remembered', async () => {
    hidden = null
    // The connection is lost.
    reply = () => { throw new TypeError('Failed to fetch') }
    const page = await open()
    await click(page, 'Ergebnisliste (PDF)')
    await box(page, 'Jahrgang').setValue(false)
    await submit(page)
    expect(asked().hide).toBe('Year')
    expect(saved).toHaveLength(1)
  })

  it('does not remember the columns of a list that could not be created', async () => {
    pdf = () => json({}, 500)
    const page = await open()
    await click(page, 'Ergebnisliste (PDF)')
    await box(page, 'Jahrgang').setValue(false)
    await submit(page)
    expect(sent).toEqual([])
  })

  it('offers certificates without the logo only to a club that has one', async () => {
    logo = 'l1'
    const page = await open()
    await click(page, 'Urkunden (PDF)')
    await submit(page)
    expect(asked().logo).toBe('true')
    await click(page, 'Urkunden (PDF)')
    await box(page, 'Logo des Vereins').setValue(false)
    await submit(page)
    expect(asked().logo).toBe('false')
  })

  it('asks for certificates as chosen, without a place if there should be none', async () => {
    const page = await open()
    await click(page, 'Urkunden (PDF)')
    await submit(page)
    expect(asked()).toEqual({ recipients: 'Everybody', signatures: 'false', language: 'de', place: 'AgeClass' })
    await click(page, 'Urkunden (PDF)')
    await page.get('#certificate-for').setValue('FirstThree')
    await page.get('#certificate-place').setValue('')
    await dialog(page).get('input').setValue(true)
    await submit(page)
    expect(asked()).toEqual({ recipients: 'FirstThree', signatures: 'true', language: 'de' })
  })

  it('creates certificates with a design of the club and remembers it for the race', async () => {
    designs = [{ id: 'd1', name: 'Herbstlauf', namesPlace: true }, { id: 'd2', name: 'Kinder', namesPlace: false }]
    stored.races[1]!.certificateDesignId = 'd1'
    logo = 'l1'
    reply = () => {
      stored.races[1]!.certificateDesignId = 'd2'
      return new Response(null, { status: 204 })
    }
    const page = await open()
    const design = () => page.get<HTMLSelectElement>('#certificate-design')
    await click(page, 'Urkunden (PDF)')
    expect(design().element.value).toBe('d1')
    expect(design().findAll('option').map((one) => one.text())).toEqual(['Herbstlauf', 'Kinder', 'RunnersDesk'])
    // It has its own lines and its own place for the logo.
    expect(boxes(page)).toEqual([])
    await submit(page)
    expect(asked()).toMatchObject({ design: 'd1', place: 'AgeClass' })
    expect(asked().logo).toBeUndefined()
    expect(sent).toEqual([])

    await click(page, 'Urkunden (PDF)')
    await page.get('#certificate-place').setValue('')
    await design().setValue('d2')
    expect(dialog(page).text()).toContain('Diese Vorlage nennt keinen Platz.')
    expect(page.find('#certificate-place').exists()).toBe(false)
    await submit(page)
    // Without any place the server would leave out the time as well.
    expect(asked()).toMatchObject({ design: 'd2', place: 'Overall' })
    expect(sent).toEqual([['races/r1/certificate-design', { id: 'd2' }]])

    await click(page, 'Urkunden (PDF)')
    expect(design().element.value).toBe('d2')
    await design().setValue('')
    expect(boxes(page)).toEqual(['Linien für Unterschriften', 'Logo des Vereins'])
    await submit(page)
    expect(asked().design).toBeUndefined()
    expect(sent.at(-1)).toEqual(['races/r1/certificate-design', { id: null }])
  })

  it('remembers no design if there is no PDF', async () => {
    designs = [{ id: 'd1', name: 'Herbstlauf', namesPlace: true }]
    pdf = () => new Response(null, { status: 500 })
    const page = await open()
    await click(page, 'Urkunden (PDF)')
    await page.get('#certificate-design').setValue('d1')
    await submit(page)
    expect(sent).toEqual([])
  })

  it('offers the certificate of RunnersDesk if the designs cannot be loaded, and forgets nothing', async () => {
    designs = null
    stored.races[1]!.certificateDesignId = 'd1'
    const page = await open()
    await click(page, 'Urkunden (PDF)')
    expect(dialog(page).get('[role="alert"]').text()).toContain('Die eigenen Vorlagen konnten nicht geladen werden.')
    await submit(page)
    expect(asked().design).toBeUndefined()
    expect(sent).toEqual([])
  })

  it('falls back to the certificate of RunnersDesk if the remembered design was deleted', async () => {
    designs = [{ id: 'd2', name: 'Kinder', namesPlace: false }]
    stored.races[1]!.certificateDesignId = 'd1'
    const page = await open()
    await click(page, 'Urkunden (PDF)')
    // Its value would be empty as well if nothing at all was chosen.
    expect(page.get<HTMLSelectElement>('#certificate-design').element.selectedOptions[0]?.text).toBe('RunnersDesk')
  })

  it('replaces what a file name cannot contain', async () => {
    results.r2 = results.r1!
    const page = await open()
    await click(page, '5/2 km')
    await click(page, 'Ergebnisliste (PDF)')
    await submit(page)
    expect(saved).toEqual(['Herbstlauf, Ergebnisliste 5-2 km.pdf'])
  })

  it('says why there is no PDF and creates only one at a time', async () => {
    const page = await open()
    let answer = (_: Response) => {}
    pdf = () => new Promise<Response>((resolve) => (answer = resolve))
    await click(page, 'Ergebnisliste (PDF)')
    await submit(page)
    await submit(page)
    expect(pdfs).toHaveLength(1)
    expect(dialog(page).get('button.primary').text()).toBe('PDF wird erstellt …')
    answer(json({ reason: 'Nobody' }, 409))
    await flushPromises()
    expect(dialog(page).get('[role="alert"]').text()).toBe('Dafür gibt es noch niemanden mit einem Ergebnis.')
    pdf = () => json({}, 500)
    await submit(page)
    expect(dialog(page).get('[role="alert"]').text()).toContain('Die PDF konnte nicht erstellt werden.')
    pdf = () => Promise.reject(new TypeError('offline'))
    await submit(page)
    expect(dialog(page).get('[role="alert"]').text()).toContain('Die PDF konnte nicht erstellt werden.')
    expect(saved).toEqual([])
    expect(notice.value).toBe('')
  })

  it('disqualifies somebody with a time and shows the new places', async () => {
    results.r1!.push(result('d', 8, 'Fehlt'), result('g', 20, null, { timeMs: 3_000_000, place: 4 }))
    results.r1!.push(result('x', 21, 'Raus', { timeMs: 3_100_000, status: 'Disqualified' }))
    const page = await open()
    await click(page, 'Jemanden disqualifizieren')
    await page.get('#disqualify-who').setValue('b')
    await click(page, 'Abbrechen')
    // Somebody chosen before must not be disqualified by an Enter now.
    await click(page, 'Jemanden disqualifizieren')
    expect(dialog(page).get('h2').text()).toBe('Disqualifizieren: 10 km')
    // By number, and only those with a time.
    expect(dialog(page).findAll('option').map((one) => one.text())).toEqual([
      'Bitte wählen', '4: Kim Genauso', '5: Kim Erste', '12: Kim Gleich', '20: Gelöschte Person',
    ])
    await submit(page)
    expect(sent).toEqual([])
    expect(dialog(page).get('.invalid').text()).toBe('Wähle aus, um wen es geht.')

    await page.get('#disqualify-who').setValue('a')
    await page.get('#disqualify-reason').setValue(' Abgekürzt ')
    reply = () => {
      results.r1 = [result('b', 12, 'Gleich', { place: 1, timeMs: 2_922_000 }), result('a', 5, 'Erste', { status: 'Disqualified', timeMs: 2_400_000 })]
      return new Response(null, { status: 204 })
    }
    await submit(page)
    expect(sent).toEqual([['cases/a/status', { status: 'Disqualified', reason: 'Abgekürzt' }]])
    expect(notice.value).toBe('Kim Erste ist disqualifiziert. Mit „Entscheidungen ändern“ lässt sich das zurücknehmen.')
    expect(rows(page).map((row) => row[0])).toEqual(['1', '–'])
    expect(document.activeElement?.tagName).toBe('H1')
  })

  it('writes down no reason about a deleted person', async () => {
    results.r1!.push(result('g', 20, null, { timeMs: 3_000_000 }))
    const page = await open()
    await click(page, 'Jemanden disqualifizieren')
    await page.get('#disqualify-reason').setValue('Abgekürzt')
    await page.get('#disqualify-who').setValue('g')
    expect(page.find('#disqualify-reason').exists()).toBe(false)
    await submit(page)
    expect(sent).toEqual([['cases/g/status', { status: 'Disqualified', reason: null }]])
  })

  it('says why somebody was not disqualified and shows the new state', async () => {
    const page = await open()
    await click(page, 'Jemanden disqualifizieren')
    await page.get('#disqualify-who').setValue('a')
    const problem = () => dialog(page).get('[role="alert"]').text()
    reply = () => json({}, 500)
    await submit(page)
    expect(problem()).toContain('Das wurde nicht gespeichert.')
    reply = () => json({ reason: 'ChangedMeanwhile' }, 409)
    results.r1!.shift()
    await submit(page)
    expect(problem()).toContain('Inzwischen hat sich etwas geändert.')
    expect(rows(page)).toHaveLength(2)
    await page.get('#disqualify-who').setValue('b')
    reply = () => json({ reason: 'Closed' }, 409)
    stored.state = 'Closed'
    await submit(page)
    expect(problem()).toContain('Die Veranstaltung wurde inzwischen abgeschlossen.')
    expect(button(page, 'Jemanden disqualifizieren')).toBeUndefined()
    // Lists and certificates are often made afterwards.
    expect(buttons(page)).toEqual(['Urkunden (PDF)', 'Ergebnisliste (Excel)', 'Ergebnisliste (PDF)'])
    expect(notice.value).toBe('')
  })

  it('can load again after a failure', async () => {
    broken = true
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Ergebnisse konnten nicht geladen werden.')
    expect(buttons(page)).toEqual([])
    broken = false
    await click(page, 'Noch einmal versuchen')
    expect(rows(page)).toHaveLength(3)
    expect(page.find('[role="alert"]').exists()).toBe(false)
  })

  it('leads on to the closing, but only those who may close and only with results', async () => {
    const onward = (page: Awaited<ReturnType<typeof open>>) => page.findAll('a').map((link) => link.attributes('href')).includes('/events/e1/closing')
    expect(onward(await open())).toBe(true)
    expect(onward(await open(['SeeRegistrations']))).toBe(false)
    results = { r1: [], r2: [], r3: [] }
    expect(onward(await open())).toBe(false)
  })

  it('works without a race', async () => {
    stored.races = []
    const page = await open()
    expect(page.text()).toContain('Diese Veranstaltung hat noch keinen Wettbewerb.')
    expect(page.find('[role="group"]').exists()).toBe(false)
  })
})
