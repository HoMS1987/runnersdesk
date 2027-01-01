import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { CertificateDesign, CertificateField, CertificateTemplate } from '../certificates'
import { sessionKey } from '../session'
import CertificateDesignPage from './CertificateDesignPage.vue'

enableAutoUnmount(afterEach)

const { storeBackground } = vi.hoisted(() => ({ storeBackground: vi.fn() }))
vi.mock('../background', async () => {
  const { ref } = await import('vue')
  return { storeBackground, useBackground: () => ({ picture: ref('blob:1'), failed: ref(false) }) }
})
// Every letter is half as wide as high.
vi.mock('../certificateFonts', () => ({ loadFonts: () => Promise.resolve(), familyOf: (font: string) => font, widthOf: (text: string) => text.length * 0.5 }))

// Test data only; no real club or runner data.
const field = (text: string, top: number, more: Partial<CertificateField> = {}): CertificateField => ({
  text, left: 25, top, width: 160, size: 20, font: 'Sans', bold: false, color: '#12151C', alignment: 'Center', lineAbove: false, ...more,
})
const samples = {
  ordinary: { name: 'Anna Muster', place: '2.', time: '45:12' },
  longest: { name: 'Maximiliane-Charlotte von Musterhausen-Beispiel', place: '112.', time: '1:12:45' },
}

/** What the server has stored. */
let stored: CertificateDesign
/** Every change, with its body. */
let sent: [string, unknown][]
/** The status of a change; the server only changes something below 400. */
let status: number
/** What a change has to wait for. */
let held: Promise<void>
let loadStatus: number
/** Addresses of the samples somebody has asked for. */
let pdfs: string[]
let logo: string | null

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    const path = url.replace('/api/certificate-designs/', '')
    if (!init) {
      if (path.startsWith('samples')) return new Response(JSON.stringify(samples))
      if (path.includes('.pdf')) {
        pdfs.push(path)
        return new Response('%PDF', { status })
      }
      return new Response(JSON.stringify(stored), { status: loadStatus })
    }
    const body = init.body ? JSON.parse(init.body as string) : undefined
    sent.push([`${init.method} ${path}`, body])
    await held
    if (status < 400 && path === 'd1') {
      stored.name = body.name
      Object.assign(stored.template, { fields: body.fields, logo: body.logo })
    }
    if (status < 400 && path === 'd1/page') Object.assign(stored.template, { pageWidth: body.width, pageHeight: body.height })
    if (status < 400 && path === 'd1/background') stored.background = 'None'
    return new Response(null, { status: status < 400 ? 204 : status })
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/settings/certificates/:design?', component: { render: () => null } }] })
  await router.push('/settings/certificates/d1')
  const page = mount(CertificateDesignPage, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: { session: ref({ logo }) } } } })
  await flushPromises()
  // 2 pixels for each millimetre.
  const sheet = page.find('svg.editable')
  if (sheet.exists()) Object.assign(sheet.element, { getBoundingClientRect: () => ({ width: 420 }), setPointerCapture: () => {} })
  return page
}
type Page = Awaited<ReturnType<typeof open>>
/** Names of all parts of the certificate. */
const parts = (page: Page) => page.findAll('svg [role="button"]').map((one) => one.attributes('aria-label'))
const part = (page: Page, name: string) => page.findAll('svg [role="button"]').find((one) => one.attributes('aria-label') === name)!
const chosen = (page: Page) => page.findAll('svg [aria-pressed="true"]').map((one) => one.attributes('aria-label'))
/** The template as it was sent last. */
const last = () => sent.at(-1)![1] as CertificateTemplate & { name: string }
const button = (page: Page, name: string) => page.findAll('button').find((one) => one.text() === name)!
async function click(page: Page, name: string) {
  await button(page, name).trigger('click')
  await flushPromises()
}
async function choose(page: Page, name: string) {
  await part(page, name).trigger('focus')
}
async function drag(page: Page, name: string, x: number, y: number) {
  await part(page, name).trigger('pointerdown', { button: 0, clientX: 100, clientY: 100 })
  await page.get('svg.editable').trigger('pointermove', { clientX: 100 + x / 2, clientY: 100 + y / 2 })
  await page.get('svg.editable').trigger('pointermove', { clientX: 100 + x, clientY: 100 + y })
}
async function drop(page: Page) {
  await page.get('svg.editable').trigger('pointerup')
  await flushPromises()
}
const text = (page: Page) => page.get<HTMLInputElement>('#field-text')
const number = (page: Page, label: string) => {
  const id = page.findAll('label').find((one) => one.text() === label)!.attributes('for')
  return page.get<HTMLInputElement>(`[id="${id}"]`)
}

// Proves that what somebody sees is what is stored, that every change can be taken back, and that nothing unprintable is ever sent.
describe('CertificateDesignPage', () => {
  beforeEach(() => {
    stored = {
      id: 'd1',
      name: 'Herbstlauf',
      background: 'None',
      backgroundId: null,
      template: { fields: [field('URKUNDE', 50), field('{name}', 100, { size: 34, width: 100 }), field('{place} Platz', 150)], logo: null, pageWidth: 210, pageHeight: 297 },
    }
    sent = []
    status = 200
    held = Promise.resolve()
    loadStatus = 200
    pdfs = []
    logo = 'l1'
    storeBackground.mockReset().mockResolvedValue(null)
    URL.createObjectURL = vi.fn(() => 'blob:2')
    URL.revokeObjectURL = vi.fn()
    HTMLAnchorElement.prototype.click = vi.fn()
  })

  it('shows the certificate of an invented person, with smaller letters for a long name', async () => {
    const page = await open()
    expect(page.get('h1').text()).toBe('Vorlage „Herbstlauf“')
    expect(parts(page)).toEqual(['URKUNDE', 'Anna Muster', '2. Platz'])
    const size = (name: string) => parseFloat(part(page, name).get<SVGTextElement>('text').element.style.fontSize)
    expect(size('Anna Muster')).toBeCloseTo((34 * 25.4) / 72)
    await page.get('.stage input[type="checkbox"]').setValue(true)
    expect(size(samples.longest.name)).toBeCloseTo(100 / (samples.longest.name.length * 0.5))
    expect(size('112. Platz')).toBeCloseTo((20 * 25.4) / 72)
    expect(sent).toEqual([])
  })

  it('moves a field with the pointer as one step, and it jumps to the middle', async () => {
    const page = await open()
    await drag(page, 'URKUNDE', 40, 60)
    expect(chosen(page)).toEqual(['URKUNDE'])
    await drop(page)
    expect(last().fields[0]).toMatchObject({ left: 45, top: 80 })
    expect(last().fields[1]).toMatchObject({ left: 25, top: 100 })
    expect(stored.name).toBe('Herbstlauf')

    await drag(page, 'URKUNDE', -38, 0)
    expect(page.find('.guide').exists()).toBe(true)
    await drop(page)
    expect(page.find('.guide').exists()).toBe(false)
    expect(last().fields[0]).toMatchObject({ left: 25, top: 80 })

    await click(page, 'Rückgängig')
    expect(last().fields[0]).toMatchObject({ left: 45, top: 80 })
    await click(page, 'Rückgängig')
    expect(last().fields[0]).toMatchObject({ left: 25, top: 50 })
    expect(button(page, 'Rückgängig').attributes('disabled')).toBeDefined()
  })

  it('changes nothing with a click, and does not follow the pointer after letting go', async () => {
    const page = await open()
    await drag(page, 'Anna Muster', 0, 0)
    await drop(page)
    await page.get('svg.editable').trigger('pointermove', { clientX: 300, clientY: 300 })
    await flushPromises()
    expect(sent).toEqual([])
    expect(text(page).element.value).toBe('[Name]')
    // The right button opens a menu.
    await part(page, 'URKUNDE').trigger('pointerdown', { button: 2, clientX: 0, clientY: 0 })
    await page.get('svg.editable').trigger('pointermove', { clientX: 300, clientY: 300 })
    expect(chosen(page)).toEqual(['Anna Muster'])
  })

  it('works with the keyboard', async () => {
    const page = await open()
    await choose(page, 'Anna Muster')
    await part(page, 'Anna Muster').trigger('keydown', { key: 'ArrowRight' })
    await part(page, 'Anna Muster').trigger('keydown', { key: 'ArrowRight' })
    await part(page, 'Anna Muster').trigger('keydown', { key: 'ArrowUp' })
    await flushPromises()
    expect(last().fields[1]).toMatchObject({ left: 27, top: 99 })
    await part(page, 'Anna Muster').trigger('keydown', { key: 'Delete' })
    await flushPromises()
    expect(last().fields.map((one) => one.text)).toEqual(['URKUNDE', '{place} Platz'])
    expect(document.activeElement?.className).toBe('sheet')
    expect(page.text()).toContain('Wähle ein Feld auf der Urkunde')
    await click(page, 'Rückgängig')
    expect(parts(page)).toEqual(['URKUNDE', 'Anna Muster', '2. Platz'])
    // Three times an arrow is one step.
    await click(page, 'Rückgängig')
    expect(last().fields[1]).toMatchObject({ left: 25, top: 100 })
  })

  it('takes one step per visit of a field, and the keyboard is not caught by the middle', async () => {
    const page = await open()
    // It stands in the middle already, and a pointer would jump back there.
    await choose(page, 'URKUNDE')
    await part(page, 'URKUNDE').trigger('keydown', { key: 'ArrowRight' })
    await flushPromises()
    expect(last().fields[0]).toMatchObject({ left: 26 })
    await choose(page, 'Anna Muster')
    await choose(page, 'URKUNDE')
    await part(page, 'URKUNDE').trigger('keydown', { key: 'ArrowRight' })
    await flushPromises()
    await click(page, 'Rückgängig')
    expect(last().fields[0]).toMatchObject({ left: 26 })
  })

  it('follows the typing, but never sends a detail it does not know', async () => {
    const page = await open()
    await choose(page, '2. Platz')
    expect(text(page).element.value).toBe('[Platz] Platz')
    await text(page).setValue('Platz [Pla')
    await flushPromises()
    await text(page).setValue('Platz [Plaz]')
    await flushPromises()
    expect(page.get('#field-text-hint').text()).toContain('RunnersDesk kennt [Plaz] nicht.')
    expect(last().fields[2]!.text).toBe('Platz [Pla')
    await text(page).setValue('Platz [platz]')
    await flushPromises()
    expect(last().fields[2]!.text).toBe('Platz {place}')
    // The cursor must not jump because the text is written in another way.
    expect(text(page).element.value).toBe('Platz [platz]')
    await page.get('#field-value').setValue('time')
    await flushPromises()
    expect(text(page).element.value).toBe('Platz [platz] [Zeit]')
    expect(last().fields[2]!.text).toBe('Platz {place} {time}')
    expect(page.get<HTMLSelectElement>('#field-value').element.value).toBe('')

    await click(page, 'Rückgängig')
    expect(text(page).element.value).toBe('[Platz] Platz')
    // An unfinished text belongs to its field only.
    await text(page).setValue('[Unfertig]')
    await choose(page, 'Anna Muster')
    expect(text(page).element.value).toBe('[Name]')
    expect(page.find('.invalid').exists()).toBe(false)
  })

  it('changes how a field looks', async () => {
    const page = await open()
    await choose(page, 'Anna Muster')
    await number(page, 'Größe').setValue('40')
    await number(page, 'Von links (mm)').setValue('30')
    await number(page, 'Von oben (mm)').setValue('90.5')
    await number(page, 'Breite (mm)').setValue('120')
    await page.get('#field-font').setValue('Serif')
    await page.get('#field-alignment').setValue('Right')
    await page.get('#field-color').setValue('#1e6b3a')
    const [bold, line] = page.findAll<HTMLInputElement>('.chosen input[type="checkbox"]')
    await bold!.setValue(true)
    await line!.setValue(true)
    await flushPromises()
    expect(last().fields[1]).toEqual({ text: '{name}', left: 30, top: 90.5, width: 120, size: 40, font: 'Serif', bold: true, color: '#1E6B3A', alignment: 'Right', lineAbove: true })
    expect(part(page, 'Anna Muster').find('line').exists()).toBe(true)
    // Nobody can print that.
    const before = sent.length
    await number(page, 'Größe').setValue('2')
    await flushPromises()
    expect(sent).toHaveLength(before)
  })

  it('adds fields and the logo, chooses them and removes them again', async () => {
    const page = await open()
    await page.get('#add-field').setValue('time')
    await flushPromises()
    expect(last().fields[3]!.text).toBe('{race} in {time}')
    expect(text(page).element.value).toBe('[Wettbewerb] in [Zeit]')
    await page.get('#add-field').setValue('logo')
    await flushPromises()
    expect(last().logo).not.toBeNull()
    expect(chosen(page)).toEqual(['Logo'])
    expect(page.get('#add-field').find('option[value="logo"]').exists()).toBe(false)
    await number(page, 'Höhe (mm)').setValue('50')
    await drag(page, 'Logo', 40, 20)
    await drop(page)
    expect(last().logo).toMatchObject({ height: 50 })
    await click(page, 'Entfernen')
    expect(last().logo).toBeNull()
    expect(last().fields).toHaveLength(4)
    await click(page, 'Rückgängig')
    expect(last().logo).toMatchObject({ height: 50 })
  })

  it('says what happens to the logo of a club without one', async () => {
    logo = null
    stored.template.logo = { left: 75, top: 20, width: 60, height: 32 }
    const page = await open()
    await choose(page, 'Logo')
    expect(page.text()).toContain('Euer Verein hat noch kein Logo.')
    expect(part(page, 'Logo').find('image').exists()).toBe(false)
  })

  it('chooses nothing any more if undoing takes the chosen field away', async () => {
    const page = await open()
    await page.get('#add-field').setValue('text')
    await click(page, 'Rückgängig')
    expect(chosen(page)).toEqual([])
    expect(page.find('#field-text').exists()).toBe(false)

    // Another field that comes back to the same place later is not chosen by itself.
    await choose(page, '2. Platz')
    await click(page, 'Entfernen')
    await page.get('#add-field').setValue('text')
    await click(page, 'Rückgängig')
    await click(page, 'Rückgängig')
    expect(parts(page)).toContain('2. Platz')
    expect(chosen(page)).toEqual([])
  })

  it('takes back at most 30 steps', async () => {
    const page = await open()
    for (let i = 0; i < 32; i++) await page.get('#add-field').setValue('text')
    for (let i = 0; i < 30; i++) await click(page, 'Rückgängig')
    expect(button(page, 'Rückgängig').attributes('disabled')).toBeDefined()
    expect(last().fields).toHaveLength(5)
  })

  it('sends only the latest state after a slow answer', async () => {
    let finish = () => {}
    held = new Promise((done) => (finish = done))
    const page = await open()
    await choose(page, 'URKUNDE')
    for (const word of ['A', 'AB', 'ABC']) await text(page).setValue(word)
    await flushPromises()
    expect(sent).toHaveLength(1)
    finish()
    await flushPromises()
    expect(sent.map(([, body]) => (body as CertificateTemplate).fields[0]!.text)).toEqual(['A', 'ABC'])
  })

  it('says so until the last change is stored', async () => {
    const page = await open()
    status = 500
    await choose(page, 'URKUNDE')
    await text(page).setValue('DANKE')
    await flushPromises()
    expect(page.get('[role="alert"]').text()).toBe('Die letzte Änderung ist noch nicht gespeichert.')
    expect(parts(page)[0]).toBe('DANKE')
    status = 200
    await click(page, 'Noch einmal versuchen')
    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(stored.template.fields[0]!.text).toBe('DANKE')
  })

  it('says so if the design is gone or cannot be loaded', async () => {
    loadStatus = 404
    expect((await open()).get('[role="alert"]').text()).toBe('Diese Vorlage gibt es nicht mehr.')
    loadStatus = 500
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Urkunden konnten nicht geladen werden.')
    loadStatus = 200
    await click(page, 'Noch einmal versuchen')
    expect(parts(page)).toHaveLength(3)
  })

  it('changes the name, but never to an empty one', async () => {
    const page = await open()
    const name = page.get<HTMLInputElement>('#design-name')
    await name.setValue(' Osterlauf ')
    await flushPromises()
    expect(last().name).toBe('Osterlauf')
    expect(page.get('h1').text()).toBe('Vorlage „Osterlauf“')
    await name.setValue(' ')
    await flushPromises()
    expect(sent).toHaveLength(1)
    expect(name.element.value).toBe('Osterlauf')
  })

  it('takes another size of the page, and forgets the steps before it', async () => {
    const page = await open()
    await page.get('#add-field').setValue('text')
    await page.get('#design-format').setValue('A5Portrait')
    await flushPromises()
    expect(sent.at(-1)).toEqual(['PUT d1/page', { width: 148, height: 210 }])
    expect(page.get('svg.editable').attributes('viewBox')).toBe('0 0 148 210')
    expect(button(page, 'Rückgängig').attributes('disabled')).toBeDefined()
    await page.get('#design-format').setValue('Own')
    expect(sent).toHaveLength(2)
    await number(page, 'Höhe (mm)').setValue('100')
    await click(page, 'Übernehmen')
    expect(sent.at(-1)).toEqual(['PUT d1/page', { width: 148, height: 100 }])
  })

  it('changes the background only after everything else is stored', async () => {
    let finish = () => {}
    held = new Promise((done) => (finish = done))
    storeBackground.mockImplementation(async () => {
      Object.assign(stored, { background: 'Pdf', backgroundId: 'b2' })
      return null
    })
    const page = await open()
    await page.get('#add-field').setValue('text')
    const file = new File(['%PDF'], 'neu.pdf')
    const files = page.get<HTMLInputElement>('input[type="file"]')
    Object.defineProperty(files.element, 'files', { value: [file], configurable: true })
    await files.trigger('change')
    await flushPromises()
    expect(storeBackground).not.toHaveBeenCalled()
    expect(page.get('.panel').attributes('disabled')).toBeDefined()
    finish()
    await flushPromises()
    expect(storeBackground).toHaveBeenCalledExactlyOnceWith('d1', file)
    expect(parts(page)).toContain('Eigener Text')
    // The size comes from the PDF now.
    expect(page.find('#design-format').exists()).toBe(false)
    expect(page.text()).toContain('Die Größe 210 × 297 mm kommt aus der PDF.')

    storeBackground.mockResolvedValueOnce('tooLarge')
    await files.trigger('change')
    await flushPromises()
    expect(page.get('[role="alert"]').text()).toContain('größer als 10 MB')
    await page.findAll('button').filter((one) => one.text() === 'Entfernen').at(-1)!.trigger('click')
    await flushPromises()
    expect(sent.at(-1)).toEqual(['DELETE d1/background', undefined])
    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(page.find('#design-format').exists()).toBe(true)
  })

  it('saves a sample with the last change, for the person on the page', async () => {
    let finish = () => {}
    held = new Promise((done) => (finish = done))
    const page = await open()
    await page.get('#add-field').setValue('text')
    await button(page, 'Probe als PDF').trigger('click')
    await flushPromises()
    expect(pdfs).toEqual([])
    finish()
    await flushPromises()
    expect(pdfs).toEqual(['d1/sample.pdf?language=de&long=false'])
    expect(page.get('[role="status"]').text()).toContain('„Probe Herbstlauf.pdf“ ist erstellt')
    await page.get('.stage input[type="checkbox"]').setValue(true)
    status = 500
    await click(page, 'Probe als PDF')
    expect(pdfs.at(-1)).toBe('d1/sample.pdf?language=de&long=true')
    expect(page.get('[role="alert"]').text()).toContain('Die PDF konnte nicht erstellt werden.')
  })
})
