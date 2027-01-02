import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { type Component, defineComponent, h, ref, useTemplateRef } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent } from './events'
import RegistrationExcelDialog from './RegistrationExcelDialog.vue'
import ResultExcelDialog from './ResultExcelDialog.vue'
import RunnerExcelDialog from './RunnerExcelDialog.vue'
import { sessionKey } from './session'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const autumn = { id: 'e1', name: 'Herbstlauf', day: '2027-10-09', location: null, state: 'Planned', ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' }, ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }], closedAt: null, isPractice: false, races: [race('r1', '10 km'), race('r2', '5 km')] }

/** Addresses of the files somebody has asked for. */
let asked: URL[]
/** Names of the files the browser has saved. */
let saved: string[]
/** What the club leaves out of its lists; null if the server cannot say. */
let hidden: string[] | null
/** The answer for a file. */
let reply: () => Response
const notice = ref('')

/** Opens the dialog. After a file was created it is closed. */
async function openAgain(page: ReturnType<typeof mount>) {
  await page.get('#open').trigger('click')
  await flushPromises()
}

/** Shows a dialog and opens it. */
async function open(dialog: Component, props: Record<string, unknown> = {}, ...args: unknown[]) {
  const Frame = defineComponent({
    setup() {
      provideEvent(() => 'e1')
      const shown = useTemplateRef<{ open: (...args: unknown[]) => unknown }>('dialog')
      return () => [h(dialog, { ref: 'dialog', ...props }), h('button', { id: 'open', onClick: () => shown.value!.open(...args) })]
    },
  })
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const session = { session: ref({ club: 'SV Musterdorf' }), notice, can: () => true }
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  await openAgain(page)
  return page
}
type Page = Awaited<ReturnType<typeof open>>

/** Creates the file and returns what the server was asked for. */
async function create(page: Page) {
  await page.get('form').trigger('submit')
  await flushPromises()
  return Object.fromEntries(asked.at(-1)!.searchParams)
}
const headings = (page: Page) => page.findAll('th').map((one) => one.text())
const box = (page: Page, text: string) => page.findAll('label').find((label) => label.text() === text)?.get('input')
const minors = 'Namen von Kindern und Jugendlichen ausblenden'
const town = 'Wohnort zeigen, wenn jemand keinen Verein hat'

// Proves that every choice reaches the server, that the preview has the columns of the file, and that a problem is named.
describe('Excel dialogs', () => {
  beforeEach(() => {
    asked = []
    saved = []
    hidden = []
    reply = () => new Response('PK')
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (url === '/api/club/list-columns') return new Response(JSON.stringify({ hidden }), { status: hidden ? 200 : 500 })
      if (!url.includes('.xlsx')) return new Response(JSON.stringify(autumn))
      asked.push(new URL(url, 'http://server'))
      return reply()
    }))
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:file', revokeObjectURL: () => undefined }))
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
  })
  afterEach(() => void vi.restoreAllMocks())

  it('gives out the registrations of all races or of one', async () => {
    const page = await open(RegistrationExcelDialog, {}, '')
    expect(await create(page)).toEqual({ language: 'de' })
    expect(asked[0]!.pathname).toBe('/api/events/e1/registrations.xlsx')
    expect(notice.value).toBe('„Herbstlauf, Meldeliste.xlsx“ ist erstellt und liegt bei den Downloads.')
    expect(page.find('dialog[open]').exists()).toBe(false)

    const one = await open(RegistrationExcelDialog, {}, 'r2')
    expect(await create(one)).toEqual({ language: 'de', raceId: 'r2' })
    expect(saved).toEqual(['Herbstlauf, Meldeliste.xlsx', 'Herbstlauf, Meldeliste, 5 km.xlsx'])
  })

  it('says what went wrong and keeps the dialog open', async () => {
    const page = await open(RegistrationExcelDialog, {}, 'r2')
    reply = () => new Response('{}', { status: 409 })
    await create(page)
    expect(page.get('[role="alert"]').text()).toBe('Dafür ist noch niemand gemeldet.')
    reply = () => new Response('{}', { status: 500 })
    await create(page)
    expect(page.get('[role="alert"]').text()).toBe('Die Excel-Datei konnte nicht erstellt werden. Bitte versuche es noch einmal.')
    expect(saved).toEqual([])
    reply = () => new Response('PK')
    await create(page)
    expect(page.find('[role="alert"]').exists()).toBe(false)
  })

  it('gives out the results as chosen', async () => {
    const page = await open(ResultExcelDialog, { raceId: 'r2' })
    expect(headings(page)).toEqual(['Platz', 'Startnummer', 'Name', 'Jahrgang', 'Verein/Ort', 'AK', 'Platz AK', 'Platz m/w', 'Zeit'])
    expect(await create(page)).toEqual({ names: 'Full', hideMinors: 'false', town: 'true', language: 'de' })
    expect(asked[0]!.pathname).toBe('/api/events/e1/results.xlsx')

    await openAgain(page)
    await page.get('#result-excel-race').setValue(true)
    await page.get('#result-excel-names').setValue('Shortened')
    expect(page.text()).not.toContain('Ist kein Jahrgang bekannt')
    await box(page, minors)!.setValue(true)
    expect(page.text()).toContain('Ist kein Jahrgang bekannt')
    await box(page, town)!.setValue(false)
    expect(headings(page)).toContain('Verein')
    expect(page.findAll('tbody tr')[1]!.text()).toContain('Anna M.')
    expect(await create(page)).toEqual({ names: 'Shortened', hideMinors: 'true', town: 'false', language: 'de', raceId: 'r2' })
    expect(saved).toEqual(['Herbstlauf, Ergebnisliste.xlsx', 'Herbstlauf, Ergebnisliste 5 km.xlsx'])
  })

  it('leaves out the columns of the last result list', async () => {
    hidden = ['Number', 'Club', 'AgeClassPlace']
    const page = await open(ResultExcelDialog, { raceId: 'r1' })
    expect(headings(page)).toEqual(['Platz', 'Name', 'Jahrgang', 'AK', 'Platz m/w', 'Zeit'])
    expect(box(page, town)).toBeUndefined()
    expect((await create(page)).hide).toBe('Number,Club,AgeClassPlace')

    await openAgain(page)
    await page.get('#result-excel-names').setValue('None')
    expect(headings(page)).toEqual(['Platz', 'Startnummer', 'AK', 'Platz m/w', 'Zeit'])
    expect(box(page, minors)).toBeUndefined()
  })

  it('takes all columns if the server cannot say which are left out', async () => {
    hidden = null
    const page = await open(ResultExcelDialog, { raceId: 'r1' })
    expect(headings(page)).toHaveLength(9)
    expect(await create(page)).not.toHaveProperty('hide')
  })

  it('gives out only the runners who agreed, or everybody', async () => {
    const page = await open(RunnerExcelDialog, { all: 412, agreed: 268 })
    expect(await create(page)).toEqual({ agreedOnly: 'true', language: 'de' })
    expect(asked[0]!.pathname).toBe('/api/runners/list.xlsx')
    await openAgain(page)
    await page.get('#excel-who').setValue(false)
    expect(await create(page)).toEqual({ agreedOnly: 'false', language: 'de' })
    expect(saved).toEqual(['SV Musterdorf, Läufer.xlsx', 'SV Musterdorf, Läufer.xlsx'])
  })
})
