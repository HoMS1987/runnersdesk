import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { sessionKey } from '../session'
import RulesPage from './RulesPage.vue'

/** What the server answers; values that no page would show by accident. */
const rules = {
  minimumLength: 12, smallestMinimumLength: 9, largestMinimumLength: 64, requiredCharacters: ['Small', 'Special'],
  maximumAgeDays: 120, shortestMaximumAgeDays: 30, longestMaximumAgeDays: 3650, lockedMayConnect: false,
}
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
/** The bodies that were saved. */
let saved: unknown[]
const reload = vi.fn(() => Promise.resolve())

async function open(answer: object = rules, reply: () => Response = () => new Response(null, { status: 204 })) {
  vi.stubGlobal('fetch', vi.fn(async (_: string, init?: RequestInit) => {
    if (!init) return json(answer)
    saved.push(JSON.parse(init.body as string))
    return reply()
  }))
  const page = mount(RulesPage, { attachTo: document.body, global: { provide: { [sessionKey as symbol]: { session: ref(null), failed: ref(false), notice: ref(''), newPassword: ref(null), reload, can: () => true } } } })
  await flushPromises()
  return page
}
type Page = Awaited<ReturnType<typeof open>>

async function save(page: Page) {
  await page.get('form').trigger('submit')
  await flushPromises()
}
const field = (page: Page, id: string) => page.get<HTMLInputElement>(`#${id}`)
const kind = (page: Page, name: string) => page.get<HTMLInputElement>(`input[value="${name}"]`)

// Proves that the rules can be changed on the page and that a typing error never reaches the server.
describe('RulesPage', () => {
  beforeEach(() => {
    saved = []
    reload.mockClear()
  })

  it('shows the rules of the club and why they are not recommended', async () => {
    const page = await open()

    expect(field(page, 'minimum-length').element.value).toBe('12')
    expect(['Capital', 'Small', 'Digit', 'Special'].filter((name) => kind(page, name).element.checked)).toEqual(['Small', 'Special'])
    expect(field(page, 'changes').element.checked).toBe(true)
    expect(field(page, 'age').element.value).toBe('120')
    expect(field(page, 'locked-may-connect').element.checked).toBe(false)
    expect(page.text()).toContain('Weniger als 9 geht nicht')
    expect(page.text()).toContain('Länge schützt besser')
    expect(page.text()).toContain('nimmt meist einfachere Passwörter')
  })

  it('saves what was chosen and lets the field for new passwords follow', async () => {
    const page = await open()
    await field(page, 'minimum-length').setValue(' 20 ')
    await kind(page, 'Small').setValue(false)
    await kind(page, 'Digit').setValue(true)
    await field(page, 'age').setValue('90')
    await field(page, 'locked-may-connect').setValue(true)

    await save(page)

    expect(saved).toEqual([{ minimumLength: 20, requiredCharacters: ['Special', 'Digit'], maximumAgeDays: 90, lockedMayConnect: true }])
    expect(page.get('[role="status"]').text()).toBe('Gespeichert. Gilt ab jetzt.')
    expect(reload).toHaveBeenCalledOnce()
  })

  it('puts the cursor into the wrong field', async () => {
    const page = await open()
    await field(page, 'age').setValue('bald')

    await save(page)

    expect(saved).toEqual([])
    expect(document.activeElement).toBe(field(page, 'age').element)
    page.unmount()
  })

  it('says that a code somebody has seen goes on working when connecting is switched off', async () => {
    const page = await open({ ...rules, lockedMayConnect: true })
    expect(page.text()).not.toContain('fotografiert')

    await field(page, 'locked-may-connect').setValue(false)

    expect(page.text()).toContain('Wer den Code schon fotografiert hat')
  })

  it('asks for the time only with the regular change, and suggests a year', async () => {
    const page = await open({ ...rules, maximumAgeDays: null })
    expect(page.find('#age').exists()).toBe(false)
    await field(page, 'changes').setValue(true)
    expect(field(page, 'age').element.value).toBe('365')
    await save(page)

    // What is left in the field does not matter once it is switched off.
    await field(page, 'age').setValue('90')
    await field(page, 'changes').setValue(false)
    await save(page)

    const rest = { minimumLength: 12, requiredCharacters: ['Small', 'Special'], lockedMayConnect: false }
    expect(saved).toEqual([{ ...rest, maximumAgeDays: 365 }, { ...rest, maximumAgeDays: null }])
  })

  it.each([
    ['minimum-length', '8', 'Bitte eine ganze Zahl von 9 bis 64'],
    ['minimum-length', '65', 'Bitte eine ganze Zahl von 9 bis 64'],
    ['minimum-length', '', 'Bitte eine ganze Zahl von 9 bis 64'],
    ['age', '29', 'Bitte eine ganze Zahl von 30 bis 3.650'],
    ['age', '3651', 'Bitte eine ganze Zahl von 30 bis 3.650'],
    ['age', '1e2', 'Bitte eine ganze Zahl von 30 bis 3.650'],
  ])('does not save %s "%s"', async (id, text, message) => {
    const page = await open()
    await field(page, id).setValue(text)
    expect(page.text()).not.toContain('Bitte eine ganze Zahl')

    await save(page)

    expect(saved).toEqual([])
    expect(field(page, id).attributes('aria-invalid')).toBe('true')
    expect(page.get(`#${field(page, id).attributes('aria-describedby')}`).text()).toBe(message)
    expect(page.findAll('[aria-invalid="true"]')).toHaveLength(1)
  })

  it('says so if saving fails', async () => {
    const page = await open(rules, () => json({}, 500))

    await save(page)

    expect(page.get('[role="alert"]').text()).toContain('konnten nicht gespeichert werden')
    expect(page.get('[role="status"]').text()).toBe('')
  })

  it('offers another try if the rules cannot be loaded', async () => {
    const page = await open()
    vi.mocked(fetch).mockResolvedValueOnce(json({}, 503))
    const second = mount(RulesPage)
    await flushPromises()
    expect(second.find('form').exists()).toBe(false)
    expect(second.get('[role="alert"]').text()).toContain('konnten nicht geladen werden')

    await second.get('button').trigger('click')
    await flushPromises()

    expect(second.find('form').exists()).toBe(true)
    expect(second.find('[role="alert"]').exists()).toBe(false)
    page.unmount()
  })
})
