import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import ConnectedPhones from './ConnectedPhones.vue'
import type { DeviceView } from './phones'

/** A connected phone; test data only. */
function phone(number: number, over: Partial<DeviceView> = {}): DeviceView {
  return {
    deviceId: `01a29992-1111-7000-8000-00000000000${number}`,
    tapCount: 3,
    lastOffsetMs: null,
    lastRttMs: null,
    lastContactAt: 0,
    connected: true,
    number,
    name: null,
    kind: 'Android',
    ...over,
  }
}

// Proves renaming on the laptop; list, last contact and disconnecting are covered through TimingLive.
describe('ConnectedPhones', () => {
  let wrapper: VueWrapper | undefined
  afterEach(() => {
    wrapper?.unmount()
    vi.unstubAllGlobals()
  })

  /** Shows the phones and opens the field for the first one. */
  async function edit(devices: DeviceView[], status = 204) {
    const fetch = vi.fn(async (_url: string, _init?: RequestInit) => new Response(null, { status }))
    vi.stubGlobal('fetch', fetch)
    wrapper = mount(ConnectedPhones, { props: { devices, now: 0 }, attachTo: document.body })
    await wrapper.get('.rename').trigger('click')
    return { wrapper, fetch }
  }

  async function save(w: VueWrapper, name: string) {
    await w.get('input').setValue(name)
    await w.get('form').trigger('submit')
    await flushPromises()
  }

  it('saves the trimmed name for the number of the phone and closes the field', async () => {
    const { wrapper, fetch } = await edit([phone(4), phone(5)])
    expect((wrapper.get('input').element as HTMLInputElement).value).toBe('Gerät 4')
    expect(document.activeElement).toBe(wrapper.get('input').element)

    await save(wrapper, ' Ziel links ')

    expect(fetch).toHaveBeenCalledTimes(1)
    expect(fetch.mock.calls[0][0]).toBe('/api/timing/phones/4/name')
    expect(fetch.mock.calls[0][1]).toMatchObject({ method: 'PUT', body: JSON.stringify({ name: 'Ziel links' }) })
    expect(wrapper.find('form').exists()).toBe(false)
    expect(wrapper.emitted('changed')).toHaveLength(1)
  })

  // Otherwise "Gerät 4" would stay German when the page is English.
  it.each(['', '  ', 'gerät 4'])('brings the number back for the name %j', async (name) => {
    const { wrapper, fetch } = await edit([phone(4, { name: 'Ziel links' })])
    await save(wrapper, name)
    expect(fetch.mock.calls[0][1]!.body).toBe(JSON.stringify({ name: '' }))
  })

  it.each([
    ['ziel LINKS', phone(5, { name: 'Ziel links' })],
    ['Gerät 5', phone(5)],
    ['Ziel links', phone(5, { name: 'Ziel links', connected: false })],
  ])('refuses %j, because another phone is called that', async (name, other) => {
    const { wrapper, fetch } = await edit([phone(4), other])
    await save(wrapper, name)
    expect(fetch).not.toHaveBeenCalled()
    expect(wrapper.get('[role="alert"]').text()).toContain('So heißt schon ein anderes Gerät')
    expect(wrapper.find('form').exists()).toBe(true)
  })

  // On the iPhone two device ids can belong to one phone; it does not take its own name away.
  it('lets a phone keep its name when it appears twice', async () => {
    const { wrapper, fetch } = await edit([phone(4, { name: 'Ziel' }), phone(4, { deviceId: 'x', name: 'Ziel', connected: false })])
    await save(wrapper, 'Ziel')
    expect(fetch).toHaveBeenCalledTimes(1)
  })

  it('keeps the field with the text when saving fails', async () => {
    const { wrapper } = await edit([phone(4)], 500)
    await save(wrapper, 'Ziel links')
    expect(wrapper.get('[role="alert"]').text()).toContain('konnte nicht gespeichert werden')
    expect((wrapper.get('input').element as HTMLInputElement).value).toBe('Ziel links')
    expect(wrapper.emitted('changed')).toBeUndefined()
  })

  it('keeps what is being typed when new times arrive, and Escape leaves without saving', async () => {
    const { wrapper, fetch } = await edit([phone(4)])
    await wrapper.get('input').setValue('Ziel l')
    await wrapper.setProps({ devices: [phone(4, { tapCount: 9 })] })
    expect((wrapper.get('input').element as HTMLInputElement).value).toBe('Ziel l')
    await wrapper.get('input').trigger('keydown', { key: 'Escape' })
    expect(wrapper.find('form').exists()).toBe(false)
    expect(wrapper.text()).toContain('9 Zeiten')
    expect(fetch).not.toHaveBeenCalled()
  })
})
