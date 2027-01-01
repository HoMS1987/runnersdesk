import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import PracticePage from './PracticePage.vue'

enableAutoUnmount(afterEach)

/** The bodies that were sent. */
let sent: unknown[]
let stored: { isOffered: boolean; eventId: string | null }
let loading: number
let saving: number

async function open() {
  vi.stubGlobal('fetch', vi.fn(async (_url: string, init?: RequestInit) => {
    if (!init) return new Response(JSON.stringify(stored), { status: loading })
    sent.push(JSON.parse(init.body as string))
    return new Response(null, { status: saving })
  }))
  const page = mount(PracticePage, { attachTo: document.body })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>
const box = (page: Page) => page.get<HTMLInputElement>('#practice-offered')
const question = (page: Page) => page.get<HTMLDialogElement>('dialog')
async function tick(page: Page, checked: boolean) {
  await box(page).setValue(checked)
  await flushPromises()
}

// Proves that practising can be switched off completely, and that nobody loses a practice event without being asked.
describe('PracticePage', () => {
  beforeEach(() => {
    sent = []
    stored = { isOffered: true, eventId: null }
    loading = 200
    saving = 204
  })

  it('switches off at once while there is no practice event, and on again', async () => {
    const page = await open()
    expect(box(page).element.checked).toBe(true)
    await tick(page, false)
    expect(sent).toEqual([{ isOffered: false }])
    expect(box(page).element.checked).toBe(false)
    expect(page.get('[role="status"]').text()).toBe('Der Übungsmodus ist aus.')
    await tick(page, true)
    expect(sent).toEqual([{ isOffered: false }, { isOffered: true }])
    expect(page.get('[role="status"]').text()).toBe('Der Übungsmodus ist an.')
  })

  it('asks before it deletes the practice event', async () => {
    stored.eventId = 'e1'
    const page = await open()
    await tick(page, false)
    expect(question(page).element.open).toBe(true)
    expect(question(page).text()).toContain('Der Übungslauf verschwindet mit allen erfundenen Läufern')
    expect(box(page).element.checked).toBe(true)
    await question(page).get('button:not(.primary)').trigger('click')
    expect(question(page).element.open).toBe(false)
    expect(sent).toEqual([])

    await tick(page, false)
    await question(page).get('.primary').trigger('click')
    await flushPromises()
    expect(sent).toEqual([{ isOffered: false }])
    expect(box(page).element.checked).toBe(false)
    // The event is gone, so the next time there is nothing to ask.
    await tick(page, true)
    await tick(page, false)
    expect(question(page).element.open).toBe(false)
    expect(sent).toHaveLength(3)
  })

  it('goes back to what counts if saving fails', async () => {
    saving = 500
    const page = await open()
    await tick(page, false)
    expect(box(page).element.checked).toBe(true)
    expect(page.get('[role="alert"]').text()).toBe('Die Werte konnten nicht gespeichert werden. Bitte noch einmal versuchen.')
  })

  it('can be loaded again after a failure', async () => {
    loading = 500
    const page = await open()
    expect(page.find('#practice-offered').exists()).toBe(false)
    loading = 200
    await page.get('button').trigger('click')
    await flushPromises()
    expect(box(page).element.checked).toBe(true)
  })
})
