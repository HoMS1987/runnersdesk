import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent, type EventView } from '../events'
import { i18n } from '../i18n'
import { keepTyped, type KnownPerson, type Registration } from '../registrations'
import { sessionKey } from '../session'
import NewRegistrationPage from './NewRegistrationPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const autumn: EventView = { id: 'e1', name: 'Herbstlauf', day: '2027-10-09', location: null, state: 'Planned', ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' }, ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }], closedAt: null, isPractice: false, races: [race('r1', '10 km'), race('r2', '5 km')] }
const anna: Registration = {
  id: 'a', raceId: 'r1', number: 48, firstName: 'Anna', lastName: 'Muster', gender: 'Female', birthYear: 1987, birthDate: '1987-10-03', club: 'SV Musterdorf', town: 'Musterdorf', ageClass: 'W40', hasTime: false, status: 'Regular', sameTime: false, deletesPerson: true, version: 1,
}
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

let stored: EventView
let list: Registration[]
/** People of earlier events who agreed to being suggested. */
let known: KnownPerson[]
/** Every request that changes something, as `METHOD address`, with its body. */
let sent: [string, unknown][]
let reply: () => Response
/** What the frame says after the page has gone. */
const notice = ref('')
/** Who is signed in. */
const user = ref('Alex')

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init && url.endsWith('/known-runners')) return json(known)
    if (!init) return json(url.endsWith('/registrations') ? list : stored)
    sent.push([`${init.method} ${url}`, JSON.parse(init.body as string)])
    return reply()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const Frame = defineComponent({ setup: () => (provideEvent(() => 'e1'), () => h(NewRegistrationPage)) })
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: { session: ref({ user: user.value }), notice, can: () => true } } } })
  await flushPromises()
  return { page, router }
}
type Page = Awaited<ReturnType<typeof open>>['page']

const field = (page: Page, id: string) => page.get<HTMLInputElement>(`#registration-${id}`)
const values = (page: Page) => ['race', 'first', 'last', 'birth', 'gender', 'club', 'town', 'number'].map((id) => field(page, id).element.value)
const focused = () => document.activeElement?.id
async function type(page: Page, texts: Record<string, string>) {
  for (const [id, text] of Object.entries(texts)) await field(page, id).setValue(text)
}
async function submit(page: Page) {
  await page.get('form').trigger('submit')
  await flushPromises()
}

// Proves that registrations can be typed one after the other, and that the page tells beforehand who is there already.
describe('NewRegistrationPage', () => {
  beforeEach(() => {
    stored = structuredClone(autumn)
    list = [structuredClone(anna)]
    known = []
    sent = []
    notice.value = ''
    user.value = 'Alex'
    keepTyped(null)
    reply = () => new Response(null, { status: 204 })
  })
  afterEach(() => {
    i18n.global.locale.value = 'de'
  })

  // The computer was locked in the middle of a sheet of paper.
  it('goes on with a half-typed registration, but not for somebody else', async () => {
    const first = await open()
    await type(first.page, { race: 'r2', first: 'Kim', last: 'Probe' })
    first.page.unmount()

    const second = await open()
    expect(values(second.page).slice(0, 3)).toEqual(['r2', 'Kim', 'Probe'])
    second.page.unmount()

    user.value = 'Robin'
    const third = await open()
    expect(values(third.page).slice(0, 3)).toEqual(['', '', ''])
  })

  it('forgets a registration that is stored', async () => {
    const first = await open()
    await type(first.page, { race: 'r2', first: 'Kim', last: 'Probe' })
    await first.page.findAll('button').find((one) => one.text() === 'Speichern und fertig')!.trigger('click')
    await flushPromises()
    first.page.unmount()
    expect(values((await open()).page)[1]).toBe('')
  })

  it('stores a registration and goes on with the next one in the same race', async () => {
    const { page } = await open()
    expect(focused()).toBe('registration-race')
    await type(page, { race: 'r2', first: 'Kim', last: 'Probe', birth: '1990', gender: 'NonBinary', club: 'TV Beispiel', town: 'Beispielstadt', number: ' 7 ' })
    await submit(page)

    expect(sent).toEqual([['POST /api/events/e1/registrations', { raceId: 'r2', firstName: 'Kim', lastName: 'Probe', birth: '1990', gender: 'NonBinary', club: 'TV Beispiel', town: 'Beispielstadt', number: 7, version: 0, agreed: false }]])
    expect(page.get('.stored').text()).toBe('Kim Probe ist für 5 km gemeldet.')
    expect(values(page)).toEqual(['r2', '', '', '', '', '', '', ''])
    expect(focused()).toBe('registration-first')
    // Nothing is marked as missing in the empty fields.
    expect(page.findAll('[aria-invalid="true"]')).toEqual([])
  })

  it('returns to the list after the last one', async () => {
    const { page, router } = await open()
    await type(page, { race: 'r1', first: 'Kim', last: 'Probe' })
    await page.findAll('form button').find((b) => b.text() === 'Speichern und fertig')!.trigger('click')
    await flushPromises()
    expect(sent).toHaveLength(1)
    expect(router.currentRoute.value.path).toBe('/events/e1/registrations')
    expect(notice.value).toBe('Kim Probe ist für 10 km gemeldet.')
  })

  it('chooses the only race and starts with the name', async () => {
    stored.races = [race('r2', '5 km')]
    const { page } = await open()
    expect(field(page, 'race').element.value).toBe('r2')
    expect(focused()).toBe('registration-first')
  })

  it.each<[Record<string, string>, string, string]>([
    [{ first: 'Kim', last: 'Probe' }, 'race', 'Bitte einen Wettbewerb wählen.'],
    [{ race: 'r1', first: ' ', last: 'Probe' }, 'first', 'Bitte den Vornamen eintragen.'],
    [{ race: 'r1', first: 'Kim' }, 'last', 'Bitte den Nachnamen eintragen.'],
    [{ race: 'r1', first: 'Kim', last: 'Probe', number: '4a' }, 'number', 'Bitte eine Zahl von 1 bis 999999 eintragen oder das Feld leeren.'],
    [{ race: 'r1', first: 'Kim', last: 'Probe', number: '0' }, 'number', 'Bitte eine Zahl von 1 bis 999999 eintragen oder das Feld leeren.'],
  ])('does not send %j', async (texts, wrong, hint) => {
    const { page } = await open()
    await type(page, texts)
    await submit(page)
    expect(sent).toEqual([])
    expect(focused()).toBe(`registration-${wrong}`)
    expect(page.findAll('[aria-invalid="true"]').map((f) => f.attributes('id'))).toEqual([`registration-${wrong}`])
    expect(page.get(`#registration-${wrong}-hint`).text()).toBe(hint)
  })

  it('suggests somebody who is in another race and fills in the rest', async () => {
    const { page } = await open()
    await type(page, { race: 'r2', first: 'an' })
    expect(page.find('.known').exists()).toBe(false)
    await type(page, { last: 'mu' })
    expect(page.get('.known').text()).toContain('Anna Muster, 1987, SV Musterdorf gemeldet für 10 km')

    await page.get('.known button').trigger('click')
    await flushPromises()
    expect(values(page)).toEqual(['r2', 'Anna', 'Muster', '03.10.1987', 'Female', 'SV Musterdorf', 'Musterdorf', ''])
    expect(page.find('.known').exists()).toBe(false)
    expect(focused()).toBe('registration-number')
  })

  it('names somebody who is in the race already, without offering to take them', async () => {
    const { page } = await open()
    await type(page, { race: 'r1', first: 'Anna', last: 'Muster' })
    expect(page.get('.known').text()).toContain('gemeldet für 10 km')
    expect(page.find('.known button').exists()).toBe(false)
  })

  it('shows one person once, also with several races', async () => {
    list = [anna, { ...anna, id: 'b', raceId: 'r2' }, { ...anna, id: 'c', birthYear: 1957, birthDate: null }]
    const { page } = await open()
    await type(page, { first: 'Anna', last: 'M' })
    expect(page.findAll('.person').map((p) => p.get('span').text())).toEqual(['Anna Muster, 1987, SV Musterdorf gemeldet für 10 km, 5 km', 'Anna Muster, 1957, SV Musterdorf gemeldet für 10 km'])
  })

  it('suggests people of earlier events who agreed, and fills in everything', async () => {
    const jan = { id: 'j', firstName: 'Jan', lastName: 'Muster', gender: 'Male', birthYear: 1970, birthDate: null, club: null, town: 'Altdorf' } as const
    known = [jan, { ...jan, id: 'k', firstName: 'Kim' }]
    const { page } = await open()
    await type(page, { race: 'r2', first: 'Ja', last: 'mus' })

    const suggested = page.findAll('.known')
    expect(suggested).toHaveLength(1)
    expect(suggested[0].text()).toContain('Aus eurer Läuferdatei')
    expect(suggested[0].findAll('.person').map((one) => one.get('span').text())).toEqual(['Jan Muster, 1970, Altdorf'])
    await suggested[0].get('button').trigger('click')
    await flushPromises()
    expect(values(page)).toEqual(['r2', 'Jan', 'Muster', '1970', 'Male', '', 'Altdorf', ''])
    expect(field(page, 'agreed').element.checked).toBe(true)
    expect(page.find('.known').exists()).toBe(false)
  })

  it('shows at most four people, those of this event first', async () => {
    const jan = { id: 'j', firstName: 'Anna', lastName: 'Musterfrau', gender: null, birthYear: 1970, birthDate: null, club: null, town: null }
    known = [1, 2, 3, 4, 5].map((n) => ({ ...jan, id: `k${n}`, birthYear: 1970 + n }))
    const { page } = await open()
    await type(page, { race: 'r2', first: 'Anna', last: 'Muster' })
    expect(page.findAll('.person').map((one) => one.get('span').text().split(',')[1])).toEqual([' 1987', ' 1971', ' 1972', ' 1973'])
  })

  it('sends the consent only if somebody ticks the box, and for one person only', async () => {
    const { page } = await open()
    await type(page, { race: 'r2', first: 'Kim', last: 'Probe' })
    expect(field(page, 'agreed').element.checked).toBe(false)
    await field(page, 'agreed').setValue(true)
    await submit(page)
    await type(page, { first: 'Ole', last: 'Test' })
    await submit(page)
    expect(sent.map(([, body]) => (body as { agreed: boolean }).agreed)).toEqual([true, false])
  })

  it('writes a date in a form the server reads in English as well', async () => {
    i18n.global.locale.value = 'en'
    const { page } = await open()
    await type(page, { race: 'r2', first: 'Anna', last: 'Muster' })
    await page.get('.known button').trigger('click')
    expect(field(page, 'birth').element.value).toBe('1987-10-03')
  })

  it('says why the server refused and keeps everything', async () => {
    const { page } = await open()
    await type(page, { race: 'r1', first: 'Anna', last: 'Muster', birth: '1987' })
    reply = () => json({ reason: 'AlreadyEntered' }, 409)
    await submit(page)
    expect(page.get('form [role="alert"]').text()).toContain('Diese Person ist für diesen Wettbewerb schon gemeldet.')
    expect(values(page).slice(0, 4)).toEqual(['r1', 'Anna', 'Muster', '1987'])
  })

  // Given out at another computer after this page was loaded.
  it('names the owner of a start number after the server refused it', async () => {
    const { page } = await open()
    await type(page, { race: 'r1', first: 'Kim', last: 'Probe', number: '9' })
    reply = () => json({ reason: 'NumberTaken' }, 409)
    list = [{ ...anna, number: 9 }]
    await submit(page)
    expect(page.get('#registration-number-hint').text()).toBe('Die 9 hat schon Anna Muster.')
  })

  it('says that something could not be stored and sends it again', async () => {
    const { page } = await open()
    await type(page, { race: 'r1', first: 'Kim', last: 'Probe' })
    reply = () => new Response(null, { status: 500 })
    await submit(page)
    expect(page.get('form [role="alert"]').text()).toBe('Das konnte nicht gespeichert werden. Bitte versuche es noch einmal.')
    reply = () => new Response(null, { status: 204 })
    await submit(page)
    expect(sent).toHaveLength(2)
    expect(page.get('.stored').text()).toBe('Kim Probe ist für 10 km gemeldet.')
  })

  it('tells what is missing for an age class', async () => {
    const { page } = await open()
    const hint = () => page.get('.form-actions').text().includes('keine Altersklasse')
    expect(hint()).toBe(false)
    await type(page, { first: 'Kim', last: 'Probe' })
    expect(hint()).toBe(true)
    await type(page, { birth: '1990' })
    expect(hint()).toBe(true)
    await type(page, { gender: 'Female' })
    expect(hint()).toBe(false)
  })

  it('offers no fields in a closed event', async () => {
    stored.state = 'Closed'
    const { page } = await open()
    expect(page.find('form').exists()).toBe(false)
    expect(page.get('.note').text()).toContain('abgeschlossen')
  })
})
