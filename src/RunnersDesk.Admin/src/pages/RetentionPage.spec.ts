import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { provideBackups } from '../backups'
import RetentionPage from './RetentionPage.vue'

const limits = { keepDays: 45, maxMegabytes: 700, keepDaysLimit: 3650, maxMegabytesLimit: 1_000_000, fixed: false }
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
/** The bodies that were saved. */
let saved: unknown[]

async function open(answer: object = limits, reply: () => Response = () => new Response(null, { status: 204 })) {
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    if (init) {
      saved.push(JSON.parse(init.body as string))
      return reply()
    }
    return url === '/api/backups/limits'
      ? json(answer)
      : json({ supported: true, backups: [{ name: 'a', createdAt: 2, size: 2_400_000 }, { name: 'b', createdAt: 1, size: 1_100_000 }], drives: [] })
  }))
  const page = mount(defineComponent(() => {
    provideBackups(() => true)
    return () => h(RetentionPage)
  }), { attachTo: document.body })
  await flushPromises()
  return page
}

// Proves that the limits can be changed on the page and that a typing error never reaches the server.
describe('RetentionPage', () => {
  beforeEach(() => (saved = []))

  it('shows the limits and the space in use', async () => {
    const page = await open()

    expect(page.findAll('input').map((i) => i.element.value)).toEqual(['45', '700'])
    expect(page.text()).toContain('3,5 MB')
  })

  it('saves both values', async () => {
    const page = await open()
    await page.get('#keepDays').setValue(' 60 ')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(saved).toEqual([{ keepDays: 60, maxMegabytes: 700 }])
    expect(page.get('[role="status"]').text()).toBe('Gespeichert. Gilt ab der nächsten Sicherung.')
  })

  it.each(['', '0', '-3', '1,5', '1e3', '3651'])('does not save "%s" days', async (text) => {
    const page = await open()
    const field = page.get('#keepDays')
    await field.setValue(text)
    expect(field.attributes('aria-invalid')).toBe('false')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(saved).toEqual([])
    expect(field.attributes('aria-invalid')).toBe('true')
    expect(page.get(`#${field.attributes('aria-describedby')}`).text()).toBe('Bitte eine ganze Zahl von 1 bis 3.650')
    expect(page.get('#maxMegabytes').attributes('aria-invalid')).toBe('false')
  })

  // The first field is right, so going to just any field would not do.
  it('puts the cursor into the wrong field', async () => {
    const page = await open()
    await page.get('#maxMegabytes').setValue('viel')

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(document.activeElement).toBe(page.get('#maxMegabytes').element)
    page.unmount()
  })

  it.each([
    [() => json({ reason: 'SettingsFile' }, 409), 'Die Datei runnersdesk.toml lässt sich nicht von hier aus ändern'],
    [() => json({ reason: 'Fixed' }, 409), 'Diese Werte hat der Betreiber festgelegt'],
    [() => json({}, 500), 'Die Werte konnten nicht gespeichert werden'],
  ])('says why saving does not work', async (reply, text) => {
    const page = await open(limits, reply)

    await page.get('form').trigger('submit')
    await flushPromises()

    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(page.get('[role="status"]').text()).toBe('')
  })

  it('only shows values the operator has set', async () => {
    const page = await open({ ...limits, fixed: true })

    expect(page.text()).toContain('45 Tage')
    expect(page.find('input').exists()).toBe(false)
    expect(page.find('button[type="submit"]').exists()).toBe(false)
  })
})
