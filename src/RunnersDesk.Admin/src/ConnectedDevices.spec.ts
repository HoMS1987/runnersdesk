import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import ConnectedDevices from './ConnectedDevices.vue'
import type { DeviceView } from './devices'

/** A connected device; test data only. */
function device(number: number, over: Partial<DeviceView> = {}): DeviceView {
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
describe('ConnectedDevices', () => {
  let wrapper: VueWrapper | undefined
  afterEach(() => {
    wrapper?.unmount()
    vi.unstubAllGlobals()
  })

  /** Shows the devices and opens the field for the first one. */
  async function edit(devices: DeviceView[], status = 204) {
    const fetch = vi.fn(async (_url: string, _init?: RequestInit) => new Response(null, { status }))
    vi.stubGlobal('fetch', fetch)
    wrapper = mount(ConnectedDevices, { props: { devices, now: 0 }, attachTo: document.body })
    await wrapper.get('.rename').trigger('click')
    return { wrapper, fetch }
  }

  async function save(w: VueWrapper, name: string) {
    await w.get('input').setValue(name)
    await w.get('form').trigger('submit')
    await flushPromises()
  }

  it('saves the trimmed name for the number of the device and closes the field', async () => {
    const { wrapper, fetch } = await edit([device(4), device(5)])
    expect((wrapper.get('input').element as HTMLInputElement).value).toBe('Gerät 4')
    expect(document.activeElement).toBe(wrapper.get('input').element)

    await save(wrapper, ' Ziel links ')

    expect(fetch).toHaveBeenCalledTimes(1)
    expect(fetch.mock.calls[0][0]).toBe('/api/timing/devices/4/name')
    expect(fetch.mock.calls[0][1]).toMatchObject({ method: 'PUT', body: JSON.stringify({ name: 'Ziel links' }) })
    expect(wrapper.find('form').exists()).toBe(false)
    expect(wrapper.emitted('changed')).toHaveLength(1)
  })

  // Otherwise "Gerät 4" would stay German when the page is English.
  // The field goes away with everything in it, and the keyboard would start at the top of the page again (A-119).
  it.each<[string, (w: VueWrapper) => Promise<unknown>]>([
    ['saving', (w) => save(w, 'Ziel links')],
    ['cancelling', (w) => w.get('.cancel').trigger('click')],
    ['Escape', (w) => w.get('input').trigger('keydown', { key: 'Escape' })],
  ])('gives the focus back to the button of the same device after %s', async (_, end) => {
    const { wrapper } = await edit([device(4), device(5)])
    await wrapper.get('.cancel').trigger('click')
    await wrapper.findAll('.rename')[1].trigger('click')

    await end(wrapper)
    await flushPromises()

    expect(wrapper.find('form').exists()).toBe(false)
    expect(document.activeElement).toBe(wrapper.findAll('.rename')[1].element)
  })

  it('names the device in every button and keeps the focus in the list after disconnecting', async () => {
    vi.stubGlobal('confirm', () => true)
    const { wrapper } = await edit([device(4), device(5, { name: 'Ziel links' })])
    await wrapper.get('.cancel').trigger('click')
    // The visible word comes first, so that somebody who speaks to the computer can say it.
    expect(wrapper.findAll('button').map((button) => button.attributes('aria-label'))).toEqual(['Umbenennen: Gerät 4', 'Trennen: Gerät 4', 'Umbenennen: Ziel links', 'Trennen: Ziel links'])

    await wrapper.get('.disconnect').trigger('click')
    await flushPromises()

    expect(document.activeElement).toBe(wrapper.get('h2').element)
  })

  it.each(['', '  ', 'gerät 4'])('brings the number back for the name %j', async (name) => {
    const { wrapper, fetch } = await edit([device(4, { name: 'Ziel links' })])
    await save(wrapper, name)
    expect(fetch.mock.calls[0][1]!.body).toBe(JSON.stringify({ name: '' }))
  })

  it.each([
    ['ziel LINKS', device(5, { name: 'Ziel links' })],
    ['Gerät 5', device(5)],
    ['Ziel links', device(5, { name: 'Ziel links', connected: false })],
  ])('refuses %j, because another device is called that', async (name, other) => {
    const { wrapper, fetch } = await edit([device(4), other])
    await save(wrapper, name)
    expect(fetch).not.toHaveBeenCalled()
    expect(wrapper.get('[role="alert"]').text()).toContain('So heißt schon ein anderes Gerät')
    expect(wrapper.find('form').exists()).toBe(true)
  })

  // On the iPhone two device ids can belong to one device; it does not take its own name away.
  it('lets a device keep its name when it appears twice', async () => {
    const { wrapper, fetch } = await edit([device(4, { name: 'Ziel' }), device(4, { deviceId: 'x', name: 'Ziel', connected: false })])
    await save(wrapper, 'Ziel')
    expect(fetch).toHaveBeenCalledTimes(1)
  })

  // Browser and app on one phone, the app being the one in use now.
  it('shows two ids with one number as one device and keeps others apart', async () => {
    const browser = device(4, { deviceId: 'browser', tapCount: 2, lastContactAt: 0 })
    const app = device(4, { deviceId: 'app', tapCount: 5, lastContactAt: 60_000 })
    const old = device(5, { deviceId: 'old', connected: false })
    const unnumbered = ['x', 'y'].map((deviceId) => device(1, { deviceId, number: null, tapCount: 1 }))
    wrapper = mount(ConnectedDevices, { props: { devices: [app, browser, old, ...unnumbered], now: 60_000 } })
    expect(wrapper.findAll('li').map((li) => li.text())).toEqual([
      expect.stringContaining('Gerät 4 Android, 7 Zeiten, gerade eben'),
      expect.stringContaining('1 Zeit,'),
      expect.stringContaining('1 Zeit,'),
    ])
  })

  it('counts a device as connected if one of its ids is', () => {
    const devices = [device(4, { deviceId: 'a', connected: false, lastContactAt: 5 }), device(4, { deviceId: 'b' })]
    wrapper = mount(ConnectedDevices, { props: { devices, now: 5 } })
    expect(wrapper.findAll('li')).toHaveLength(1)
  })

  it('keeps the field with the text when saving fails', async () => {
    const { wrapper } = await edit([device(4)], 500)
    await save(wrapper, 'Ziel links')
    expect(wrapper.get('[role="alert"]').text()).toContain('konnte nicht gespeichert werden')
    expect((wrapper.get('input').element as HTMLInputElement).value).toBe('Ziel links')
    expect(wrapper.emitted('changed')).toBeUndefined()
  })

  it('keeps what is being typed when new times arrive, and Escape leaves without saving', async () => {
    const { wrapper, fetch } = await edit([device(4)])
    await wrapper.get('input').setValue('Ziel l')
    await wrapper.setProps({ devices: [device(4, { tapCount: 9 })] })
    expect((wrapper.get('input').element as HTMLInputElement).value).toBe('Ziel l')
    await wrapper.get('input').trigger('keydown', { key: 'Escape' })
    expect(wrapper.find('form').exists()).toBe(false)
    expect(wrapper.text()).toContain('9 Zeiten')
    expect(fetch).not.toHaveBeenCalled()
  })
})
