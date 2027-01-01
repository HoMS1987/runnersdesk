import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import PracticeNote from './PracticeNote.vue'
import { sessionKey, type Right } from './session'

enableAutoUnmount(afterEach)

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
/** What was asked of the server, with its body. */
let sent: [string, unknown][]
let reply: () => Response
const notice = ref('')

async function open(rights: Right[] = ['SeeEvents', 'ManageEvents']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    sent.push([`${init?.method} ${url}`, init?.body ? JSON.parse(init.body as string) : undefined])
    return reply()
  }))
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  await router.push('/events/e1/results')
  const session = { notice, can: (right: Right) => rights.includes(right) }
  const note = mount(PracticeNote, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  return { note, router }
}
type Note = Awaited<ReturnType<typeof open>>['note']
const dialog = (note: Note, action: string) => note.get<HTMLDialogElement>(`dialog[aria-labelledby="practice-${action}"]`)
/** Opens a dialog with its button and agrees to it. */
async function agree(note: Note, button: string, action: string) {
  await note.findAll('.practice > button').find((one) => one.text() === button)!.trigger('click')
  expect(dialog(note, action).element.open).toBe(true)
  await dialog(note, action).get('.primary').trigger('click')
  await flushPromises()
}

// Proves that nobody takes the practice event for a real one, and that it is only begun again or deleted after a question.
describe('PracticeNote', () => {
  beforeEach(() => {
    sent = []
    notice.value = ''
    reply = () => json({ id: 'e2' })
  })

  it('says that everybody is invented, also to those who may change nothing', async () => {
    const { note } = await open(['SeeEvents'])
    expect(note.text()).toBe('Übung. Alle Läufer sind erfunden.')
  })

  it('begins again and opens the new event', async () => {
    const { note, router } = await open()
    await agree(note, 'Von vorn beginnen', 'restart')

    expect(sent).toEqual([['POST /api/practice', { name: 'Übungslauf', again: true }]])
    expect(router.currentRoute.value.path).toBe('/events/e2')
    expect(notice.value).toBe('Der Übungslauf beginnt von vorn.')
  })

  it('deletes and goes back to the list', async () => {
    reply = () => new Response(null, { status: 204 })
    const { note, router } = await open()
    await agree(note, 'Übung löschen', 'delete')

    expect(sent).toEqual([['DELETE /api/practice', undefined]])
    expect(router.currentRoute.value.path).toBe('/events')
    expect(notice.value).toBe('Der Übungslauf ist gelöscht.')
  })

  it('changes nothing when somebody cancels', async () => {
    const { note } = await open()
    await note.get('.practice > button').trigger('click')
    await dialog(note, 'restart').get('button:not(.primary)').trigger('click')
    expect(dialog(note, 'restart').element.open).toBe(false)
    expect(sent).toEqual([])
  })

  it.each([
    [500, 'Der Übungslauf konnte nicht neu angelegt werden. Bitte versuche es noch einmal.'],
    [409, 'Der Übungsmodus wurde inzwischen ausgeschaltet. Einschalten lässt er sich in den Einstellungen.'],
  ])('stays and says why it did not work (%i)', async (status, text) => {
    reply = () => json({ reason: 'Off' }, status)
    const { note, router } = await open()
    await agree(note, 'Von vorn beginnen', 'restart')

    expect(dialog(note, 'restart').element.open).toBe(true)
    expect(dialog(note, 'restart').get('[role="alert"]').text()).toBe(text)
    expect(router.currentRoute.value.path).toBe('/events/e1/results')
    expect(notice.value).toBe('')
  })
})
