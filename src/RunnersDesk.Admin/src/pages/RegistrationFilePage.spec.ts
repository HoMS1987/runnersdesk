import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView } from '../events'
import { i18n } from '../i18n'
import { fields, keepOpenFile, keptLeftOut, type CheckView, type Field, type FileView, type RowProblem } from '../registrationFile'
import { sessionKey } from '../session'
import RegistrationFilePage from './RegistrationFilePage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const autumn: EventView = { id: 'e1', name: 'Herbstlauf', day: '2027-10-09', location: null, state: 'Planned', ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' }, ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }], closedAt: null, isPractice: false, races: [race('r1', '10 km'), race('r2', '5 km')] }
const column = (index: number, heading: string | null, field: Field | null, ...samples: string[]) => ({ index, heading, field, samples })
/** Column 3 is empty in the file, so the server leaves it out. */
const looked: FileView = {
  sheets: [''], sheet: 0, letters: null, rows: 4, firstRow: 2, headingsKnown: true, names: [],
  columns: [column(0, 'Vorname', 'FirstName', 'Anna', 'Kim'), column(1, 'Name', 'LastName', 'Muster', 'Probe'), column(2, 'geb.', 'Birth', '1987-10-03', '1990'), column(4, 'Lauf', 'Race', '10 km')],
}
const suggested = ['FirstName', 'LastName', 'Birth', null, 'Race']
const checked: CheckView = { added: 3, numbers: 0, present: 0, skipped: 0, notable: 0, rows: [], unknownRaces: [], importId: null }

let stored: EventView
/** The answers to the three requests: the columns, the check and the import. */
let columns: (chosen: (Field | null)[] | null) => Response | Promise<Response>
let check: () => Response | Promise<Response>
let store: () => Response | Promise<Response>
/** Every file that was sent: address, name, content and choices. */
let sent: { url: string; name: string; text: string; choices: Record<string, unknown> }[]
let user: string
const notice = ref('')
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return json(stored)
    const form = init.body as FormData
    const file = form.get('file') as File
    sent.push({ url: url.replace('/api/events/e1/imports', ''), name: file.name, text: await file.text(), choices: JSON.parse(form.get('choices') as string) })
    return url.endsWith('/columns') ? columns(sent.at(-1)!.choices.columns as (Field | null)[] | null) : url.endsWith('/check') ? check() : store()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const Frame = defineComponent({ setup: () => (provideEvent(() => 'e1'), () => h(RegistrationFilePage)) })
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: { session: ref({ user }), notice, can: () => true } } } })
  await flushPromises()
  return { page, router }
}
type Page = Awaited<ReturnType<typeof open>>['page']

/** Waits for the reading of the file as well, which takes more than one round. */
const settle = () => new Promise((resolve) => setTimeout(resolve, 5)).then(flushPromises)
async function choose(page: Page, file = new File(['inhalt'], 'herbst.csv')) {
  const input = page.get<HTMLInputElement>('input[type="file"]')
  Object.defineProperty(input.element, 'files', { value: [file], configurable: true })
  await input.trigger('change')
  await settle()
}
const buttons = (page: Page) => page.findAll('button').map((b) => b.text())
async function press(page: Page, name: string) {
  const button = page.findAll('button').find((b) => b.text() === name)
  if (!button) throw new Error(`No button "${name}" in ${buttons(page)}`)
  await button.trigger('click')
  await settle()
}
async function pick(page: Page, label: string, value: string) {
  await page.get(`select[aria-label="${label}"]`).setValue(value)
  await settle()
}
const meanings = (page: Page) => page.findAll<HTMLSelectElement>('tbody select').map((s) => s.element.value)
const rows = (page: Page) => page.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))
const alert = (page: Page) => page.find('[role="alert"]').exists() && page.get('[role="alert"]').text()
const focused = () => document.activeElement?.tagName
const problem = (field: Field, kind: RowProblem['kind'], text: string | null = null, otherLine: number | null = null): RowProblem => ({ field, kind, text, otherLine })

// Proves that nothing is stored before somebody has seen the columns and the rows, and that the choices reach the server.
describe('RegistrationFilePage', () => {
  beforeEach(() => {
    stored = structuredClone(autumn)
    sent = []
    user = 'Alex'
    notice.value = ''
    keepOpenFile(null)
    // Like the server: with the meanings somebody has chosen, otherwise with a suggestion.
    columns = (chosen) => json({ ...looked, columns: looked.columns.map((c) => (chosen ? { ...c, field: chosen[c.index] } : c)) })
    check = () => json(checked)
    store = () => json({ ...checked, importId: 'i1' })
  })
  afterEach(() => {
    i18n.global.locale.value = 'de'
  })

  it('takes over a file in two steps', async () => {
    const { page, router } = await open()
    expect(page.get('.lead').text()).toContain('Schritt 1 von 2')
    expect(buttons(page)).toEqual([])

    await choose(page)
    expect(sent).toEqual([{ url: '/columns', name: 'herbst.csv', text: 'inhalt', choices: { letters: 'Western', sheet: 0, firstRow: 0, columns: null, races: [] } }])
    expect(page.get('.name').text()).toBe('herbst.csv 4 Zeilen')
    expect(rows(page).map((cells) => [cells[0], cells[2]])).toEqual([['Vorname', 'Anna · Kim'], ['Name', 'Muster · Probe'], ['geb.', '03.10.1987 · 1990'], ['Lauf', '10 km']])
    expect(meanings(page)).toEqual(['FirstName', 'LastName', 'Birth', 'Race'])
    expect(page.text()).toContain('Startnummern sind keine dabei')
    expect(page.text()).toContain('gibt es keine Altersklasse')
    expect(page.find('#sheet, #letters, input[type="checkbox"]').exists()).toBe(false)
    expect(focused()).toBe('H1')

    await press(page, 'Weiter: prüfen')
    const choices = { letters: 'Western', sheet: 0, firstRow: 2, columns: suggested, races: [] }
    expect(sent.slice(1)).toEqual([{ url: '/check', name: 'herbst.csv', text: 'inhalt', choices }])
    expect(page.get('.lead').text()).toBe('Schritt 2 von 2: Noch ist nichts gespeichert.')
    expect(focused()).toBe('H1')

    await press(page, '3 Meldungen übernehmen')
    expect(sent.slice(2)).toEqual([{ url: '', name: 'herbst.csv', text: 'inhalt', choices }])
    expect(router.currentRoute.value.path).toBe('/events/e1/registrations')
    expect(notice.value).toBe('Die Datei ist eingelesen: 3 übernommen, 0 nicht.')
  })

  it('writes dates as they are written in the language', async () => {
    i18n.global.locale.value = 'en'
    const { page } = await open()
    await choose(page)
    expect(rows(page)[2]![2]).toBe('1987-10-03 · 1990')
  })

  it('gives a meaning to one column only and says which one lost it', async () => {
    const { page } = await open()
    await choose(page)
    await pick(page, 'Bedeutung der Spalte Name', 'FirstName')
    expect(sent[1]!.choices.columns).toEqual([null, 'FirstName', 'Birth', null, 'Race'])
    expect(page.get('.moved').text()).toBe('„Vorname“ gilt jetzt für diese Spalte und nicht mehr für „Vorname“.')
    await pick(page, 'Bedeutung der Spalte geb.', '')
    expect(sent[2]!.choices.columns).toEqual([null, 'FirstName', null, null, 'Race'])
    expect(page.find('.moved').exists()).toBe(false)
  })

  it.each([
    [['FirstName', null], false],
    [[null, 'LastName'], false],
    [['FirstName', 'LastName'], true],
    [['FullName', null], true],
    [[null, 'FullNameLastFirst'], true],
  ] as [(Field | null)[], boolean][])('goes on with the columns %j: %s', async (known, works) => {
    columns = () => json({ ...looked, columns: known.map((field, index) => column(index, `S${index}`, field, 'x')) })
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    expect(sent.length).toBe(works ? 2 : 1)
    expect(alert(page)).toBe(works ? false : 'Es fehlt noch der Name. Wähle „Vorname“ und „Nachname“, oder „Vorname Nachname“, wenn beides in einer Spalte steht.')
  })

  it('shows how a name in one column is taken apart', async () => {
    columns = () => json({ ...looked, columns: [column(0, null, 'FullName', 'Anna Maria Muster')], names: [{ firstName: 'Anna Maria', lastName: 'Muster' }] })
    const { page } = await open()
    await choose(page)
    expect(rows(page)[0]![0]).toBe('Spalte 1')
    expect(rows(page)[0]![2]).toBe('Vorname Anna Maria, Nachname Muster')
  })

  it('reads another sheet and other letters anew, and where the data begin with the same columns', async () => {
    columns = () => json({ ...looked, sheets: ['Notizen', 'Meldungen'], letters: 'Western', headingsKnown: false, firstRow: 1 })
    const { page } = await open()
    await choose(page)
    await page.get('#sheet').setValue('1')
    await settle()
    expect(sent[1]!.choices).toMatchObject({ sheet: 1, columns: null, firstRow: 0, letters: 'Western' })
    await page.get('#letters').setValue('CentralEuropean')
    await settle()
    expect(sent[2]!.choices).toMatchObject({ letters: 'CentralEuropean', columns: null })
    expect(page.get<HTMLInputElement>('input[type="checkbox"]').element.checked).toBe(true)
    await page.get('input[type="checkbox"]').setValue(false)
    await settle()
    expect(sent[3]!.choices).toMatchObject({ firstRow: 0, columns: suggested })
  })

  it('asks for the race the event does not know', async () => {
    check = () => json({ ...checked, added: 1, skipped: 3, unknownRaces: [{ text: 'Zehner', rows: 2 }, { text: '', rows: 1 }] })
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    expect(page.findAll('.races label').map((l) => l.text())).toEqual(['„Zehner“ in der Datei bedeutet', 'Zeilen ohne Wettbewerb gehören zu'])
    expect(page.findAll('#race-0 option').map((o) => o.text())).toEqual(['Nicht übernehmen', '10 km', '5 km'])

    await page.get('#race-0').setValue('r1')
    await settle()
    await page.get('#race-1').setValue('r2')
    await settle()
    expect(sent.at(-1)!.choices.races).toEqual([{ text: 'Zehner', raceId: 'r1' }, { text: '', raceId: 'r2' }])
    expect(page.get<HTMLSelectElement>('#race-0').element.value).toBe('r1')
    await page.get('#race-0').setValue('')
    await settle()
    expect(sent.at(-1)!.choices.races).toEqual([{ text: '', raceId: 'r2' }])
  })

  it('stops at ten unknown races, because then the column is wrong', async () => {
    check = () => json({ ...checked, unknownRaces: Array.from({ length: 12 }, (_, i) => ({ text: `R${i}`, rows: 1 })) })
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    expect(page.findAll('.races select').length).toBe(10)
    expect(page.get('.races .note').text()).toContain('noch 2 weitere')
  })

  it('says for every row what is wrong and what becomes of it', async () => {
    const row = (line: number, outcome: string, ...problems: RowProblem[]) => ({ line, firstName: 'Anna', lastName: 'Muster', outcome, problems })
    const all = [
      row(2, 'Skipped', problem('LastName', 'Duplicate', 'Anna Muster', 1)),
      { line: 3, firstName: null, lastName: null, outcome: 'Skipped', problems: [problem('FullNameLastFirst', 'Missing')] },
      row(4, 'Added', problem('Birth', 'Missing')),
      row(5, 'Added', problem('Birth', 'Invalid', 'neu'), problem('Gender', 'Missing'), problem('Number', 'Duplicate', '48', 2)),
      row(6, 'Added', problem('Number', 'Duplicate', '48')),
      row(7, 'Added', problem('Birth', 'PossibleDuplicate', 'Anna Muster (1987)')),
      row(8, 'Added', problem('FullName', 'NameSplitGuessed', 'Anna Muster')),
      row(9, 'Present', problem('Number', 'Different', '7')),
      row(10, 'NumberAdded', problem('Number', 'Different', '8')),
      row(11, 'Added', problem('Agreed', 'Invalid', 'vielleicht')),
    ]
    check = () => json({ ...checked, added: 5, numbers: 1, present: 1, skipped: 2, notable: 900, rows: all })
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    expect(rows(page)).toEqual([
      ['2', 'Anna Muster', 'Steht schon in Zeile 1.', 'Wird nicht übernommen'],
      ['3', 'ohne Namen', 'Der Name fehlt.', 'Wird nicht übernommen'],
      ['4', 'Anna Muster', 'Der Jahrgang fehlt.', 'Wird ohne Altersklasse übernommen'],
      ['5', 'Anna Muster', '„neu“ ist kein Jahrgang und kein Geburtsdatum.Das Geschlecht fehlt.Die Startnummer 48 steht schon in Zeile 2.', 'Wird ohne Altersklasse und Startnummer übernommen'],
      ['6', 'Anna Muster', 'Die Startnummer 48 hat schon jemand anderes.', 'Wird ohne Startnummer übernommen'],
      ['7', 'Anna Muster', 'Vielleicht doppelt: Anna Muster (1987) gibt es schon.', 'Wird als neue Person übernommen'],
      ['8', 'Anna Muster', 'Vorname „Anna“, Nachname „Muster“: Stimmt das?', 'Wird so übernommen'],
      ['9', 'Anna Muster', 'In der Datei steht die Startnummer 7. Gemeldet ist eine andere, und die bleibt.', 'Bleibt, wie sie ist'],
      ['10', 'Anna Muster', 'In der Datei steht die Startnummer 8. Gemeldet ist eine andere, und die bleibt.', 'Bleibt, wie sie ist'],
      ['11', 'Anna Muster', '„vielleicht“ ist kein Ja und kein Nein zum Merken der Daten.', 'Wird ohne Zustimmung übernommen'],
    ])
    expect(page.text()).toContain('nur die ersten 10 Zeilen')
    expect(page.findAll('.counts li').map((li) => li.text())).toEqual([
      '5 werden übernommen', '1 bekommt ihre Startnummer aus der Datei', '1 ist schon gemeldet und bleibt, wie sie ist', '2 werden nicht übernommen', '900 solltest du dir ansehen',
    ])
  })

  // The server decides which problems there are (EntryImport.cs, ImportedRunner.cs). A missing sentence would show its key.
  it('has a sentence for every problem the server reports', () => {
    const texts = i18n.global.getLocaleMessage('de').import.problems as Record<string, Record<string, string>>
    expect(Object.fromEntries(Object.entries(texts).map(([field, kinds]) => [field, Object.keys(kinds)]))).toEqual({
      FirstName: ['Missing', 'Invalid'],
      LastName: ['Missing', 'Invalid', 'Duplicate'],
      FullName: ['Missing', 'Invalid', 'NameSplitGuessed'],
      Birth: ['Missing', 'Invalid', 'PossibleDuplicate'],
      Gender: ['Missing', 'Invalid'],
      Club: ['Invalid'],
      Town: ['Invalid'],
      Race: ['Missing', 'Unknown'],
      Number: ['Invalid', 'Duplicate', 'DuplicateStored', 'Different'],
      Agreed: ['Invalid'],
    })
    expect(fields.filter((field) => !(field in texts))).toEqual(['FullNameLastFirst'])
  })

  it.each([
    [{ added: 1, numbers: 5 }, '1 Meldung übernehmen'],
    [{ added: 0, numbers: 5 }, '5 Startnummern ergänzen'],
    [{ added: 0, numbers: 0, present: 4 }, null],
  ])('names what the button does for %j', async (counts, name) => {
    check = () => json({ ...checked, ...counts })
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    expect(buttons(page)).toEqual(name ? ['Zurück', name] : ['Zurück'])
    expect(page.text().includes('nichts zu übernehmen')).toBe(name === null)
  })

  it('goes back to the columns without losing a choice', async () => {
    const { page } = await open()
    await choose(page)
    await pick(page, 'Bedeutung der Spalte Lauf', '')
    await press(page, 'Weiter: prüfen')
    await press(page, 'Zurück')
    expect(meanings(page)).toEqual(['FirstName', 'LastName', 'Birth', ''])
    expect(focused()).toBe('H1')
  })

  it.each([
    [422, 'Empty', 'In falsch.pdf steht nichts.'],
    [422, 'Unreadable', 'ist beschädigt'],
    [422, 'Protected', 'mit einem Passwort geschützt'],
    [422, 'TooLarge', 'ist zu groß'],
    [422, 'OtherFormat', 'falsch.pdf ist keine Tabelle.'],
    [413, '', 'ist zu groß'],
    [500, '', 'Das hat nicht geklappt'],
  ])('says what is wrong with a file (%i %s) and keeps the open one', async (status, reason, expected) => {
    const { page } = await open()
    await choose(page)
    columns = () => json({ reason }, status)
    await choose(page, new File(['x'], 'falsch.pdf'))
    expect(alert(page)).toContain(expected)
    expect(page.get('.name').text()).toContain('herbst.csv')
    columns = () => json(looked)
    await choose(page, new File(['neu'], 'winter.csv'))
    expect(alert(page)).toBe(false)
    expect(page.get('.name').text()).toContain('winter.csv')
  })

  it('sends neither a huge file nor one that another program holds', async () => {
    const { page } = await open()
    await choose(page, Object.defineProperty(new File(['x'], 'film.mp4'), 'size', { value: 20_000_001 }))
    expect(alert(page)).toContain('film.mp4 ist zu groß')
    const held = new File(['x'], 'offen.xlsx')
    held.arrayBuffer = () => Promise.reject(new DOMException('', 'NotReadableError'))
    await choose(page, held)
    expect(alert(page)).toContain('offen.xlsx lässt sich nicht öffnen')
    expect(sent).toEqual([])
  })

  // A browser reports a choice only if the value of the field changes.
  it('empties the field, so that the same file can be chosen again after a correction', async () => {
    const { page } = await open()
    const cleared = vi.fn()
    Object.defineProperty(page.get('input[type="file"]').element, 'value', { set: cleared, get: () => 'herbst.csv', configurable: true })
    await choose(page)
    expect(cleared).toHaveBeenCalledWith('')
  })

  it('stays on the page if somebody else changed something meanwhile', async () => {
    const { page, router } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    store = () => json({ reason: 'ChangedMeanwhile' }, 409)
    await press(page, '3 Meldungen übernehmen')
    expect(alert(page)).toContain('Es ist nichts gespeichert')
    expect(router.currentRoute.value.path).toBe('/')
    store = () => json({ ...checked, importId: 'i1' })
    await press(page, '3 Meldungen übernehmen')
    expect(router.currentRoute.value.path).toBe('/events/e1/registrations')
  })

  it('stores once if somebody presses twice', async () => {
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    const button = page.findAll('button').find((b) => b.text() === '3 Meldungen übernehmen')!
    button.element.click()
    button.element.click()
    await settle()
    expect(sent.filter((s) => s.url === '').length).toBe(1)
  })

  it('shows the answer to the newest choice, not to the slowest', async () => {
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    await press(page, 'Zurück')
    let answer: (response: Response) => void = () => {}
    columns = () => new Promise((resolve) => (answer = resolve))
    await pick(page, 'Bedeutung der Spalte Name', '')
    const slow = answer
    columns = () => json({ ...looked, rows: 77 })
    await pick(page, 'Bedeutung der Spalte geb.', '')
    slow(json({ ...looked, rows: 11 }))
    await settle()
    expect(page.get('.name').text()).toContain('77 Zeilen')
    expect(meanings(page)[1]).toBe('LastName')
  })

  // The race is chosen then, so the server would take over more than the button says.
  it('stores nothing after a check that got lost, and checks again with a button', async () => {
    check = () => json({ ...checked, unknownRaces: [{ text: 'Zehner', rows: 20 }] })
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    check = () => json({}, 500)
    await page.get('#race-0').setValue('r1')
    await settle()
    const button = page.findAll<HTMLButtonElement>('button').find((b) => b.text() === '3 Meldungen übernehmen')!
    expect(button.element.disabled).toBe(true)

    check = () => json({ ...checked, added: 23 })
    await press(page, 'Noch einmal prüfen')
    expect(page.findAll('button').map((b) => b.text())).not.toContain('Noch einmal prüfen')
    await press(page, '23 Meldungen übernehmen')
    expect(sent.at(-1)!.url).toBe('')
  })

  it('remembers the rows that were left out for the list', async () => {
    const left = { line: 7, firstName: 'Kim', lastName: 'Probe', outcome: 'Skipped' as const, problems: [problem('Race', 'Missing')] }
    store = () => json({ ...checked, skipped: 1, notable: 1, importId: 'i1', rows: [left, { ...left, line: 8, outcome: 'Added' }] })
    const { page } = await open()
    await choose(page)
    await press(page, 'Weiter: prüfen')
    await press(page, '3 Meldungen übernehmen')
    expect(keptLeftOut('e1', 'Alex')).toMatchObject({ importId: 'i1', rows: [left] })
    expect(notice.value).toBe('Die Datei ist eingelesen: 3 übernommen, 1 nicht.')
  })

  it('goes on after the computer was locked, for the same person only', async () => {
    const first = await open()
    await choose(first.page)
    await pick(first.page, 'Bedeutung der Spalte Lauf', '')
    await press(first.page, 'Weiter: prüfen')
    first.page.unmount()

    sent = []
    const second = await open()
    await settle()
    expect(sent.map((s) => [s.url, s.text, (s.choices.columns as unknown[])[4]])).toEqual([['/columns', 'inhalt', null], ['/check', 'inhalt', null]])
    expect(second.page.get('.lead').text()).toContain('Schritt 2')
    second.page.unmount()

    sent = []
    user = 'Kim'
    await open()
    await settle()
    expect(sent).toEqual([])
    // Not for Alex again either: Kim has been here.
    user = 'Alex'
    await open()
    await settle()
    expect(sent).toEqual([])
  })

  it('forgets the file on "Abbrechen"', async () => {
    const { page } = await open()
    await choose(page)
    await page.findAll('a').find((a) => a.text() === 'Abbrechen')!.trigger('click')
    page.unmount()
    sent = []
    await open()
    await settle()
    expect(sent).toEqual([])
  })

  it('takes no file for a closed event or one without a race', async () => {
    stored.state = 'Closed'
    const closed = (await open()).page
    expect(closed.text()).toContain('abgeschlossen')
    expect(closed.find('input[type="file"]').exists()).toBe(false)
    stored = { ...structuredClone(autumn), races: [] }
    const empty = (await open()).page
    expect(empty.find('input[type="file"]').exists()).toBe(false)
    expect(empty.findAll('a').map((a) => a.attributes('href'))).toContain('/events/e1/prepare')
  })
})
