import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import KeepingPage from './KeepingPage.vue'

enableAutoUnmount(afterEach)

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
/** The bodies that were sent. */
let sent: unknown[]
let loading: number
let saving: number

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (_url: string, init?: RequestInit) => {
    if (!init) return json({ years: 4, fewestYears: 2, mostYears: 6 }, loading)
    sent.push(JSON.parse(init.body as string))
    return new Response(null, { status: saving })
  }))
  const page = mount(KeepingPage, { attachTo: document.body })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>
const field = (page: Page) => page.get<HTMLSelectElement>('select')
async function choose(page: Page, years: string) {
  await field(page).setValue(years)
  await flushPromises()
}

// Proves that the time is saved as soon as it is chosen and that the page never shows a time that does not count.
describe('KeepingPage', () => {
  beforeEach(() => {
    sent = []
    loading = 200
    saving = 204
  })

  it('offers the years the server takes and shows the current one', async () => {
    const page = await open()
    expect(page.findAll('option').map((one) => one.text())).toEqual(['2 Jahren', '3 Jahren', '4 Jahren', '5 Jahren', '6 Jahren'])
    expect(field(page).element.value).toBe('4')
  })

  it('saves the chosen number at once', async () => {
    const page = await open()
    await choose(page, '5')
    expect(sent).toEqual([{ years: 5 }])
    expect(field(page).element.value).toBe('5')
    expect(page.get('[role="status"]').text()).toBe('Gespeichert.')
  })

  it('goes back to what counts if saving fails', async () => {
    saving = 500
    const page = await open()
    await choose(page, '5')
    expect(field(page).element.value).toBe('4')
    expect(page.get('[role="alert"]').text()).toBe('Die Werte konnten nicht gespeichert werden. Bitte noch einmal versuchen.')
  })

  it('can be loaded again after a failure', async () => {
    loading = 500
    const page = await open()
    expect(page.find('select').exists()).toBe(false)
    loading = 200
    await page.get('button').trigger('click')
    await flushPromises()
    expect(field(page).element.value).toBe('4')
  })
})
