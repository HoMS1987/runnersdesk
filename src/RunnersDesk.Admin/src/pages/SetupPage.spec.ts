import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { computed, ref } from 'vue'
import { sessionKey, type Session, type SessionView } from '../session'
import RecoveryKeyPage from './RecoveryKeyPage.vue'
import SetupPage from './SetupPage.vue'

/** The state the page sees; the tests change it. */
const session = ref<SessionView | null>(null)
const reload = vi.fn(() => Promise.resolve())
const warning = ref('')

/** Mounts a page of the first start. */
async function open(page: typeof SetupPage | typeof RecoveryKeyPage) {
  const provided: Session = { session: computed(() => session.value), failed: ref(false), notice: ref(''), warning, newPassword: ref(null), stopped: ref(false), stop: () => {}, reload, can: () => true }
  const wrapper = mount(page, { global: { provide: { [sessionKey as symbol]: provided } }, attachTo: document.body })
  // The list of common passwords arrives a moment after the page.
  await vi.dynamicImportSettled()
  await flushPromises()
  return wrapper
}

/** Lets the server give one answer to everything. */
function answer(status: number, body: unknown = null) {
  const fetched = vi.fn((_: string, __: RequestInit) => Promise.resolve(new Response(body === null ? null : JSON.stringify(body), { status })))
  vi.stubGlobal('fetch', fetched)
  return fetched
}

beforeEach(() => {
  document.body.innerHTML = ''
  reload.mockClear()
  warning.value = ''
  session.value = {
    state: 'NewClub', club: null, user: null, tasks: [], rights: [], needsRecoveryKey: false, asksForName: false,
    logo: null, minimumPasswordLength: 8, requiredCharacters: [], mayConnectDevices: false, passwordIsExposed: false, canQuit: false, canRestore: true, needsHttps: false, asksForSetupPassword: false,
  }
})

describe('SetupPage', () => {
  it('sends what was typed and goes on', async () => {
    const fetched = answer(204)
    const page = await open(SetupPage)
    await page.get('#club').setValue('SV Musterdorf')
    await page.get('#user').setValue('Alex')
    await page.get('#new-password').setValue('läufer mögen warmen tee')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(fetched.mock.calls[0][0]).toBe('/api/setup')
    expect(JSON.parse(fetched.mock.calls[0][1].body as string)).toEqual({ club: 'SV Musterdorf', user: 'Alex', password: 'läufer mögen warmen tee' })
    expect(reload).toHaveBeenCalledOnce()
  })

  it.each([
    [422, { reason: 'Common' }, 'wird sehr oft benutzt', 0],
    [422, { reason: 'TooShort' }, 'mindestens 8 Zeichen', 0],
    [500, {}, 'Das hat nicht geklappt', 0],
    // Somebody else was faster.
    [409, {}, null, 1],
  ])('handles the answer %i %j', async (status, body, text, reloads) => {
    answer(status, body)
    const page = await open(SetupPage)

    await page.get('form').trigger('submit')
    await flushPromises()

    if (text) expect(page.get('[role="alert"]').text()).toContain(text)
    else expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(reload).toHaveBeenCalledTimes(reloads)
  })

  it.each([
    ['', '', 0],
    ['kurz', 'Zu kurz.', 1],
    // Hard to guess for its length, but the server will refuse it.
    ['kX9#mP2', 'Zu kurz.', 1],
    ['passwort1', 'Schwach. Andere könnten so an die Namen der Läufer kommen.', 1],
    ['hallo laufen', 'Gut.', 3],
    ['läufer mögen warmen tee', 'Sehr gut.', 4],
  ])('shows how strong „%s“ is', async (password, text, bars) => {
    const page = await open(SetupPage)

    await page.get('#new-password').setValue(password)

    expect(page.find('#password-hint strong').exists() ? page.get('#password-hint strong').text() : '').toBe(text)
    expect(page.findAll('.meter .on')).toHaveLength(bars)
    expect(page.get('#password-hint').text()).toContain('Mindestens 8 Zeichen.')
  })

  it('knows that the name of the club is easy to guess', async () => {
    const page = await open(SetupPage)
    await page.get('#new-password').setValue('Musterdorfer1887')
    const before = page.findAll('.meter .on').length

    await page.get('#club').setValue('Musterdorfer1887')

    expect(before).toBeGreaterThan(1)
    expect(page.findAll('.meter .on')).toHaveLength(1)
  })

  it('shows the password until somebody hides it', async () => {
    const page = await open(SetupPage)
    expect(page.get('#new-password').attributes('type')).toBe('text')

    await page.get('.field button').trigger('click')

    expect(page.get('#new-password').attributes('type')).toBe('password')
    expect(page.get('.field button').text()).toBe('Anzeigen')
  })

  /** Chooses a file for restoring. */
  async function choose(page: Awaited<ReturnType<typeof open>>) {
    const input = page.get('input[type="file"]')
    Object.defineProperty(input.element, 'files', { value: [new File(['x'], 'alt.db.gz')] })
    await input.trigger('change')
    await flushPromises()
  }

  it.each([
    ['SignedOut', 'Melde dich mit einem Passwort vom Tag der Sicherung an.'],
    // From a version without a sign-in.
    ['NewClub', 'lege deshalb noch den Verein an'],
  ] as const)('restores the backup of the old computer (then %s)', async (state, text) => {
    const fetched = answer(204)
    reload.mockImplementationOnce(() => {
      session.value = { ...session.value!, state }
      return Promise.resolve()
    })

    await choose(await open(SetupPage))

    expect(fetched.mock.calls[0]).toEqual(['/api/backups/restore', { method: 'PUT', body: expect.any(File) }])
    expect(warning.value).toContain('alt.db.gz')
    expect(warning.value).toContain(text)
  })

  it.each([
    [409, { reason: 'Invalid' }, 'keine Sicherung von RunnersDesk'],
    [409, { reason: 'NotEmpty' }, 'Hier gibt es schon Daten.'],
    [500, {}, 'Das Wiederherstellen ist fehlgeschlagen'],
  ])('says why restoring did not work (%i)', async (status, body, text) => {
    answer(status, body)
    const page = await open(SetupPage)

    await choose(page)

    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(reload).not.toHaveBeenCalled()
    expect(warning.value).toBe('')
  })

  it('asks for the setup password first and sends it along', async () => {
    session.value!.asksForSetupPassword = true
    const fetched = answer(422, { reason: 'WrongSetupPassword' })
    const page = await open(SetupPage)
    expect(document.activeElement?.id).toBe('setup-password')
    await page.get('#setup-password').setValue('zwölf Äpfel')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(JSON.parse(fetched.mock.calls[0][1].body as string)).toMatchObject({ setupPassword: 'zwölf Äpfel' })
    expect(page.get('[role="alert"]').text()).toContain('Das Einrichtungspasswort stimmt nicht.')

    await choose(page)

    expect(fetched.mock.calls[1][1].headers).toEqual({ 'X-Setup-Password': 'zw%C3%B6lf%20%C3%84pfel' })
    expect(page.get('[role="alert"]').text()).toContain('Das Einrichtungspasswort stimmt nicht.')
  })

  it.each([
    // A server usually gets a club that is on a laptop already; a laptop usually starts with a new one.
    [true, true, true],
    [false, true, false],
    [true, false, false],
  ])('puts the backup first only on a server that can take one (setup password: %s, restoring: %s)', async (asksForSetupPassword, canRestore, first) => {
    Object.assign(session.value!, { asksForSetupPassword, canRestore })

    const page = await open(SetupPage)

    expect(page.find('.move').exists()).toBe(first)
    expect(page.text().includes('Oder neu anfangen')).toBe(first)
    expect(page.findAll('input[type="file"]')).toHaveLength(canRestore ? 1 : 0)
    if (!first) return
    const fields = page.findAll('input').map((input) => input.attributes('id') ?? input.attributes('type'))
    expect(fields).toEqual(['setup-password', 'file', 'club', 'user', 'new-password'])
  })

  it('asks for no setup password if the server has none', async () => {
    expect((await open(SetupPage)).find('#setup-password').exists()).toBe(false)
    expect(document.activeElement?.id).toBe('club')
  })

  it('says that somebody has to wait after too many attempts', async () => {
    answer(429)
    const page = await open(SetupPage)

    await page.get('form').trigger('submit')
    await flushPromises()
    expect(page.get('[role="alert"]').text()).toContain('zu viele Versuche')

    await choose(page)
    expect(page.get('[role="alert"]').text()).toContain('zu viele Versuche')
  })

  it('offers no restoring where there is something to lose', async () => {
    session.value!.canRestore = false

    expect((await open(SetupPage)).find('input[type="file"]').exists()).toBe(false)
  })
})

describe('RecoveryKeyPage', () => {
  const key = '7KQ2-M9XD-4HTR-0PWN-C3VB-6ZFG-1JYE-5SA8-K'

  beforeEach(() => {
    session.value = { ...session.value!, state: 'SignedIn', club: 'SV Musterdorf', needsRecoveryKey: true }
  })

  it('shows a new key in two lines, the same as on the sheet for printing', async () => {
    const fetched = answer(200, { key })

    const page = await open(RecoveryKeyPage)

    expect(fetched.mock.calls).toEqual([['/api/recovery-key', expect.objectContaining({ method: 'POST' })]])
    const shown = page.findAll('.key').map((k) => k.html().match(/[0-9A-Z]{4} [0-9A-Z ]+/g))
    expect(shown).toEqual([['7KQ2 M9XD 4HTR 0PWN', 'C3VB 6ZFG 1JYE 5SA8 K'], ['7KQ2 M9XD 4HTR 0PWN', 'C3VB 6ZFG 1JYE 5SA8 K']])
    expect(page.get('.sheet').text()).toContain('SV Musterdorf')
  })

  it('prints, and saves the same as a file', async () => {
    answer(200, { key })
    const print = vi.fn()
    vi.stubGlobal('print', print)
    let file: Blob | undefined
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: (blob: Blob) => ((file = blob), 'blob:x'), revokeObjectURL: () => {} }))
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    const page = await open(RecoveryKeyPage)
    const [printButton, saveButton] = page.findAll('.form-actions button')

    await printButton.trigger('click')
    await saveButton.trigger('click')

    expect(print).toHaveBeenCalledOnce()
    expect((click.mock.contexts[0] as HTMLAnchorElement).download).toBe('runnersdesk-notfallschluessel.txt')
    const text = await file!.text()
    expect(text).toContain('SV Musterdorf')
    expect(text).toContain('7KQ2 M9XD 4HTR 0PWN\r\nC3VB 6ZFG 1JYE 5SA8 K')
    click.mockRestore()
  })

  it.each([
    [204, null, 1],
    [422, 'Das sind nicht die letzten fünf Zeichen.', 0],
    [500, 'Das hat nicht geklappt.', 1],
  ])('goes on only after the last characters were right (%i)', async (status, text, reloads) => {
    answer(200, { key })
    const page = await open(RecoveryKeyPage)
    const fetched = answer(status)
    await page.get('#last').setValue('5sa8k')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(JSON.parse(fetched.mock.calls[0][1].body as string)).toEqual({ key, lastCharacters: '5sa8k' })
    if (text) expect(page.get('[role="alert"]').text()).toContain(text)
    else expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(reload).toHaveBeenCalledTimes(reloads)
    // The same key stays, so that nobody has to print again after a typing error.
    expect(page.get('.key').text()).toContain('7KQ2')
  })

  it.each([true, false])('says that an old sheet is worthless (another key still needed: %s)', async (needed) => {
    answer(200, { key })
    const page = await open(RecoveryKeyPage)
    reload.mockImplementationOnce(() => {
      session.value = { ...session.value!, needsRecoveryKey: needed }
      return Promise.resolve()
    })
    const next = 'AAAA-M9XD-4HTR-0PWN-C3VB-6ZFG-1JYE-5SA8-K'
    const fetched = vi.fn((_: string, init: RequestInit) => Promise.resolve(init.method === 'PUT' ? new Response(null, { status: 409 }) : new Response(JSON.stringify({ key: next }))))
    vi.stubGlobal('fetch', fetched)
    await page.get('#last').setValue('5sa8k')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(warning.value).toContain('Der vorherige Notfallschlüssel gilt nicht mehr')
    expect(fetched).toHaveBeenCalledTimes(needed ? 2 : 1)
    expect(page.get('.key').text()).toContain(needed ? 'AAAA' : '7KQ2')
  })

  // Otherwise the message about the old sheet would stay and the new one could end up in the bin.
  it('takes the message about the old sheet away once the new one is confirmed', async () => {
    answer(200, { key })
    const page = await open(RecoveryKeyPage)
    warning.value = 'Der vorherige Notfallschlüssel gilt nicht mehr.'
    answer(204)
    await page.get('#last').setValue('5sa8k')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(warning.value).toBe('')
  })

  it('offers another try if no key arrives', async () => {
    answer(500)
    const page = await open(RecoveryKeyPage)
    expect(page.find('.key').exists()).toBe(false)
    expect(page.get('[role="alert"]').text()).toContain('konnte nicht erstellt werden')

    answer(200, { key })
    await page.get('.card > button').trigger('click')
    await flushPromises()

    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(page.get('.key').text()).toContain('7KQ2')
  })
})
