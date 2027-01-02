import { config, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { provideBackups } from '../backups'
import { markRuns } from '../mark'
import { sessionKey, type Session } from '../session'
import { provideTiming } from '../timing'
import BackupsPage from './BackupsPage.vue'

/** Now, on the server and here. */
const now = new Date(2026, 11, 24, 10, 0).getTime()
const today = { name: 'runnersdesk-20261224-090700.db.gz', createdAt: new Date(2026, 11, 24, 9, 7).getTime(), size: 2_400_000 }
const yesterday = { name: 'runnersdesk-20261223-184200.db.gz', createdAt: new Date(2026, 11, 23, 18, 42).getTime(), size: 900 }
const stick = { root: 'E:\\', label: 'VEREIN' }
const other = { root: 'F:\\', label: '' }

/** The state of the server; the test changes it. */
const state = ref<Record<string, unknown>>({})
/** Every change that was sent: method, address and body. */
let sent: unknown[][]
/** What the server answers to a change. */
let reply: () => Response

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

async function open() {
  const frame = defineComponent(() => {
    provideTiming(() => ({ on: () => {}, onreconnecting: () => {}, onreconnected: () => {}, onclose: () => {}, start: () => Promise.resolve(), stop: () => Promise.resolve() }))
    provideBackups(() => true)
    return () => h(BackupsPage)
  })
  const page = mount(frame, { attachTo: document.body })
  await flushPromises()
  return page
}

/** The message that outlives the page, from the session every test gets. */
const useWarning = () => (config.global.provide as Record<symbol, Session>)[sessionKey as symbol].warning

type Page = Awaited<ReturnType<typeof open>>

/** Clicks the button with this text or label. */
async function click(page: Page, name: string) {
  const button = page.findAll('button').find((b) => b.text() === name || b.attributes('aria-label') === name)
  if (!button) throw new Error(`No button "${name}"`)
  await button.trigger('click')
  await flushPromises()
}

// Proves the page of ADR 0041: what the server says about backups is shown, and nothing is restored without a yes.
describe('BackupsPage', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(now)
    sent = []
    reply = () => new Response(null, { status: 204 })
    state.value = { supported: true, backups: [today, yesterday], checkedAt: today.createdAt, failed: false, copiedAt: null, copyDue: true, atServer: true, drives: [] }
    vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
      if (url === '/api/timing/events') return json({ taps: [], devices: [], now: Date.now() })
      if (!init) return json(state.value)
      sent.push([init.method, url, typeof init.body === 'string' ? JSON.parse(init.body) : init.body])
      return reply()
    }))
  })
  afterEach(() => {
    vi.useRealTimers()
    document.body.innerHTML = ''
  })

  it('lists the backups with day, size and download', async () => {
    const page = await open()

    const rows = page.findAll('tbody tr')
    expect(rows.map((row) => row.findAll('td').slice(0, 2).map((cell) => cell.text()))).toEqual([['heute, 09:07', '2,4 MB'], ['gestern, 18:42', '0,1 MB']])
    expect(rows[1]!.get('a').attributes()).toMatchObject({ href: `/api/backups/${yesterday.name}`, download: '', 'aria-label': 'Sicherung von gestern, 18:42 herunterladen' })
    expect(page.text()).toContain('heute, 09:07, geprüft.')
    expect(page.text()).not.toContain('Seitdem unverändert')
  })

  // Restoring backs up first, so two within a minute are common, and only one of them is the state from before.
  it('tells backups of the same minute apart', async () => {
    state.value.backups = [{ ...today, name: 'later', createdAt: today.createdAt + 41_000 }, today, yesterday]
    const page = await open()

    expect(page.findAll('.when').map((cell) => cell.text())).toEqual(['heute, 09:07:41', 'heute, 09:07:00', 'gestern, 18:42'])
  })

  it('says that nothing has changed since an older backup', async () => {
    state.value.checkedAt = now
    expect((await open()).text()).toContain('Seitdem unverändert, zuletzt verglichen heute, 10:00.')
  })

  it('backs up on a click and shows the new backup', async () => {
    const page = await open()
    reply = () => {
      state.value.backups = [{ ...today, name: 'new', createdAt: now }, today, yesterday]
      return new Response(null, { status: 204 })
    }

    await click(page, 'Jetzt sichern')

    expect(sent).toEqual([['POST', '/api/backups', undefined]])
    expect(page.findAll('tbody tr')).toHaveLength(3)
    expect(page.get('[role="status"]').text()).toBe('Gesichert und geprüft.')
    await click(page, 'Meldung schließen')
    expect(page.get('[role="status"]').text()).toBe('')
  })

  // Whoever clicks the first row right after the message must get the backup it speaks of, not the one before.
  it('says that a backup was made only once the list shows it', async () => {
    const page = await open()
    let answer = () => {}
    reply = () => {
      state.value.backups = [{ ...today, name: 'new', createdAt: now }, today, yesterday]
      // The next request is the list after the backup; it takes as long as the test wants.
      vi.mocked(fetch).mockImplementationOnce(() => new Promise((resolve) => (answer = () => resolve(json(state.value)))))
      return new Response(null, { status: 204 })
    }

    await click(page, 'Jetzt sichern')
    expect(page.findAll('tbody tr')).toHaveLength(2)
    expect(page.get('[role="status"]').text()).toBe('')

    answer()
    await flushPromises()
    expect(page.findAll('tbody tr')).toHaveLength(3)
    expect(page.get('[role="status"]').text()).toBe('Gesichert und geprüft.')
  })

  it('lets the mark run in once a backup or a restore has worked, and only then', async () => {
    state.value.drives = [stick]
    const page = await open()
    const before = markRuns.value
    await click(page, 'Auf Stick kopieren')
    reply = () => json({}, 500)
    await click(page, 'Jetzt sichern')
    expect(markRuns.value).toBe(before)

    reply = () => new Response(null, { status: 204 })
    await click(page, 'Jetzt sichern')
    expect(markRuns.value).toBe(before + 1)
    await click(page, 'Stand von gestern, 18:42 wiederherstellen')
    expect(markRuns.value).toBe(before + 1)
    await page.get('dialog button.primary').trigger('click')
    await flushPromises()
    expect(markRuns.value).toBe(before + 2)
  })

  it('locks the buttons while something is running', async () => {
    const page = await open()
    let finish = () => {}
    vi.mocked(fetch).mockImplementationOnce(() => new Promise((resolve) => (finish = () => resolve(new Response(null, { status: 204 })))))

    await click(page, 'Jetzt sichern')

    expect(page.findAll('.rows button, tbody button').every((b) => b.attributes('disabled') !== undefined)).toBe(true)
    finish()
    await flushPromises()
    expect(page.findAll('.rows button, tbody button').some((b) => b.attributes('disabled') !== undefined)).toBe(false)
  })

  it('finds a USB drive that is plugged in while the page is open, and copies to it', async () => {
    const page = await open()
    expect(page.text()).toContain('Zum Kopieren einen Stick anstecken.')
    state.value.drives = [stick]
    await vi.advanceTimersByTimeAsync(5000)

    await click(page, 'Auf Stick kopieren')

    expect(sent).toEqual([['POST', '/api/backups/copy', { root: 'E:\\' }]])
    expect(page.get('[role="status"]').text()).toContain('Auf VEREIN (E:) kopiert')
    expect(page.find('select').exists()).toBe(false)
  })

  it('asks which drive if there are several', async () => {
    state.value.drives = [stick, other]
    const page = await open()
    expect(page.findAll('option').map((o) => o.text())).toEqual(['VEREIN (E:)', 'F:\\'])

    await page.get('select').setValue('F:\\')
    await click(page, 'Auf Stick kopieren')

    expect(sent).toEqual([['POST', '/api/backups/copy', { root: 'F:\\' }]])
  })

  // The drive is at the laptop, not at the tablet somebody opened the page on.
  it('offers no copy on another computer', async () => {
    state.value.atServer = false
    const page = await open()

    expect(page.text()).toContain('Kopieren geht nur an dem Computer')
    expect(page.text()).not.toContain('Auf Stick kopieren')
  })

  it('restores only after a yes', async () => {
    const page = await open()
    await click(page, 'Stand von gestern, 18:42 wiederherstellen')
    const dialog = page.get('dialog')
    expect((dialog.element as HTMLDialogElement).open).toBe(true)
    expect(dialog.text()).toContain('Stand „gestern, 18:42“ wiederherstellen?')
    // Whoever only wants the devices back must not lose the registrations of the day unaware.
    expect(dialog.text()).toContain('Auch Meldungen, Startnummern und Ergebnisse gehen auf diesen Stand zurück.')
    // Whoever disconnected a lost phone has to know that it is back.
    expect(dialog.text()).toContain('haben danach wieder Zugang, und der QR-Code von damals gilt wieder')
    await click(page, 'Abbrechen')
    expect((dialog.element as HTMLDialogElement).open).toBe(false)
    expect(sent).toEqual([])

    await click(page, 'Stand von gestern, 18:42 wiederherstellen')
    await dialog.get('button.primary').trigger('click')
    await flushPromises()

    expect(sent).toEqual([['POST', '/api/backups/restore', { name: yesterday.name }]])
    // Outside this page, because the page goes away with the session.
    expect(useWarning().value).toBe('Stand „gestern, 18:42“ ist wiederhergestellt. Melde dich neu an.')
  })

  // The browser tells that a dialog was closed only some time after Escape. Who opens it again before that must not end up with
  // a button that does nothing.
  it('restores also if the last closing is told only after the dialog was opened again', async () => {
    const page = await open()
    await click(page, 'Stand von heute, 09:07 wiederherstellen')
    const dialog = page.get('dialog')
    ;(dialog.element as HTMLDialogElement).open = false
    await click(page, 'Stand von gestern, 18:42 wiederherstellen')
    await dialog.trigger('close')

    expect(dialog.text()).toContain('Stand „gestern, 18:42“ wiederherstellen?')
    await dialog.get('button.primary').trigger('click')
    await flushPromises()

    expect(sent).toEqual([['POST', '/api/backups/restore', { name: yesterday.name }]])
  })

  it.each([
    [409, { reason: 'Invalid' }, 'Diese Datei ist keine Sicherung'],
    [409, { reason: 'Newer' }, 'Bitte zuerst RunnersDesk aktualisieren'],
    [409, { reason: 'Busy' }, 'Die Daten werden gerade benutzt'],
    [500, {}, 'Der bisherige Stand gilt weiter'],
  ])('restores a file and says why it does not work: %i %j', async (status, body, text) => {
    const page = await open()
    const file = new File(['x'], 'vom Stick.db.gz')
    const input = page.get('input[type="file"]')
    Object.defineProperty(input.element, 'files', { value: [file] })
    await input.trigger('change')
    await flushPromises()
    expect(page.get('dialog').text()).toContain('vom Stick.db.gz')
    reply = () => json(body, status)

    await page.get('dialog button.primary').trigger('click')
    await flushPromises()

    expect(sent).toEqual([['PUT', '/api/backups/restore', file]])
    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(page.get('[role="status"]').text()).toBe('')
  })

  // The button can be far down in the list, and the message is at the top.
  it('shows the message about a failure even if the page is scrolled down', async () => {
    const shown = vi.spyOn(Element.prototype, 'scrollIntoView')
    const page = await open()
    reply = () => json({ reason: 'Damaged' }, 409)
    await click(page, 'Jetzt sichern')
    expect(shown.mock.contexts).toEqual([page.get('[role="alert"]').element])
    shown.mockRestore()
  })

  it('hands out all data on a server whose operator makes the backups', async () => {
    state.value = { supported: false, backups: [], drives: [] }
    const created = vi.fn((_: Blob) => 'blob:x')
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: created, revokeObjectURL: () => {} }))
    const saved = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    const page = await open()
    expect(page.text()).toContain('Dort sichert sie der Betreiber.')
    expect(page.text()).not.toContain('Jetzt sichern')
    let answer = () => {}
    const headers = { 'Content-Disposition': 'attachment; filename=runnersdesk-20261224-100000.db.gz; filename*=UTF-8\'\'runnersdesk-20261224-100000.db.gz' }
    vi.mocked(fetch).mockImplementationOnce(() => new Promise((resolve) => (answer = () => resolve(new Response('data', { headers })))))

    await click(page, 'Alle Daten herunterladen')

    expect(vi.mocked(fetch).mock.lastCall![0]).toBe('/api/backups/export')
    expect(page.get('button.primary').text()).toBe('Wird zusammengestellt …')
    expect(page.get('button.primary').attributes('disabled')).toBeDefined()
    answer()
    await flushPromises()

    expect((saved.mock.contexts[0] as HTMLAnchorElement).download).toBe('runnersdesk-20261224-100000.db.gz')
    expect(await created.mock.calls[0]![0].text()).toBe('data')
    expect(page.get('[role="status"]').text()).toContain('„runnersdesk-20261224-100000.db.gz“ ist erstellt')
    expect(page.get('button.primary').attributes('disabled')).toBeUndefined()
    saved.mockRestore()
  })

  it('says that the file with all data could not be made, until it works', async () => {
    state.value = { supported: false, backups: [], drives: [] }
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:x', revokeObjectURL: () => {} }))
    const saved = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    const page = await open()
    vi.mocked(fetch).mockResolvedValueOnce(new Response(null, { status: 500 }))

    await click(page, 'Alle Daten herunterladen')
    expect(page.get('[role="alert"]').text()).toContain('konnte nicht erstellt werden')
    expect(saved).not.toHaveBeenCalled()

    await click(page, 'Alle Daten herunterladen')
    expect(page.find('[role="alert"]').exists()).toBe(false)
    expect(saved).toHaveBeenCalledOnce()
    saved.mockRestore()
  })

  it('says that the last backup failed', async () => {
    state.value.failed = true
    expect((await open()).get('.rows').text()).toContain('Fehlgeschlagen. Vielleicht ist die Festplatte voll.')
  })
})
