import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { computed, ref } from 'vue'
import { sessionKey, type Session, type SessionView } from '../session'
import DamagedPage from './DamagedPage.vue'

/** The state the page sees; the tests change it. */
const session = ref<SessionView | null>(null)
const reload = vi.fn(() => Promise.resolve())
const warning = ref('')
/** Status of the answer to restoring. */
let status = 204

/** Mounts the page with two backups on the server. */
async function open() {
  const provided: Session = { session: computed(() => session.value), failed: ref(false), notice: ref(''), warning, newPassword: ref(null), stopped: ref(false), stop: () => {}, reload, can: () => false }
  const page = mount(DamagedPage, { global: { provide: { [sessionKey as symbol]: provided } }, attachTo: document.body })
  await flushPromises()
  return page
}

const fetched = vi.fn((_: string, init?: RequestInit) => {
  if (init?.method) return Promise.resolve(new Response(status === 204 ? null : JSON.stringify({ reason: 'Newer' }), { status }))
  return Promise.resolve(new Response(JSON.stringify({ backups: [
    { name: 'new.db.gz', createdAt: new Date(2026, 4, 1, 9, 7).getTime(), size: 1 },
    { name: 'old.db.gz', createdAt: new Date(2026, 3, 30, 18, 42).getTime(), size: 1 },
  ] })))
})

describe('DamagedPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ now: new Date(2026, 4, 1, 10, 0), toFake: ['Date'] })
    vi.stubGlobal('fetch', fetched)
    fetched.mockClear()
    reload.mockReset()
    reload.mockResolvedValue()
    status = 204
    warning.value = ''
    session.value = {
      state: 'Damaged', club: null, user: null, tasks: [], rights: [], needsRecoveryKey: false, asksForName: false,
      logo: null, minimumPasswordLength: 8, requiredCharacters: [], mayConnectDevices: false, passwordIsExposed: false, canQuit: false, canRestore: true, needsHttps: false, asksForSetupPassword: false,
    }
  })

  it('restores the chosen backup and says how to go on', async () => {
    reload.mockImplementationOnce(() => {
      session.value = { ...session.value!, state: 'Locked' }
      return Promise.resolve()
    })
    const page = await open()
    expect(page.findAll('li').map((row) => row.text())).toEqual([expect.stringContaining('heute, 09:07'), expect.stringContaining('gestern, 18:42')])

    await page.findAll('li button')[1].trigger('click')
    await flushPromises()

    const [url, init] = fetched.mock.calls.find(([, init]) => init?.method)!
    expect(url).toBe('/api/backups/restore')
    expect(init).toMatchObject({ method: 'POST', body: '{"name":"old.db.gz"}' })
    expect(warning.value).toBe('Stand „gestern, 18:42“ ist wiederhergestellt. Melde dich mit einem Passwort vom Tag der Sicherung an.')
  })

  // An empty page would look as if there were no backups.
  it('says that the backups could not be loaded and tries again on a click', async () => {
    fetched.mockImplementationOnce(() => Promise.resolve(new Response('{}', { status: 500 })))
    const page = await open()
    expect(page.get('[role="alert"]').text()).toContain('konnte nicht geladen werden')
    expect(page.findAll('li')).toHaveLength(0)

    await page.findAll('button').find((b) => b.text() === 'Noch einmal versuchen')!.trigger('click')
    await flushPromises()

    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(page.findAll('li')).toHaveLength(2)
  })

  it('takes a file as well', async () => {
    const page = await open()
    const input = page.get('input[type="file"]')
    Object.defineProperty(input.element, 'files', { value: [new File(['x'], 'stick.db.gz')] })

    await input.trigger('change')
    await flushPromises()

    expect(fetched).toHaveBeenCalledWith('/api/backups/restore', { method: 'PUT', body: expect.any(File) })
    expect(warning.value).toContain('stick.db.gz')
  })

  it.each([
    [409, 'neueren Version'],
    [500, 'Das Wiederherstellen ist fehlgeschlagen'],
  ])('says why it did not work (%i)', async (answer, text) => {
    status = answer
    const page = await open()

    await page.get('li button').trigger('click')
    await flushPromises()

    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(warning.value).toBe('')
    expect(page.get('li button').attributes('disabled')).toBeUndefined()
  })

  it('sends people on another computer to the laptop', async () => {
    session.value!.canRestore = false

    const page = await open()

    expect(page.text()).toContain('direkt an dem Computer, auf dem RunnersDesk läuft')
    expect(page.find('button').exists()).toBe(false)
    expect(page.find('input').exists()).toBe(false)
    expect(fetched).not.toHaveBeenCalled()
  })
})
