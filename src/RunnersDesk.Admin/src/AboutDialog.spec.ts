import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import AboutDialog from './AboutDialog.vue'

/** A list with a text that two libraries share. */
const libraries = {
  texts: ['Copyright (c) 2026 Somebody', 'You may use it.\n\nWithout any\nwarranty.'],
  libraries: [
    { name: 'first', version: '1.2.3', license: 'MIT', texts: [0, 1] },
    { name: 'second', version: '4.5.6', license: 'Apache-2.0', texts: [1] },
  ],
}

/** Answers the files by the end of their address; a missing one answers 404. */
function stubFiles(files: Record<string, string>) {
  const fetchStub = vi.fn(async (url: string) => {
    const name = Object.keys(files).find((file) => url.endsWith(file))
    return name ? new Response(files[name]) : new Response(null, { status: 404 })
  })
  vi.stubGlobal('fetch', fetchStub)
  return fetchStub
}

// Proves the dialog "Über RunnersDesk" (docs/oberflaeche.md, "Hilfe"): what the AGPL asks for is there, and the texts come from the program.
describe('AboutDialog', () => {
  let dialog: VueWrapper | undefined

  afterEach(() => {
    dialog?.unmount()
    dialog = undefined
    vi.unstubAllGlobals()
  })

  /** Shows the page with the dialog. */
  async function open() {
    const wrapper = mount(AboutDialog, { attachTo: document.body })
    dialog = wrapper
    wrapper.vm.open()
    await flushPromises()
    return wrapper
  }

  /** Clicks the button with this text. */
  async function click(wrapper: VueWrapper, name: string) {
    await wrapper.findAll('button').find((button) => button.text() === name)!.trigger('click')
    await flushPromises()
  }

  it('names version, licence and the source code of this very build', async () => {
    stubFiles({})
    const wrapper = await open()

    expect(wrapper.get('dialog').attributes()).toMatchObject({ open: '', 'aria-label': 'Über RunnersDesk' })
    expect(wrapper.text()).toMatch(/Version \d+\.\d+\.\d+/)
    expect(wrapper.text()).toContain(`Version ${__APP_VERSION__}`)
    expect(wrapper.text()).toContain('© 2026 The RunnersDesk authors')
    expect(wrapper.text()).toContain('Freie Software unter der Lizenz AGPL-3.0-or-later. Ohne jede Gewährleistung, siehe Lizenz.')
    expect(wrapper.text()).toContain('Name und Logo von RunnersDesk sind nicht freigegeben.')
    const link = wrapper.get('a')
    expect(link.text()).toBe('Quellcode ansehen')
    expect(link.attributes('href')).toMatch(/^https:\/\/github\.com\/HoMS1987\/runnersdesk\/tree\/[\w.-]+$/)
  })

  it('shows the licence and goes back to the button that led there', async () => {
    const fetchStub = stubFiles({ 'license.txt': 'Preamble\n\nTerms and\nconditions' })
    const wrapper = await open()
    expect(fetchStub.mock.calls.filter(([url]) => url.endsWith('.txt'))).toEqual([])

    await click(wrapper, 'Lizenztext')

    expect(wrapper.findAll('.text p').map((part) => part.text())).toEqual(['Preamble', 'Terms and\nconditions'])
    expect(document.activeElement).toBe(wrapper.get('h2').element)
    await click(wrapper, 'Zurück')
    expect(document.activeElement?.textContent).toBe('Lizenztext')
    expect(wrapper.text()).toContain('Quellcode ansehen')
  })

  it('lists the libraries and shows all texts of the one that is opened', async () => {
    stubFiles({ 'libraries.json': JSON.stringify(libraries) })
    const wrapper = await open()
    await click(wrapper, 'Verwendete Bibliotheken')

    expect(wrapper.findAll('summary').map((line) => line.text())).toEqual(['first 1.2.3 MIT', 'second 4.5.6 Apache-2.0'])
    expect(wrapper.find('details p').exists()).toBe(false)

    await wrapper.findAll('details')[0]!.trigger('toggle')
    expect(wrapper.findAll('details').map((library) => library.findAll('p').map((part) => part.text()))).toEqual([
      ['Copyright (c) 2026 Somebody', 'You may use it.', 'Without any\nwarranty.'],
      [],
    ])
  })

  it('says that a text could not be loaded and tries it again', async () => {
    const files: Record<string, string> = {}
    stubFiles(files)
    const wrapper = await open()
    await click(wrapper, 'Lizenztext')
    expect(wrapper.get('[role="alert"]').text()).toContain('konnte nicht geladen werden')

    files['license.txt'] = 'Preamble'
    await click(wrapper, 'Zurück')
    await click(wrapper, 'Lizenztext')

    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
    expect(wrapper.get('.text').text()).toBe('Preamble')
  })

  it('closes with one click from every view and starts with the first one again', async () => {
    stubFiles({ 'license.txt': 'Preamble' })
    const wrapper = await open()
    await click(wrapper, 'Lizenztext')

    await click(wrapper, 'Schließen')
    expect(wrapper.get('dialog').attributes('open')).toBeUndefined()

    wrapper.vm.open()
    await flushPromises()
    expect(wrapper.get('h2').text()).toBe('RunnersDesk')
  })

  // The browser tells that a dialog was closed only some time later. Who has opened it again by then must keep what they read.
  // Safari knows `closedby` only from 27.3 on, and jsdom does not know it either.
  it.each([
    { where: 'left of it', x: 5, y: 200, stays: false },
    { where: 'below it', x: 100, y: 450, stays: false },
    { where: 'on its edge', x: 25, y: 200, stays: true },
  ])('has $where tapped: stays open is $stays', async ({ x, y, stays }) => {
    stubFiles({})
    const element = (await open()).get('dialog').element as HTMLDialogElement
    vi.spyOn(element, 'getBoundingClientRect').mockReturnValue(new DOMRect(20, 100, 300, 300))

    element.dispatchEvent(new MouseEvent('click', { bubbles: true, clientX: x, clientY: y }))

    expect(element.open).toBe(stays)
  })

  // Marking text of the licence and letting go next to the dialog ends in a click as well; such browsers tell the difference.
  it('leaves a tap next to it to a browser that knows closedby', async () => {
    stubFiles({})
    const element = (await open()).get('dialog').element as HTMLDialogElement
    Object.defineProperty(element, 'closedBy', { value: 'any' })
    vi.spyOn(element, 'getBoundingClientRect').mockReturnValue(new DOMRect(20, 100, 300, 300))

    element.dispatchEvent(new MouseEvent('click', { bubbles: true, clientX: 5, clientY: 200 }))

    expect(element.open).toBe(true)
  })

  it('stays in the licence if the last closing is told only after the dialog was opened again', async () => {
    stubFiles({ 'license.txt': 'Preamble' })
    const wrapper = await open()
    ;(wrapper.get('dialog').element as HTMLDialogElement).open = false
    wrapper.vm.open()
    await click(wrapper, 'Lizenztext')
    await wrapper.get('dialog').trigger('close')

    expect(wrapper.get('h2').text()).toBe('Lizenztext')
  })
})
