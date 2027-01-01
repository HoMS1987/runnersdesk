import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { computed, ref } from 'vue'
import { sessionKey, type Session, type SessionView } from '../session'
import NewRecoveryKeyPage from './NewRecoveryKeyPage.vue'

const session = ref<SessionView | null>(null)
const reload = vi.fn(() => Promise.resolve())
const warning = ref('')
/** Every request: method and body. */
let sent: unknown[][]
/** Keys the server hands out, one after the other. */
let keys: string[]
/** Its answer to a confirmation. */
let status: number

async function open() {
  const provided: Session = { session: computed(() => session.value), failed: ref(false), notice: ref(''), warning, newPassword: ref(null), stopped: ref(false), stop: () => {}, reload, can: () => true }
  const page = mount(NewRecoveryKeyPage, { global: { provide: { [sessionKey as symbol]: provided } }, attachTo: document.body })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

async function create(page: Page) {
  await page.findAll('button').find((b) => b.text() === 'Neuen Schlüssel erstellen')!.trigger('click')
  await flushPromises()
}

async function confirm(page: Page, characters: string) {
  await page.get('#last').setValue(characters)
  await page.get('form').trigger('submit')
  await flushPromises()
}

beforeEach(() => {
  document.body.innerHTML = ''
  warning.value = ''
  reload.mockClear()
  sent = []
  keys = ['7KQ2-M9XD-4HTR-0PWN-C3VB-6ZFG-1JYE-5SA8-K', 'AAAA-M9XD-4HTR-0PWN-C3VB-6ZFG-1JYE-5SA8-Q']
  status = 204
  session.value = {
    state: 'SignedIn', club: 'SV Musterdorf', user: 'Alex', tasks: [], rights: ['ManageBackups'], needsRecoveryKey: false, asksForName: false,
    logo: null, minimumPasswordLength: 8, requiredCharacters: [], mayConnectDevices: true, passwordIsExposed: false, canQuit: false, canRestore: false, needsHttps: false, asksForSetupPassword: false,
  }
  vi.stubGlobal('fetch', vi.fn((_: string, init: RequestInit) => {
    sent.push([init.method, ...(init.body ? [JSON.parse(init.body as string)] : [])])
    return Promise.resolve(init.method === 'PUT' ? new Response(null, { status }) : new Response(JSON.stringify({ key: keys.shift() })))
  }))
})

describe('NewRecoveryKeyPage', () => {
  it('replaces the key only after a click and the last characters', async () => {
    const page = await open()
    expect(sent).toEqual([])
    expect(page.find('.key').exists()).toBe(false)

    await create(page)
    expect(page.get('.key').text()).toContain('7KQ2')
    expect(page.text()).toContain('Der bisherige Schlüssel gilt, bis du diesen hier bestätigst.')
    expect(page.text()).not.toContain('Schritt')

    await confirm(page, 'sa8k')
    expect(sent).toEqual([['POST'], ['PUT', { key: '7KQ2-M9XD-4HTR-0PWN-C3VB-6ZFG-1JYE-5SA8-K', lastCharacters: 'sa8k' }]])
    expect(page.find('.key').exists()).toBe(false)
    expect(page.text()).toContain('Der neue Schlüssel gilt.')
  })

  // The page can be left without confirming, and then the earlier sheet is the one that works.
  it('says on the sheet that the key has to be confirmed first', async () => {
    const page = await open()
    await create(page)
    expect(page.get('.sheet').text()).toContain('Gilt erst, wenn er in RunnersDesk bestätigt ist. Erst dann sind frühere Schlüssel ungültig.')
  })

  // Over plain HTTP there is no clipboard, and the selection has to do.
  it.each([
    ['clipboard', true, false, 'Der Schlüssel ist kopiert.'],
    ['selection', false, true, 'Der Schlüssel ist kopiert.'],
    ['neither', false, false, 'Der Schlüssel ist markiert, kopiere ihn mit Strg+C.'],
  ])('copies the key with the %s', async (_, clipboard, command, text) => {
    const writeText = vi.fn(() => (clipboard ? Promise.resolve() : Promise.reject(new Error('no'))))
    vi.stubGlobal('navigator', { clipboard: { writeText } })
    let selected = ''
    document.execCommand = vi.fn(() => {
      selected = getSelection()!.toString()
      return command
    })
    const page = await open()
    await create(page)
    await page.get('button[aria-label="Schlüssel kopieren"]').trigger('click')
    await flushPromises()
    vi.unstubAllGlobals()

    expect(writeText).toHaveBeenCalledWith('7KQ2-M9XD-4HTR-0PWN-C3VB-6ZFG-1JYE-5SA8-K')
    expect(selected).toBe(clipboard ? '' : '7KQ2 M9XD 4HTR 0PWNC3VB 6ZFG 1JYE 5SA8 K')
    expect(page.get('.copied').text()).toContain(text)
  })

  it('stays open after a typing error', async () => {
    const page = await open()
    await create(page)
    status = 422
    await confirm(page, 'xxxxx')
    expect(page.get('.key').text()).toContain('7KQ2')
    expect(page.text()).not.toContain('Der neue Schlüssel gilt.')
  })

  // Somebody who has seen it was removed, or another person has confirmed one meanwhile.
  it('shows another key if this one must not be used any more', async () => {
    const page = await open()
    await create(page)
    status = 409
    await confirm(page, '5sa8k')
    // The one on paper still counts. Without these words somebody would throw it away.
    expect(warning.value).toBe('Der eben gezeigte Schlüssel lässt sich nicht mehr verwenden, bitte wirf seinen Ausdruck weg. Bis du den neuen hier bestätigst, gilt weiter der zuletzt bestätigte.')
    expect(page.get('.key').text()).toContain('AAAA')
  })
})
