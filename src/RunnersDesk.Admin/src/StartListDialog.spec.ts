import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, useTemplateRef } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { provideEvent } from './events'
import type { Registration } from './registrations'
import StartListDialog from './StartListDialog.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const race = (id: string, name: string) => ({ id, name, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const autumn = { id: 'e1', name: 'Herbstlauf', day: '2027-10-09', location: null, state: 'Planned', ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' }, ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }], closedAt: null, isPractice: false, races: [race('r1', '10 km'), race('r2', '5 km')] }
const person = (raceId: string, number: number | null, birthYear: number | null, lastName: string | null = 'Muster') =>
  ({ raceId, number, birthYear, lastName }) as Registration
const people = [person('r1', null, 1987), person('r1', 2, 1990), person('r2', null, null), person('r2', null, null), person('r2', 5, null, null)]

/** Addresses of the PDFs somebody has asked for. */
let pdfs: URL[]
/** Names of the files the browser has saved. */
let saved: string[]

/** Opens the dialog with a race chosen at first. */
async function open(raceId = '') {
  const Frame = defineComponent({
    setup() {
      provideEvent(() => 'e1')
      const dialog = useTemplateRef<InstanceType<typeof StartListDialog>>('dialog')
      return () => [h(StartListDialog, { ref: 'dialog', registrations: people }), h('button', { id: 'open', onClick: () => dialog.value!.open(raceId) })]
    },
  })
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router] } })
  await flushPromises()
  await page.get('#open').trigger('click')
  return page
}
type Page = Awaited<ReturnType<typeof open>>

const box = (page: Page, text: string) => page.findAll('label').find((label) => label.text() === text)
/** Creates the PDF and returns what the server was asked for. */
async function create(page: Page) {
  await page.get('form').trigger('submit')
  await flushPromises()
  return Object.fromEntries(pdfs.at(-1)!.searchParams)
}

// Proves that every choice reaches the server and that the page names what is still missing on the list.
describe('StartListDialog', () => {
  beforeEach(() => {
    pdfs = []
    saved = []
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (!url.includes('.pdf')) return new Response(JSON.stringify(autumn))
      pdfs.push(new URL(url, 'http://server'))
      return new Response('%PDF')
    }))
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:pdf', revokeObjectURL: () => undefined }))
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
  })
  afterEach(() => void vi.restoreAllMocks())

  it('creates a list of all races to hang up', async () => {
    const page = await open()
    expect(await create(page)).toEqual({ use: 'Notice', shortNames: 'false', hideMinors: 'false', order: 'Name', language: 'de' })
    expect(pdfs[0]!.pathname).toBe('/api/events/e1/start-list.pdf')
    expect(saved).toEqual(['Herbstlauf, Startliste.pdf'])
  })

  it('takes over every choice', async () => {
    const page = await open('r2')
    expect(page.get<HTMLSelectElement>('#start-race').element.value).toBe('r2')
    await page.get('#start-order').setValue('Number')
    await box(page, 'Nachnamen kürzen: Anna M.')!.get('input').setValue(true)
    await box(page, 'Namen von Kindern und Jugendlichen ausblenden')!.get('input').setValue(true)
    expect(await create(page)).toEqual({ raceId: 'r2', use: 'Notice', shortNames: 'true', hideMinors: 'true', order: 'Number', language: 'de' })
    expect(saved).toEqual(['Herbstlauf, Startliste, 5 km.pdf'])
  })

  it('offers full names only for the desk', async () => {
    const page = await open('r1')
    expect(page.text()).not.toContain('nicht zum Aushängen')
    await page.get('#start-use').setValue('Handout')
    expect(page.find('input[type="checkbox"]').exists()).toBe(false)
    expect(page.text()).toContain('nicht zum Aushängen')
    expect((await create(page)).use).toBe('Handout')
    expect(saved).toEqual(['Herbstlauf, Startliste für die Ausgabe, 10 km.pdf'])
  })

  it.each([
    ['', '3 Personen haben noch keine Startnummer.'],
    ['r1', '1 Person hat noch keine Startnummer.'],
  ])('says how many have no start number (race "%s")', async (raceId, text) => {
    expect((await open(raceId)).get('.note').text()).toBe(text)
  })

  it('says of how many children nobody knows that they are some', async () => {
    const page = await open()
    await box(page, 'Namen von Kindern und Jugendlichen ausblenden')!.get('input').setValue(true)
    // The deleted person has no name that could be seen.
    expect(page.text()).toContain('Bei 2 Personen ist kein Jahrgang bekannt.')
    await page.get('#start-race').setValue('r1')
    expect(page.text()).not.toContain('kein Jahrgang bekannt')
  })
})
