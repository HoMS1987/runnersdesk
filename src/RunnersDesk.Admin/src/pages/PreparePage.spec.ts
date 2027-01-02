import { enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { provideEvent, type EventView } from '../events'
import { createMemoryHistory, createRouter } from 'vue-router'
import { sessionKey, type Right } from '../session'
import PreparePage from './PreparePage.vue'

enableAutoUnmount(afterEach)

// Test data only; no real club or runner data.
const long = { id: 'r1', name: '10 km', distanceMeters: 10_000, plannedStart: '10:00:00', withoutScoring: false, entries: 2, ageClasses: null, certificateDesignId: null }
const small = { id: 'r2', name: 'Bambinilauf', distanceMeters: null, plannedStart: null, withoutScoring: true, entries: 0, ageClasses: null, certificateDesignId: null }
const autumn: EventView = {
  id: 'e1', name: 'Herbstlauf', day: '2027-10-09', location: 'Musterdorf', state: 'Planned', ageClasses: { key: 'DLV', name: 'DLV', source: 'Delivered' }, ageClassChoices: [{ key: 'DLV', name: 'DLV', source: 'Delivered' }, { key: 'WMA', name: 'WMA', source: 'Delivered' }], closedAt: null, isPractice: false, races: [long, small],
}
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

/** The event as the server has it. */
let stored: EventView
/** Every request that changes something, as `METHOD address`, with its body. */
let sent: [string, unknown][]
/** The answer to these requests; by default the server stores the values of an event. */
let reply: (request: string, body: Partial<EventView>) => Response | Promise<Response>
/** The status of GET /api/events/{id}. */
let loading: number
/** The open event; null after somebody has gone back to all events. */
const openId = ref<string | null>('e1')
/** What the frame says after the page has gone. */
const notice = ref('')
const warning = ref('')
const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })

async function open(rights: Right[] = ['SeeEvents', 'ManageEvents']) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (!init) return json(stored, loading)
    const body = init.body ? JSON.parse(init.body as string) : undefined
    sent.push([`${init.method} ${url}`, body])
    return reply(`${init.method} ${url}`, body)
  }))
  const session = { session: ref(null), failed: ref(false), notice, warning, newPassword: ref(null), reload: () => Promise.resolve(), can: (right: Right) => rights.includes(right) }
  // The frame around the page loads the event.
  const Frame = defineComponent({ setup: () => (provideEvent(() => openId.value ?? undefined), () => (openId.value ? h(PreparePage) : null)) })
  const page = mount(Frame, { attachTo: document.body, global: { plugins: [router], provide: { [sessionKey as symbol]: session }, stubs: { RouterLink: true } } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

const field = (page: Page, id: string) => page.get<HTMLInputElement>(`#${id}`)
const button = (page: Page, text: string) => page.findAll('button').find((b) => b.text() === text)
const change = (page: Page, name: string) => page.get(`button[aria-label="Ändern: ${name}"]`)
const isOpenDialog = (page: Page, title: string) => page.get<HTMLDialogElement>(`dialog[aria-labelledby="${title}"]`).element.open
const isOpen = (page: Page) => isOpenDialog(page, 'race-title')

/** Types into a field and leaves it, as a person does. */
async function type(page: Page, id: string, text: string) {
  await field(page, id).setValue(text)
  await field(page, id).trigger('change')
  await field(page, id).trigger('blur')
  await flushPromises()
}
async function submit(page: Page) {
  await page.get('dialog form').trigger('submit')
  await flushPromises()
}

// Proves that every field is saved by itself when somebody leaves it, that nothing wrong is sent, and that races can be managed.
describe('PreparePage', () => {
  beforeEach(() => {
    stored = structuredClone(autumn)
    sent = []
    loading = 200
    notice.value = warning.value = ''
    openId.value = 'e1'
    reply = (request, body) => {
      if (request.startsWith('PATCH')) Object.assign(stored, body)
      // Only the key comes in.
      const chosen = stored.ageClassChoices.find((choice) => choice.key === (body?.ageClasses as unknown))
      if (chosen) stored.ageClasses = chosen
      return new Response(null, { status: 204 })
    }
  })

  it('shows what is known about the event and its races', async () => {
    const page = await open()

    expect(['event-name', 'event-day', 'event-location', 'event-classes'].map((id) => field(page, id).element.value)).toEqual(['Herbstlauf', '2027-10-09', 'Musterdorf', 'DLV'])
    expect(page.findAll('tbody tr').map((row) => row.findAll('td').map((cell) => cell.text()))).toEqual([
      ['10 km', '10.000 m', '10:00', 'Gesamt, Geschlecht, Altersklasse', 'Ändern'],
      ['Bambinilauf', '', '', 'Ohne Wertung', 'Ändern'],
    ])
  })

  it.each([
    ['event-name', ' Winterlauf ', { name: 'Winterlauf' }, '„Name“ ist gespeichert.'],
    ['event-day', '2027-12-04', { day: '2027-12-04' }, '„Tag“ ist gespeichert.'],
    ['event-location', '', { location: '' }, '„Ort“ ist gespeichert.'],
    ['event-classes', 'WMA', { ageClasses: 'WMA' }, '„Altersklassen“ ist gespeichert.'],
  ])('saves %s alone, once, and says so', async (id, text, body, message) => {
    const page = await open()

    await type(page, id, text)

    expect(sent).toEqual([['PATCH /api/events/e1', body]])
    expect(page.get('[role="status"]').text()).toBe(message)
    expect(field(page, id).element.value).toBe(text.trim())
  })

  it('offers the age classes of the club first, and those only this event still has', async () => {
    stored.ageClassChoices = [...autumn.ageClassChoices, { key: 'o1', name: 'Walking', source: 'Own' }]
    stored.ageClasses = { key: 'kept', name: 'Alte Klassen', source: 'Kept' }
    const page = await open()
    const list = field(page, 'event-classes')
    expect(list.element.value).toBe('kept')
    expect(list.findAll('option').map((one) => one.text())).toEqual(['Alte Klassen (Stand dieser Veranstaltung)', 'Walking', 'DLV', 'WMA'])
    expect(list.findAll('optgroup').map((one) => one.attributes('label'))).toEqual(['Eigene', 'Mitgeliefert'])
  })

  it('shows the real age classes again when the chosen ones have been deleted', async () => {
    reply = () => {
      stored.ageClassChoices = stored.ageClassChoices.filter((choice) => choice.key !== 'WMA')
      return json({ reason: 'AgeClassesGone' }, 409)
    }
    const page = await open()
    await type(page, 'event-classes', 'WMA')
    expect(page.get('[role="alert"]').text()).toBe('Diese Altersklassen wurden inzwischen gelöscht. Bitte wähle andere.')
    expect(field(page, 'event-classes').element.value).toBe('DLV')
  })

  it('gives a race age classes of its own and takes them back', async () => {
    const own = { key: 'o1', name: 'Walking', source: 'Own' as const }
    stored.ageClassChoices = [own, ...autumn.ageClassChoices]
    stored.races = [{ ...long, ageClasses: own }, { ...small, ageClasses: own }]
    const page = await open()
    // Without scoring nobody gets one, so the table does not name them.
    expect(page.findAll('tbody tr').map((row) => row.text().includes('Altersklassen: Walking'))).toEqual([true, false])
    await change(page, 'Bambinilauf').trigger('click')
    expect(page.find('#race-classes').exists()).toBe(false)
    await change(page, '10 km').trigger('click')
    expect(field(page, 'race-classes').element.value).toBe('o1')
    expect(field(page, 'race-classes').get('option').text()).toBe('Wie die Veranstaltung (DLV)')
    await field(page, 'race-classes').setValue('')
    await submit(page)
    await change(page, '10 km').trigger('click')
    await field(page, 'race-classes').setValue('WMA')
    await submit(page)
    expect(sent.map(([, body]) => body)).toMatchObject([{ ageClasses: null, known: { ageClasses: 'o1' } }, { ageClasses: 'WMA', known: { ageClasses: 'o1' } }])
  })

  it('goes back to the age classes of the event when those of the race are gone', async () => {
    reply = () => {
      stored.ageClassChoices = stored.ageClassChoices.filter((choice) => choice.key !== 'WMA')
      return json({ reason: 'AgeClassesGone' }, 409)
    }
    const page = await open()
    await change(page, '10 km').trigger('click')
    await field(page, 'race-classes').setValue('WMA')
    await submit(page)
    expect(page.get('dialog [role="alert"]').text()).toBe('Diese Altersklassen wurden inzwischen gelöscht. Bitte wähle andere.')
    expect(field(page, 'race-classes').element.value).toBe('')
    expect(field(page, 'race-classes').text()).not.toContain('WMA')
    await submit(page)
    expect(sent.at(-1)![1]).toMatchObject({ ageClasses: null })
  })

  it('leads on to the registrations once there is a race, if the person may see them', async () => {
    const next = (page: Page) => page.find('router-link-stub[to="/events/e1/registrations"]').exists()
    expect(next(await open())).toBe(false)
    expect(next(await open(['SeeEvents', 'SeeRegistrations']))).toBe(true)
    stored.races = []
    expect(next(await open(['SeeEvents', 'SeeRegistrations']))).toBe(false)
  })

  it('sends nothing if nothing has changed', async () => {
    const page = await open()
    await type(page, 'event-name', 'Herbstlauf ')
    expect(sent).toEqual([])
  })

  it('does not take away the name and marks the field until there is one', async () => {
    const page = await open()

    await type(page, 'event-name', ' ')

    expect(sent).toEqual([])
    expect(field(page, 'event-name').attributes('aria-invalid')).toBe('true')
    expect(page.get('#event-name-hint').text()).toBe('Bitte einen Namen eintragen.')

    await type(page, 'event-name', 'Herbstlauf')
    expect(field(page, 'event-name').attributes('aria-invalid')).toBe('false')
  })

  // The field reports the years 0002, 0020 and 0202 on the way to 2027.
  it('waits for the whole year and complains only when somebody leaves the field', async () => {
    const page = await open()
    for (const day of ['0002-10-09', '0202-10-09']) {
      await field(page, 'event-day').setValue(day)
      await field(page, 'event-day').trigger('change')
    }
    await flushPromises()
    expect(sent).toEqual([])
    expect(page.find('#event-day-hint').exists()).toBe(false)

    await field(page, 'event-day').trigger('blur')
    expect(page.get('#event-day-hint').text()).toBe('Bitte einen vollständigen Tag eintragen.')

    await field(page, 'event-day').setValue('2028-10-07')
    await field(page, 'event-day').trigger('change')
    await flushPromises()
    expect(sent).toEqual([['PATCH /api/events/e1', { day: '2028-10-07' }]])
    expect(page.find('#event-day-hint').exists()).toBe(false)
  })

  it('leaves alone what somebody types into the next field while the first one is saved', async () => {
    let finish = () => {}
    reply = (_, body) => new Promise((resolve) => (finish = () => {
      Object.assign(stored, body, { ageClasses: { key: 'WMA', name: 'WMA', source: 'Delivered' } })
      resolve(new Response(null, { status: 204 }))
    }))
    const page = await open()
    await type(page, 'event-name', 'Winterlauf')
    await field(page, 'event-location').setValue('Beispiel')

    finish()
    await flushPromises()

    expect(field(page, 'event-location').element.value).toBe('Beispiel')
    // Somebody at another computer has changed this one.
    expect(field(page, 'event-classes').element.value).toBe('WMA')
  })

  it.each([
    [204, ''],
    [500, 'Das konnte nicht gespeichert werden. Bitte versuche es noch einmal.'],
  ])('stores what is still waiting after somebody has left (%i)', async (status, said) => {
    const finish: (() => void)[] = []
    reply = () => new Promise((resolve) => finish.push(() => resolve(new Response(null, { status: finish.length === 2 ? status : 204 }))))
    const page = await open()
    await type(page, 'event-name', 'Winterlauf')
    await type(page, 'event-location', 'Beispiel')
    openId.value = null
    await flushPromises()

    finish[0]()
    await flushPromises()
    finish[1]?.()
    await flushPromises()

    expect(sent).toEqual([['PATCH /api/events/e1', { name: 'Winterlauf' }], ['PATCH /api/events/e1', { location: 'Beispiel' }]])
    expect(warning.value).toBe(said)
  })

  it('stores two changes of one field in their order', async () => {
    const finish: (() => void)[] = []
    reply = (_, body) => new Promise((resolve) => finish.push(() => {
      Object.assign(stored, body)
      resolve(new Response(null, { status: 204 }))
    }))
    const page = await open()
    await type(page, 'event-name', 'Winterlauf')
    await type(page, 'event-name', 'Sommerlauf')
    expect(sent).toHaveLength(1)

    finish[0]()
    await flushPromises()
    finish[1]()
    await flushPromises()

    expect(sent.map(([, body]) => body)).toEqual([{ name: 'Winterlauf' }, { name: 'Sommerlauf' }])
    expect(field(page, 'event-name').element.value).toBe('Sommerlauf')
  })

  it('says so if saving fails, keeps the text and can save it later', async () => {
    const works = reply
    reply = () => json({}, 500)
    const page = await open()

    await type(page, 'event-name', 'Winterlauf')
    expect(page.get('[role="alert"]').text()).toContain('konnte nicht gespeichert werden')
    expect(page.get('[role="status"]').text()).toBe('')
    expect(field(page, 'event-name').element.value).toBe('Winterlauf')

    reply = works
    await type(page, 'event-name', 'Winterlauf')
    expect(stored.name).toBe('Winterlauf')
    expect(page.find('[role="alert"]').exists()).toBe(false)
  })

  it('locks the page if somebody has closed the event meanwhile', async () => {
    reply = () => {
      stored.state = 'Closed'
      return json({ reason: 'Closed' }, 409)
    }
    const page = await open()

    await type(page, 'event-location', 'Beispielstadt')

    expect(page.get('[role="alert"]').text()).toContain('inzwischen abgeschlossen')
    expect(page.get('.note').text()).toContain('ist abgeschlossen')
    expect(page.get<HTMLFieldSetElement>('fieldset').element.disabled).toBe(true)
  })

  it('only shows everything to somebody who may not change it, and says who can', async () => {
    const page = await open(['SeeEvents'])

    expect(page.get<HTMLFieldSetElement>('fieldset').element.disabled).toBe(true)
    expect(page.get('.note').text()).toContain('Vorbereiten macht die Vereinsverwaltung.')
    expect(page.findAll('tbody tr')).toHaveLength(2)
    expect(page.findAll('button')).toHaveLength(0)
  })

  it('adds a race', async () => {
    reply = (_, body) => {
      stored.races.push({ ...small, ...(body as object), id: 'r3', ageClasses: null })
      return new Response(null, { status: 204 })
    }
    const page = await open()
    await button(page, 'Wettbewerb hinzufügen')!.trigger('click')
    expect(button(page, 'Entfernen')).toBeUndefined()
    await field(page, 'race-name').setValue(' 5 km ')
    await field(page, 'race-distance').setValue('5.000')
    await field(page, 'race-start').setValue('10:15')

    await submit(page)

    expect(sent).toEqual([['POST /api/events/e1/races', { name: '5 km', distanceMeters: 5000, plannedStart: '10:15:00', withoutScoring: false, ageClasses: null, known: null }]])
    expect(isOpen(page)).toBe(false)
    expect(page.findAll('tbody tr')).toHaveLength(3)
    expect(page.get('[role="status"]').text()).toBe('„5 km“ ist gespeichert.')
  })

  it('changes a race and starts with its values, also after another one was open', async () => {
    const page = await open()
    await change(page, '10 km').trigger('click')
    expect([field(page, 'race-name'), field(page, 'race-distance'), field(page, 'race-start')].map((f) => f.element.value)).toEqual(['10 km', '10000', '10:00'])

    await change(page, 'Bambinilauf').trigger('click')
    expect([field(page, 'race-name'), field(page, 'race-distance'), field(page, 'race-start')].map((f) => f.element.value)).toEqual(['Bambinilauf', '', ''])
    expect(field(page, 'race-unscored').element.checked).toBe(true)
    await field(page, 'race-unscored').setValue(false)
    await submit(page)

    // With what the page has shown, so that the server notices a change at another computer.
    expect(sent).toEqual([
      [
        'PUT /api/events/e1/races/r2',
        {
          name: 'Bambinilauf',
          distanceMeters: null,
          plannedStart: null,
          withoutScoring: false,
          ageClasses: null,
          known: { name: 'Bambinilauf', distanceMeters: null, plannedStart: null, withoutScoring: true, ageClasses: null },
        },
      ],
    ])
  })

  it('loads the race again when somebody else has changed it', async () => {
    const page = await open()
    await change(page, '10 km').trigger('click')
    stored.races[0]!.distanceMeters = 9800
    reply = () => new Response(JSON.stringify({ reason: 'ChangedMeanwhile' }), { status: 409 })
    await submit(page)
    expect(page.get('dialog[open] [role="alert"]').text()).toContain('inzwischen an einem anderen Computer geändert')

    await change(page, '10 km').trigger('click')
    expect(field(page, 'race-distance').element.value).toBe('9800')
  })

  it.each([
    ['10 km', 10_000],
    ['21,0975 km', 21_098],
    ['1.5KM', 1500],
    ['400 m', 400],
    ['50 m', 50],
    ['100', 100],
    ["10'000", 10_000],
  ])('takes the distance "%s"', async (text, metres) => {
    const page = await open()
    await change(page, '10 km').trigger('click')
    await field(page, 'race-distance').setValue(text)
    await submit(page)
    expect(sent[0]![1]).toMatchObject({ distanceMeters: metres })
  })

  it('shows a very short distance with its unit, so that it can be saved again', async () => {
    stored.races[0]!.distanceMeters = 50
    const page = await open()
    await change(page, '10 km').trigger('click')
    expect(field(page, 'race-distance').element.value).toBe('50 m')
  })

  it.each([
    ['race-name', ' ', 'Bitte einen Namen eintragen.'],
    // Stored as 10 metres it would be in every list.
    ['race-distance', '10', 'Meinst du 10 km oder 10 m? Schreib die Einheit dazu.'],
    ['race-distance', '1001 km', 'Bitte höchstens 1.000.000 Meter eintragen, zum Beispiel 10000 oder 10 km.'],
    ['race-distance', '10,5', 'Bitte höchstens 1.000.000 Meter eintragen, zum Beispiel 10000 oder 10 km.'],
    ['race-distance', '0', 'Bitte höchstens 1.000.000 Meter eintragen, zum Beispiel 10000 oder 10 km.'],
    ['race-distance', '1000001', 'Bitte höchstens 1.000.000 Meter eintragen, zum Beispiel 10000 oder 10 km.'],
  ])('does not send a race with %s "%s"', async (id, text, message) => {
    const page = await open()
    await change(page, '10 km').trigger('click')
    await field(page, id).setValue(text)

    await submit(page)

    expect(sent).toEqual([])
    expect(isOpen(page)).toBe(true)
    expect(document.activeElement).toBe(field(page, id).element)
    expect(page.get(`#${field(page, id).attributes('aria-describedby')}`).text()).toBe(message)
  })

  // The field gives an empty text for "10:--", which would silently take the time away.
  it('asks for the rest of a start time that is only half there', async () => {
    const page = await open()
    await change(page, '10 km').trigger('click')
    Object.defineProperty(field(page, 'race-start').element, 'validity', { value: { badInput: true } })

    await submit(page)

    expect(sent).toEqual([])
    expect(page.get('#race-start-hint').text()).toBe('Bitte Stunde und Minute eintragen oder das Feld leeren.')
  })

  it('says why the server refuses a race, and keeps the dialog open', async () => {
    reply = () => json({ reason: 'NameTaken' }, 409)
    const page = await open()
    await change(page, 'Bambinilauf').trigger('click')
    await field(page, 'race-name').setValue('10km')

    await submit(page)

    expect(page.get('dialog [role="alert"]').text()).toContain('mit diesem Namen gibt es hier schon')
    expect(isOpen(page)).toBe(true)

    await change(page, 'Bambinilauf').trigger('click')
    expect(page.find('dialog [role="alert"]').exists()).toBe(false)
  })

  it('removes only a race without registrations and gives the focus to the button for adding', async () => {
    reply = () => {
      stored.races.pop()
      return new Response(null, { status: 204 })
    }
    const page = await open()
    await change(page, '10 km').trigger('click')
    expect(button(page, 'Entfernen')).toBeUndefined()
    expect(page.get('dialog').text()).toContain('es gibt schon 2 Meldungen')

    await change(page, 'Bambinilauf').trigger('click')
    await button(page, 'Entfernen')!.trigger('click')
    await flushPromises()

    expect(sent).toEqual([['DELETE /api/events/e1/races/r2', undefined]])
    expect(page.findAll('tbody tr')).toHaveLength(1)
    expect(page.get('[role="status"]').text()).toBe('„Bambinilauf“ ist entfernt.')
    expect(document.activeElement).toBe(button(page, 'Wettbewerb hinzufügen')!.element)
  })

  it.each([204, 404])('deletes an event without registrations after a question and leaves it (%i)', async (status) => {
    stored.races = [small]
    reply = () => new Response(null, { status })
    await router.push('/events/e1/prepare')
    const page = await open()
    await button(page, 'Veranstaltung löschen')!.trigger('click')
    expect(isOpenDialog(page, 'delete-title')).toBe(true)
    expect(page.get('#delete-title').text()).toBe('„Herbstlauf“ löschen?')
    expect(sent).toEqual([])

    await button(page, 'Löschen')!.trigger('click')
    await flushPromises()

    expect(sent).toEqual([['DELETE /api/events/e1', undefined]])
    expect(router.currentRoute.value.path).toBe('/events')
    expect(notice.value).toBe('„Herbstlauf“ ist gelöscht.')
  })

  it('does not offer to delete an event with registrations and says why', async () => {
    const page = await open()
    expect(button(page, 'Veranstaltung löschen')).toBeUndefined()
    expect(page.text()).toContain('lässt sich nicht löschen, denn es gibt schon 2 Meldungen')
  })

  it('says why the event was not deleted, and shows its new state after closing the question', async () => {
    stored.races = [structuredClone(small)]
    reply = () => {
      stored.races[0].entries = 1
      return json({ reason: 'HasEntries' }, 409)
    }
    await router.push('/events/e1/prepare')
    const page = await open()
    await button(page, 'Veranstaltung löschen')!.trigger('click')
    await button(page, 'Löschen')!.trigger('click')
    await flushPromises()

    expect(page.get('dialog [role="alert"]').text()).toContain('Inzwischen gibt es Meldungen')
    expect(button(page, 'Löschen')!.attributes('disabled')).toBeDefined()
    expect(router.currentRoute.value.path).toBe('/events/e1/prepare')
    expect(notice.value).toBe('')

    page.get<HTMLDialogElement>('dialog[aria-labelledby="delete-title"]').element.close()
    await flushPromises()
    expect(page.text()).toContain('denn es gibt schon 1 Meldung.')
  })

  it('can try again if deleting fails', async () => {
    stored.races = []
    reply = () => json({}, 500)
    const page = await open()
    await button(page, 'Veranstaltung löschen')!.trigger('click')
    await button(page, 'Löschen')!.trigger('click')
    await flushPromises()

    expect(page.get('dialog [role="alert"]').text()).toContain('konnte nicht gelöscht werden')
    expect(button(page, 'Löschen')!.attributes('disabled')).toBeUndefined()
  })

  it('asks for a first race', async () => {
    stored.races = []
    expect((await open()).text()).toContain('Noch kein Wettbewerb. Füge mindestens einen hinzu')
  })

  it('says that there is no such event and leads to the others', async () => {
    loading = 404
    const page = await open()
    expect(page.get('[role="alert"]').text()).toBe('Diese Veranstaltung gibt es nicht.')
    expect(page.find('router-link-stub[to="/events"]').exists()).toBe(true)
    expect(page.find('fieldset').exists()).toBe(false)
  })

  it('offers another try if the event cannot be loaded', async () => {
    loading = 503
    const page = await open()
    expect(page.get('[role="alert"]').text()).toContain('konnte nicht geladen werden')

    loading = 200
    await button(page, 'Noch einmal versuchen')!.trigger('click')
    await flushPromises()

    expect(field(page, 'event-name').element.value).toBe('Herbstlauf')
    expect(page.find('[role="alert"]').exists()).toBe(false)
  })
})
