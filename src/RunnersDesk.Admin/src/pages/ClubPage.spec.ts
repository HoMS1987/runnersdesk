import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { LogoColor } from '../colors'
import { sessionKey } from '../session'
import ClubPage from './ClubPage.vue'

enableAutoUnmount(afterEach)

/** What the browser makes of a picture. There is no canvas in these tests; the real one is in the browser tests. */
const { preparePicture, colorsOfLogo } = vi.hoisted(() => ({ preparePicture: vi.fn(), colorsOfLogo: vi.fn() }))
vi.mock('../logo', () => ({ logoAddress: (id: string) => `/api/club/logo?${id}`, preparePicture, colorsOfLogo }))

/** What the server has stored. */
let stored: { name: string; color: string | null; productColor: string; logo: string | null }
/** Every change, with its body. */
let sent: [string, unknown][]
/** The status of a change; the server only changes something below 400. */
let status: number
/** What a change has to wait for. */
let held: Promise<void>
let broken: boolean
const reload = vi.fn(() => Promise.resolve())

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return new Response(JSON.stringify(stored), { status: broken ? 500 : 200 })
    const body = typeof init.body === 'string' ? JSON.parse(init.body) : init.body
    sent.push([`${init.method} ${url}`, body])
    await held
    if (status < 400 && url === '/api/club') Object.assign(stored, body)
    if (status < 400 && url === '/api/club/logo') stored.logo = init.method === 'PUT' ? 'new' : null
    return new Response(null, { status })
  }))
  const page = mount(ClubPage, { attachTo: document.body, global: { provide: { [sessionKey as symbol]: { reload } } } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>
const name = (page: Page) => page.get<HTMLInputElement>('#club-name')
const color = (page: Page) => page.get<HTMLInputElement>('input[type="color"]')
const value = (page: Page) => page.get<HTMLInputElement>('.value')
const hint = (page: Page) => page.get('#club-color-hint').text()
const buttons = (page: Page) => page.findAll('.fields button').map((one) => one.text())
const message = (page: Page) => page.get('[role="status"]').text()
async function click(page: Page, text: string) {
  await page.findAll('button').find((one) => one.text() === text)!.trigger('click')
  await flushPromises()
}
async function enter(field: ReturnType<typeof name>, text: string) {
  await field.setValue(text)
  await flushPromises()
}
async function choose(page: Page, file = new File(['x'], 'logo.png', { type: 'image/png' })) {
  const field = page.get<HTMLInputElement>('input[type="file"]')
  Object.defineProperty(field.element, 'files', { value: [file], configurable: true })
  await field.trigger('change')
  await flushPromises()
}
/** The colours of heading and table head in the preview, as the browser writes them. */
const shown = (page: Page) => [page.get<HTMLElement>('.title strong').element.style.color, page.get<HTMLElement>('thead tr').element.style.background, page.get<HTMLElement>('thead tr').element.style.color]
const green = 'rgb(30, 107, 58)'
const yellow = 'rgb(242, 194, 48)'
const white = 'rgb(255, 255, 255)'
const dark = 'rgb(18, 21, 28)'

// Proves that every change is saved at once, that the preview tells the truth about a colour, and that nothing looks saved that is not.
describe('ClubPage', () => {
  beforeEach(() => {
    stored = { name: 'SV Musterdorf', color: null, productColor: '#14206B', logo: null }
    sent = []
    status = 204
    held = Promise.resolve()
    broken = false
    reload.mockClear()
    preparePicture.mockReset().mockResolvedValue(new Blob(['small']))
    colorsOfLogo.mockReset().mockResolvedValue([{ name: 'Green', color: '#1E6B3A' }, { name: 'Yellow', color: '#F2C230' }] satisfies LogoColor[])
  })

  it('saves the name as soon as somebody leaves the field, but never an empty one', async () => {
    const page = await open()
    expect(name(page).element.value).toBe('SV Musterdorf')
    await enter(name(page), ' TSV Musterdorf ')
    expect(sent).toEqual([['PUT /api/club', { name: 'TSV Musterdorf', color: null }]])
    expect(name(page).element.value).toBe('TSV Musterdorf')
    expect(message(page)).toContain('Gespeichert.')
    expect(reload).toHaveBeenCalledOnce()
    expect(page.get('.paper').text()).toContain('TSV Musterdorf')

    await enter(name(page), '  ')
    expect(page.get('#club-name-hint').text()).toBe('Ohne Namen geht es nicht. Bis du einen eingibst, bleibt der alte.')
    await enter(name(page), 'TSV Musterdorf')
    expect(sent).toHaveLength(1)
  })

  it('previews a colour while it is chosen and saves it once', async () => {
    const page = await open()
    expect(shown(page)).toEqual(['rgb(20, 32, 107)', 'rgb(20, 32, 107)', white])
    color(page).element.value = '#1e6b3a'
    await color(page).trigger('input')
    expect(shown(page)).toEqual([green, green, white])
    expect(value(page).element.value).toBe('#1E6B3A')
    expect(sent).toEqual([])
    await color(page).trigger('change')
    await flushPromises()
    expect(sent).toEqual([['PUT /api/club', { name: 'SV Musterdorf', color: '#1E6B3A' }]])
  })

  it('says when a colour is too light for text, and shows the heading dark', async () => {
    const page = await open()
    expect(hint(page)).toBe('Auf weißem Papier gut lesbar.')
    await enter(value(page), '#f2c230')
    expect(sent.at(-1)).toEqual(['PUT /api/club', { name: 'SV Musterdorf', color: '#F2C230' }])
    expect(shown(page)).toEqual([dark, yellow, dark])
    expect(hint(page)).toContain('zu hell')
  })

  it('does not save half a colour', async () => {
    const page = await open()
    await enter(value(page), '#1E6')
    expect(sent).toEqual([])
    expect(hint(page)).toBe('Ein Farbwert sieht so aus: #1E6B3A')
    expect(value(page).attributes('aria-invalid')).toBe('true')
    expect(shown(page)[1]).toBe('rgb(20, 32, 107)')
  })

  it('goes back to the colour of RunnersDesk', async () => {
    stored.color = '#1E6B3A'
    const page = await open()
    expect(color(page).element.value).toBe('#1e6b3a')
    await click(page, 'Zurück zum Blau von RunnersDesk')
    expect(sent).toEqual([['PUT /api/club', { name: 'SV Musterdorf', color: null }]])
    expect(color(page).element.value).toBe('#14206b')
    expect(buttons(page)).not.toContain('Zurück zum Blau von RunnersDesk')
  })

  it('stores a smaller picture of the logo and offers its colours', async () => {
    const page = await open()
    expect(page.find('.paper img').exists()).toBe(false)
    const file = new File(['large'], 'logo.jpg', { type: 'image/jpeg' })
    await choose(page, file)
    expect(preparePicture).toHaveBeenCalledWith(file)
    expect(sent).toEqual([['PUT /api/club/logo', await preparePicture.mock.results[0]!.value]])
    expect(page.get('.paper img').attributes('src')).toBe('/api/club/logo?new')
    expect(page.get('.logo img').attributes('alt')).toBe('Logo SV Musterdorf')
    expect(buttons(page)).toEqual(['Entfernen', 'Grün', 'Gelb'])

    await click(page, 'Gelb')
    expect(sent.at(-1)).toEqual(['PUT /api/club', { name: 'SV Musterdorf', color: '#F2C230' }])

    await click(page, 'Entfernen')
    expect(sent.at(-1)![0]).toBe('DELETE /api/club/logo')
    expect(page.find('.paper img').exists()).toBe(false)
    expect(buttons(page)).toEqual(['Zurück zum Blau von RunnersDesk'])
  })

  it('says when a file is no picture, and keeps the old logo', async () => {
    stored.logo = 'old'
    const page = await open()
    preparePicture.mockRejectedValue(new Error('no picture'))
    await choose(page)
    expect(page.get('[role="alert"]').text()).toContain('lässt sich nicht als Bild öffnen')
    expect(sent).toEqual([])

    preparePicture.mockResolvedValue(new Blob(['x']))
    status = 422
    await choose(page)
    expect(page.get('[role="alert"]').text()).toContain('lässt sich nicht als Bild öffnen')
    expect(page.get('.paper img').attributes('src')).toBe('/api/club/logo?old')
    expect(page.get('input[type="file"]').attributes('disabled')).toBeUndefined()
  })

  it('sends one change after the other, so that no old name comes back', async () => {
    const page = await open()
    let release = () => {}
    held = new Promise((resolve) => { release = resolve })
    await enter(name(page), 'TSV Musterdorf')
    await enter(value(page), '#1E6B3A')
    expect(sent).toHaveLength(1)
    release()
    await flushPromises()
    expect(sent[1]).toEqual(['PUT /api/club', { name: 'TSV Musterdorf', color: '#1E6B3A' }])
    expect(stored).toMatchObject({ name: 'TSV Musterdorf', color: '#1E6B3A' })
  })

  it('shows what really counts if saving fails', async () => {
    const page = await open()
    status = 500
    await enter(name(page), 'TSV Musterdorf')
    expect(page.get('[role="alert"]').text()).toBe('Die Werte konnten nicht gespeichert werden. Bitte noch einmal versuchen.')
    expect(name(page).element.value).toBe('SV Musterdorf')
    await enter(value(page), '#1E6B3A')
    expect(color(page).element.value).toBe('#14206b')
    expect(message(page)).toBe('')
  })

  it('can be loaded again after a failure, and works without the colours of the logo', async () => {
    broken = true
    stored.logo = 'old'
    colorsOfLogo.mockRejectedValue(new Error('no canvas'))
    const page = await open()
    expect(page.find('.columns').exists()).toBe(false)
    broken = false
    await click(page, 'Noch einmal versuchen')
    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(buttons(page)).toEqual(['Entfernen'])
  })
})
