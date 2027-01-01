import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter, type Router } from 'vue-router'
import type { DesignSummary } from '../certificates'
import CertificatesPage from './CertificatesPage.vue'

enableAutoUnmount(afterEach)

const { storeBackground } = vi.hoisted(() => ({ storeBackground: vi.fn() }))
vi.mock('../background', async () => {
  const { ref } = await import('vue')
  return { storeBackground, useBackground: () => ({ picture: ref(null), failed: ref(false) }) }
})
vi.mock('../certificateFonts', () => ({ loadFonts: () => Promise.resolve(), familyOf: (font: string) => font, widthOf: (text: string) => text.length * 0.5 }))

// Test data only; no real club or runner data.
const design = (id: string, name: string, more: Partial<DesignSummary> = {}): DesignSummary => ({ id, name, pageWidth: 210, pageHeight: 297, background: 'None', namesPlace: true, ...more })

/** What the server has stored. */
let stored: DesignSummary[]
/** Every change, with its body. */
let sent: [string, unknown][]
/** The status of a change; the server only changes something below 400. */
let status: number
let broken: boolean
let router: Router

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    const path = url.replace('/api/certificate-designs', '')
    if (!init) {
      if (!path) return new Response(JSON.stringify(stored), { status: broken ? 500 : 200 })
      if (path.startsWith('/samples')) return new Response(JSON.stringify({ ordinary: { name: 'Anna Muster' }, longest: {} }))
      return new Response(JSON.stringify({ id: path.slice(1), name: '', background: 'None', backgroundId: null, template: { fields: [], logo: null, pageWidth: 210, pageHeight: 297 } }))
    }
    const body = init.body ? JSON.parse(init.body as string) : undefined
    sent.push([`${init.method} ${path}`, body])
    if (status >= 400) return new Response(null, { status })
    if (init.method === 'DELETE') stored = stored.filter((one) => `/${one.id}` !== path)
    else stored.push(design('new', body.name))
    return new Response(JSON.stringify({ id: 'new' }))
  }))
  router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  const page = mount(CertificatesPage, { attachTo: document.body, global: { plugins: [router] } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>
const rows = (page: Page) => page.findAll('li').map((row) => [row.get('strong').text(), row.get('p').text()])
const dialog = (page: Page) => page.get('dialog[open]')
async function click(page: Page, name: string) {
  await page.findAll('button').find((one) => (one.attributes('aria-label') ?? one.text()) === name)!.trigger('click')
  await flushPromises()
}
async function submit(page: Page) {
  await dialog(page).get('form').trigger('submit')
  await flushPromises()
}
const file = new File(['%PDF'], 'urkunde.pdf')
async function choose(page: Page) {
  const field = dialog(page).get<HTMLInputElement>('input[type="file"]')
  Object.defineProperty(field.element, 'files', { value: [file], configurable: true })
  await field.trigger('change')
}

// Proves that the list tells the truth, that a new design is exactly what was asked for, and that nothing half finished stays behind.
describe('CertificatesPage', () => {
  beforeEach(() => {
    stored = [design('d1', 'Herbstlauf', { background: 'Pdf' }), design('d2', 'Kinder', { pageWidth: 100, pageHeight: 148.5, namesPlace: false })]
    sent = []
    status = 200
    broken = false
    storeBackground.mockReset().mockResolvedValue(null)
  })

  it('describes every design, and the one of RunnersDesk last', async () => {
    const page = await open()
    expect(rows(page)).toEqual([
      ['Herbstlauf', 'A4 hoch, eigener Hintergrund. Nennt den Platz.'],
      ['Kinder', '100 × 148,5 mm, weißes Papier. Nennt keinen Platz.'],
      ['RunnersDesk', 'Die mitgelieferte Urkunde mit Logo und Farbe des Vereins. Sie lässt sich nicht ändern, aber kopieren.'],
    ])
    expect(page.findAll('li a').map((one) => one.attributes('href'))).toEqual(['/settings/certificates/d1', '/settings/certificates/d2'])
    expect(page.findAll('li svg')).toHaveLength(2)
  })

  it('loads again after a failure', async () => {
    broken = true
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Die Urkunden konnten nicht geladen werden.')
    broken = false
    await click(page, 'Noch einmal versuchen')
    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(rows(page)).toHaveLength(3)
  })

  it('copies a design, and the one of RunnersDesk as an ordinary design', async () => {
    const page = await open()
    await click(page, 'Kopieren: Kinder')
    await click(page, 'Kopieren: RunnersDesk')
    expect(sent).toEqual([
      ['POST /d2/copy', { name: 'Kopie von Kinder' }],
      ['POST ', { name: 'Kopie von RunnersDesk', start: 'Results', pageWidth: 210, pageHeight: 297, language: 'de' }],
    ])
    expect(rows(page).map(([name]) => name)).toContain('Kopie von Kinder')
    expect(page.get('[role="status"]').text()).toContain('„Kopie von RunnersDesk“ ist angelegt.')

    status = 500
    await click(page, 'Kopieren: Kinder')
    expect(page.get('[role="alert"]').text()).toContain('Das hat nicht geklappt.')
    expect(page.get('[role="status"]').text()).toBe('')
  })

  it('keeps the name of a copy as short as the server wants it', async () => {
    stored[0]!.name = 'x'.repeat(100)
    const page = await open()
    await click(page, `Kopieren: ${stored[0]!.name}`)
    expect((sent[0]![1] as { name: string }).name).toHaveLength(100)
  })

  it('deletes a design only after a question', async () => {
    const page = await open()
    await click(page, 'Löschen: Herbstlauf')
    expect(dialog(page).text()).toContain('„Herbstlauf“ löschen?')
    expect(sent).toEqual([])
    status = 500
    await click(page, 'Löschen')
    expect(dialog(page).get('[role="alert"]').text()).toContain('Das hat nicht geklappt.')
    status = 200
    await click(page, 'Löschen')
    expect(sent.at(-1)).toEqual(['DELETE /d1', undefined])
    expect(page.find('dialog[open]').exists()).toBe(false)
    expect(rows(page).map(([name]) => name)).toEqual(['Kinder', 'RunnersDesk'])
  })

  it('creates a design with a file and opens it', async () => {
    const page = await open()
    await click(page, 'Neue Vorlage')
    await page.get('#design-name').setValue(' ')
    await submit(page)
    expect(dialog(page).findAll('.invalid').map((one) => one.text())).toEqual(['Bitte einen Namen eintragen.', 'Bitte eine Datei wählen oder „Weißes Papier“ nehmen.'])
    expect(document.activeElement?.id).toBe('design-name')
    expect(sent).toEqual([])

    await page.get('#design-name').setValue(' Osterlauf ')
    await choose(page)
    expect(dialog(page).text()).toContain('urkunde.pdf')
    await page.get('#design-start').setValue('TakingPart')
    await submit(page)
    expect(sent).toEqual([['POST ', { name: 'Osterlauf', start: 'TakingPart', pageWidth: 210, pageHeight: 297, language: 'de' }]])
    expect(storeBackground).toHaveBeenCalledExactlyOnceWith('new', file)
    expect(router.currentRoute.value.path).toBe('/settings/certificates/new')
  })

  it('leaves nothing behind if the file cannot be used', async () => {
    storeBackground.mockResolvedValue('protected')
    const page = await open()
    await click(page, 'Neue Vorlage')
    await page.get('#design-name').setValue('Osterlauf')
    await choose(page)
    await submit(page)
    expect(dialog(page).get('[role="alert"]').text()).toContain('mit einem Passwort geschützt')
    expect(sent.at(-1)).toEqual(['DELETE /new', undefined])
    expect(router.currentRoute.value.path).toBe('/')
  })

  it('creates a design on white paper of any size', async () => {
    const page = await open()
    await click(page, 'Neue Vorlage')
    await page.get('#design-name').setValue('Karte')
    // Chosen before, and no longer wanted.
    await choose(page)
    await page.get('#design-paper').setValue('white')
    await page.get('#design-format').setValue('A5Landscape')
    await submit(page)
    expect(sent.at(-1)![1]).toMatchObject({ pageWidth: 210, pageHeight: 148 })

    await click(page, 'Neue Vorlage')
    expect(page.get<HTMLInputElement>('#design-name').element.value).toBe('')
    await page.get('#design-name').setValue('Karte')
    await page.get('#design-paper').setValue('white')
    await page.get('#design-format').setValue('Own')
    const [width, height] = dialog(page).findAll('input[type="number"]')
    await width!.setValue('100')
    // Too small, so the last one that made sense counts.
    await height!.setValue('20')
    expect(height!.attributes('aria-invalid')).toBe('true')
    await height!.trigger('blur')
    expect((height!.element as HTMLInputElement).value).toBe('297')
    await submit(page)
    expect(sent.at(-1)![1]).toMatchObject({ pageWidth: 100, pageHeight: 297 })
    expect(storeBackground).not.toHaveBeenCalled()
  })

  it('says so if the design cannot be created', async () => {
    const page = await open()
    await click(page, 'Neue Vorlage')
    await page.get('#design-name').setValue('Karte')
    await page.get('#design-paper').setValue('white')
    status = 500
    await submit(page)
    expect(dialog(page).get('[role="alert"]').text()).toContain('Das hat nicht geklappt.')
  })
})
