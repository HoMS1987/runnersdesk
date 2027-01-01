import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { Participation, RunnerView } from '../runners'
import { sessionKey, type Right } from '../session'
import RunnerPage from './RunnerPage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real runner data.
const race = (over: Partial<Participation>): Participation => ({
  id: 'p1', eventId: 'e1', eventName: 'Herbstlauf 2026', day: '2026-10-10', raceName: '10 km', timeMs: 2_712_000, place: 12, ageClass: 'W35', ageClassPlace: 3, status: 'Regular', ...over,
})
const anna: RunnerView = {
  id: 'a', firstName: 'Anna', lastName: 'Muster', gender: 'Female', birthYear: 1987, birthDate: null, club: 'SV Musterdorf', town: 'Musterdorf', email: null, phone: '0355 1',
  agreedOn: null, hideName: false, version: 4, participations: [race({})], clubs: ['SV Musterdorf', 'TV Beispiel'],
}
/** What the page sends if nothing is changed. */
const unchanged = {
  firstName: 'Anna', lastName: 'Muster', birth: '1987', gender: 'Female', club: 'SV Musterdorf', town: 'Musterdorf', email: '', phone: '0355 1', agreed: false, hideName: false, version: 4,
}
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** The person as the server has them; null after deleting. */
let stored: RunnerView | null
/** Addresses of the PDFs somebody has asked for. */
let pdfs: string[]
/** Every request that changes something, as `METHOD address`, with its body. */
let sent: [string, Record<string, unknown> | undefined][]
/** The answers to these requests, first to last; afterwards everything works. */
let replies: (() => Response | Promise<Response>)[]
const notice = ref('')
const warning = ref('')

async function open(rights: Right[] = ['ManageRunners', 'DeleteRunners', 'ExportRunners']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (url.includes('data.pdf')) {
      pdfs.push(url)
      return new Response('%PDF')
    }
    if (!init) return stored ? json(stored) : new Response(null, { status: 404 })
    const body = init.body ? JSON.parse(init.body as string) : undefined
    sent.push([`${init.method} ${url}`, body])
    const reply = replies.shift()
    if (reply) return reply()
    // The server stores the values and counts the change.
    if (init.method === 'PUT') {
      const { birth, agreed, version: _, ...values } = body
      stored = { ...stored!, ...values, birthYear: Number(birth) || null, agreedOn: agreed ? '2027-01-01' : null, version: stored!.version + 1 }
    }
    return new Response(null, { status: 204 })
  }))
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/runners/:runner', component: RunnerPage }, { path: '/:rest(.*)*', component: { render: () => null } }],
  })
  await router.push('/runners/a')
  const session = { notice, warning, can: (right: Right) => rights.includes(right) }
  const page = mount({ template: '<RouterView />' }, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session } } })
  await flushPromises()
  return { page, router }
}
type Page = Awaited<ReturnType<typeof open>>['page']

const field = (page: Page, key: string) => page.get<HTMLInputElement>(`#runner-${key}`)
const button = (page: Page, text: string) => page.findAll('button').find((b) => b.text() === text)
/** Types into a field and leaves it, as a person does: `setValue` also triggers `change`. */
async function type(page: Page, key: string, text: string) {
  await field(page, key).setValue(text)
  await flushPromises()
}

// Proves that every field is saved by itself, that two computers do not overwrite each other, and that deleting warns before.
describe('RunnerPage', () => {
  beforeEach(() => {
    stored = structuredClone(anna)
    sent = []
    pdfs = []
    replies = []
    notice.value = warning.value = ''
  })

  it('shows what is known and the races', async () => {
    stored!.participations = [
      race({ id: 'p2', eventName: 'Osterlauf 2027', day: '2027-03-28', timeMs: null, place: null, ageClassPlace: null }),
      race({}),
      race({ id: 'p3', timeMs: null, place: null, ageClassPlace: null, status: 'DidNotFinish' }),
    ]
    const { page } = await open()
    expect(page.get('h1').text()).toBe('Anna Muster')
    expect(['firstName', 'birth', 'gender', 'club', 'phone', 'email'].map((key) => field(page, key).element.value)).toEqual(['Anna', '1987', 'Female', 'SV Musterdorf', '0355 1', ''])
    expect(page.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))).toEqual([
      ['Osterlauf 2027', '28.03.2027', '10 km', '', ''],
      ['Herbstlauf 2026', '10.10.2026', '10 km', '45:12', '12. gesamt, 3. in W35'],
      ['Herbstlauf 2026', '10.10.2026', '10 km', '', 'aufgegeben'],
    ])
  })

  it('saves each field by itself and builds on the version before', async () => {
    const { page } = await open()
    await type(page, 'phone', ' 0355 2 ')
    expect(sent).toEqual([['PUT /api/runners/a', { ...unchanged, phone: '0355 2' }]])
    expect(field(page, 'phone').element.value).toBe('0355 2')
    expect(page.get('[role="status"]').text()).toContain('„Telefon“ ist gespeichert.')

    await type(page, 'gender', '')
    expect(sent.at(-1)).toEqual(['PUT /api/runners/a', { ...unchanged, phone: '0355 2', gender: null, version: 5 }])
    // Leaving a field without a change sends nothing.
    await type(page, 'phone', '0355 2')
    expect(sent).toHaveLength(2)
  })

  it('sends two quick changes one after the other', async () => {
    const { page } = await open()
    await field(page, 'phone').setValue('1')
    await field(page, 'town').setValue('Neudorf')
    await flushPromises()
    expect(sent.map(([, body]) => [body!.phone, body!.town, body!.version])).toEqual([['1', 'Musterdorf', 4], ['1', 'Neudorf', 5]])
  })

  it('shows the day of the consent and takes it back', async () => {
    const { page } = await open()
    expect(page.get('#runner-agreed-hint').text()).toContain('Nicht zugestimmt.')
    await field(page, 'agreed').setValue(true)
    await flushPromises()
    expect(sent.at(-1)![1]).toEqual({ ...unchanged, agreed: true })
    expect(page.get('#runner-agreed-hint').text()).toBe('Zugestimmt am 01.01.2027. Bei euren nächsten Veranstaltungen schlägt RunnersDesk Anna Muster vor.')
    await field(page, 'agreed').setValue(false)
    await flushPromises()
    expect(sent.at(-1)![1]).toEqual({ ...unchanged, agreed: false, version: 5 })
  })

  it('says that somebody without a year of birth is not recognised', async () => {
    Object.assign(stored!, { agreedOn: '2026-10-10', birthYear: null })
    const { page } = await open()
    expect(page.get('#runner-agreed-hint').text()).toContain('Ohne Jahrgang')
  })

  it('keeps an empty name and a birth nobody can read away from the server', async () => {
    const { page } = await open()
    await type(page, 'lastName', ' ')
    expect(sent).toEqual([])
    expect(page.get('#runner-lastName-hint').text()).toBe('Bitte den Nachnamen eintragen.')
    await type(page, 'lastName', 'Muster')

    replies = [() => json({ reason: 'Birth' }, 422)]
    await type(page, 'birth', 'gestern')
    expect(page.get('#runner-birth-hint').text()).toContain('Bitte ein Jahr wie 1987')
    expect(field(page, 'birth').element.value).toBe('gestern')
  })

  it('stores a change on top of another one from another computer', async () => {
    const { page } = await open()
    replies = [() => {
      stored = { ...stored!, town: 'Neudorf', version: 5 }
      return json({ reason: 'ChangedMeanwhile' }, 409)
    }]
    await type(page, 'phone', '2')
    expect(sent.at(-1)![1]).toEqual({ ...unchanged, town: 'Neudorf', phone: '2', version: 5 })
    expect(field(page, 'town').element.value).toBe('Neudorf')
    expect(page.find('[role="alert"]').exists()).toBe(false)
  })

  it('does not overwrite the same field from another computer', async () => {
    const { page } = await open()
    replies = [() => {
      stored = { ...stored!, phone: '3', version: 5 }
      return json({ reason: 'ChangedMeanwhile' }, 409)
    }]
    await type(page, 'phone', '2')
    expect(sent).toHaveLength(1)
    expect(field(page, 'phone').element.value).toBe('3')
    expect(page.get('[role="alert"]').text()).toContain('„Telefon“ wurde inzwischen an einem anderen Computer geändert.')
  })

  it('says that saving failed, also after somebody has left', async () => {
    const { page, router } = await open()
    replies = [() => json({}, 500)]
    await type(page, 'phone', '2')
    expect(page.get('[role="alert"]').text()).toContain('konnte nicht gespeichert werden')
    expect(field(page, 'phone').element.value).toBe('2')

    let answer!: (response: Response) => void
    replies = [() => new Promise<Response>((resolve) => (answer = resolve))]
    await type(page, 'phone', '3')
    await router.push('/runners')
    answer(json({}, 500))
    await flushPromises()
    expect(warning.value).toContain('konnte nicht gespeichert werden')
  })

  it('shows the stored choice again if saving failed, but keeps what somebody has typed', async () => {
    const { page } = await open()
    const failed = () => new Response(null, { status: 500 })
    replies = [failed, failed, failed, failed]

    await field(page, 'agreed').setValue(true)
    await flushPromises()
    await field(page, 'hide').setValue(true)
    await flushPromises()
    await type(page, 'gender', 'Male')
    await type(page, 'town', 'Beispielstadt')

    expect(page.get('[role="alert"]').text()).toContain('konnte nicht gespeichert werden')
    expect(field(page, 'agreed').element.checked).toBe(false)
    expect(field(page, 'hide').element.checked).toBe(false)
    expect(field(page, 'gender').element.value).toBe('Female')
    expect(field(page, 'town').element.value).toBe('Beispielstadt')

    // The same click works once the server does.
    await field(page, 'agreed').setValue(true)
    await flushPromises()
    expect(stored!.agreedOn).toBe('2027-01-01')
    expect(field(page, 'agreed').element.checked).toBe(true)
  })

  it('warns what gets lost and deletes the person', async () => {
    stored!.participations = [race({ id: 'p2', eventName: 'Sommerlauf', day: '2999-06-01', timeMs: null }), race({ id: 'p4', eventName: 'Sommerlauf', day: '2999-06-01', timeMs: null }), race({})]
    const { page, router } = await open()
    await button(page, 'Daten löschen')!.trigger('click')
    expect(page.get<HTMLDialogElement>('dialog').element.open).toBe(true)
    expect(page.get('dialog').text()).toContain('In 3 Meldungen bleiben')
    expect(page.get('dialog').text()).toContain('Anna Muster ist noch gemeldet: Sommerlauf.')
    replies = [() => json({}, 500)]
    await button(page, 'Endgültig löschen')!.trigger('click')
    await flushPromises()
    expect(page.get('dialog [role="alert"]').text()).toContain('konnten nicht gelöscht werden')

    await button(page, 'Endgültig löschen')!.trigger('click')
    await flushPromises()
    expect(sent.at(-1)![0]).toBe('DELETE /api/runners/a')
    expect(router.currentRoute.value.path).toBe('/runners')
    expect(notice.value).toBe('Die Daten von Anna Muster sind gelöscht.')
  })

  it('gives out everything about the person as a PDF', async () => {
    const saved: string[] = []
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:pdf', revokeObjectURL: () => undefined }))
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      saved.push(this.download)
    })
    const { page } = await open()
    await button(page, 'Daten ausgeben')!.trigger('click')
    expect(page.get('dialog[open]').text()).toContain('Gib sie nur Anna Muster selbst.')
    await page.get('dialog[open] form').trigger('submit')
    await flushPromises()
    expect(pdfs).toEqual(['/api/runners/a/data.pdf?language=de'])
    expect(saved).toEqual(['Daten von Anna Muster.pdf'])
    expect(page.find('dialog[open]').exists()).toBe(false)
    vi.restoreAllMocks()
  })

  it('says who may delete', async () => {
    const { page } = await open(['ManageRunners'])
    expect(button(page, 'Daten löschen')).toBeUndefined()
    expect(button(page, 'Daten ausgeben')).toBeUndefined()
    expect(page.text()).toContain('Daten ausgeben und löschen kann nur die Vereinsverwaltung.')
  })

  it('says that the person is gone', async () => {
    stored = null
    const { page } = await open()
    expect(page.get('[role="alert"]').text()).toContain('Diese Person gibt es nicht mehr.')
    expect(page.find('input').exists()).toBe(false)
  })
})
