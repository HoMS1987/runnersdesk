import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { encode } from 'uqr'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import JoinCode from './JoinCode.vue'

// Test data only: addresses from the ranges reserved for documentation.
const view = {
  code: 'K7QF2M9XPT',
  port: 5080,
  addresses: [
    { network: 'Ethernet', address: '192.0.2.10', hasGateway: true },
    { network: 'WLAN', address: '192.0.2.20', hasGateway: true },
  ],
}
const local = { hostname: 'localhost', origin: 'http://localhost:5080' }

const json = (body: unknown, status = 200) => Promise.resolve(new Response(JSON.stringify(body), { status }))

/** The SVG path a QR code with this text must have, built from the library's plain matrix. */
function pathOf(text: string): string {
  const { data } = encode(text, { ecc: 'M', border: 4 })
  return data.map((row, y) => row.map((dark, x) => (dark ? `M${x} ${y}h1v1h-1z` : '')).join('')).join('')
}

// Proves the QR code part of the laptop page: what the code contains, which address it uses, and replacing it.
describe('JoinCode', () => {
  let wrapper: VueWrapper | undefined

  beforeEach(() => vi.useFakeTimers())
  afterEach(() => {
    wrapper?.unmount()
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  async function open(page: Pick<Location, 'hostname' | 'origin'>, fetch = vi.fn((_url: string, _init?: RequestInit) => json(view))) {
    vi.stubGlobal('fetch', fetch)
    wrapper = mount(JoinCode, { props: { page } })
    await flushPromises()
    return { wrapper, fetch }
  }

  it('uses the address the page was opened with, also over HTTPS', async () => {
    const { wrapper } = await open({ hostname: 'laufbuero.example', origin: 'https://laufbuero.example' })
    expect(wrapper.get('svg path').attributes('d')).toBe(pathOf('https://laufbuero.example/t/#c=K7QF2M9XPT'))
    expect(wrapper.text()).toContain('https://laufbuero.example/t/')
    expect(wrapper.text()).toContain('K7QF2-M9XPT')
    expect(wrapper.find('select').exists()).toBe(false)
  })

  it.each(['localhost', '127.0.0.1', '[::1]'])('offers the addresses of the computer when opened as %s', async (hostname) => {
    const { wrapper } = await open({ hostname, origin: `http://${hostname}:5080` })
    expect(wrapper.get('svg path').attributes('d')).toBe(pathOf('http://192.0.2.10:5080/t/#c=K7QF2M9XPT'))
    expect(wrapper.text()).toContain('192.0.2.10:5080/t/')

    await wrapper.get('select').setValue('192.0.2.20')

    expect(wrapper.get('svg path').attributes('d')).toBe(pathOf('http://192.0.2.20:5080/t/#c=K7QF2M9XPT'))
  })

  it('follows a change of network and forgets an address that is gone', async () => {
    let current = view
    const { wrapper } = await open(local, vi.fn(() => json(current)))
    await wrapper.get('select').setValue('192.0.2.20')

    current = { ...view, addresses: [{ network: 'Hotspot', address: '198.51.100.1', hasGateway: false }] }
    window.dispatchEvent(new Event('focus'))
    await flushPromises()

    expect(wrapper.text()).toContain('198.51.100.1:5080/t/')
    expect(wrapper.find('select').exists()).toBe(false)
  })

  it('says so when the computer is in no network', async () => {
    const { wrapper } = await open(local, vi.fn(() => json({ ...view, addresses: [] })))
    expect(wrapper.get('[role="alert"]').text()).toContain('Kein Netzwerk')
    expect(wrapper.find('svg').exists()).toBe(false)
  })

  it('replaces the code', async () => {
    const { wrapper } = await open(local, vi.fn((_url, init) => json(init?.method === 'POST' ? { ...view, code: 'ABCDE23456' } : view)))
    await wrapper.get('button').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('ABCDE-23456')
    expect(wrapper.get('svg path').attributes('d')).toBe(pathOf('http://192.0.2.10:5080/t/#c=ABCDE23456'))
  })

  // Loading goes on by itself, replacing does not. Without a word the old code would look like the new one.
  it('says that replacing the code has failed until it works', async () => {
    let status = 500
    const { wrapper } = await open(local, vi.fn((_url, init) => (init?.method === 'POST' ? json({ ...view, code: 'ABCDE23456' }, status) : json(view))))
    await wrapper.get('button').trigger('click')
    await vi.advanceTimersByTimeAsync(5000)
    expect(wrapper.text()).toContain('K7QF2-M9XPT')
    expect(wrapper.get('[role="alert"]').text()).toContain('vielleicht gilt noch der bisherige Code')

    status = 200
    await wrapper.get('button').trigger('click')
    await flushPromises()
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
    expect(wrapper.text()).toContain('ABCDE-23456')
  })

  // Somebody comes back to the window and replaces the code at once. The answer from before the change must not bring the old one back.
  it('keeps the new code when an older answer arrives late', async () => {
    const late: ((response: Response) => void)[] = []
    let slow = false
    const { wrapper } = await open(local, vi.fn((_, init) => {
      if (init?.method === 'POST') return json({ ...view, code: 'ABCDE23456' })
      return slow ? new Promise<Response>((resolve) => late.push(resolve)) : json(view)
    }))
    slow = true
    window.dispatchEvent(new Event('focus'))
    await wrapper.get('button').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('ABCDE-23456')

    late[0]!(await json(view))
    await flushPromises()
    expect(wrapper.text()).toContain('ABCDE-23456')
  })

  it('tries again after a failure and stops when the page is gone', async () => {
    let status = 500
    const { wrapper, fetch } = await open(local, vi.fn(() => json(view, status)))
    expect(wrapper.get('[role="alert"]').text()).toContain('konnte nicht geladen werden')

    status = 200
    await vi.advanceTimersByTimeAsync(5000)
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
    expect(wrapper.text()).toContain('K7QF2-M9XPT')

    status = 500
    window.dispatchEvent(new Event('focus'))
    await flushPromises()
    wrapper.unmount()
    const calls = fetch.mock.calls.length
    await vi.advanceTimersByTimeAsync(20_000)
    expect(fetch).toHaveBeenCalledTimes(calls)
  })

  // A code nobody can use would look like a mistake of the phone.
  it('offers to let devices in instead of a code while Windows keeps them out', async () => {
    let network: () => Promise<Response> = () => json({ ...view, isBlocked: true })
    let answer: (response: Response) => void = () => {}
    const { wrapper, fetch } = await open(local, vi.fn((url, init) =>
      url === '/api/network-access' && init?.method === 'POST' ? new Promise<Response>((resolve) => (answer = resolve)) : network()))
    expect(wrapper.find('svg').exists()).toBe(false)
    expect(wrapper.text()).toContain('Windows lässt Handys und Tablets noch nicht')

    await wrapper.get('button').trigger('click')
    expect(wrapper.get('button').attributes('disabled')).toBeDefined()
    expect(wrapper.get('button').text()).toContain('Windows fragt gerade')
    answer(new Response(null, { status: 409 }))
    await flushPromises()
    expect(wrapper.get('[role="alert"]').text()).toContain('noch nicht zugelassen')
    expect(wrapper.get('button').attributes('disabled')).toBeUndefined()

    await wrapper.get('button').trigger('click')
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
    // The server changes over to the network: first it still says the old thing, then it is away for some seconds.
    answer(new Response(null, { status: 204 }))
    await flushPromises()
    network = () => Promise.reject(new TypeError('Failed to fetch'))
    window.dispatchEvent(new Event('focus'))
    await vi.advanceTimersByTimeAsync(5000)
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
    expect(wrapper.get('button').attributes('disabled')).toBeDefined()
    expect(wrapper.get('button').text()).toContain('Einen Moment')

    network = () => json({ ...view, isBlocked: false })
    await vi.advanceTimersByTimeAsync(1000)
    expect(wrapper.get('svg path').attributes('d')).toBe(pathOf('http://192.0.2.10:5080/t/#c=K7QF2M9XPT'))
    expect(fetch.mock.calls.filter(([url]) => url === '/api/network-access')).toHaveLength(2)
  })

  // The server says that it is open a moment before it changes over. A code shown then would lead nowhere for some seconds.
  it('waits a moment before it asks, and asks only once', async () => {
    const answers = [{ ...view, isBlocked: true }, { ...view, isBlocked: false }]
    const { wrapper } = await open(local, vi.fn((url) => {
      if (url === '/api/network-access') return Promise.resolve(new Response(null, { status: 204 }))
      const next = answers.shift()
      return next ? json(next) : Promise.reject(new TypeError('Failed to fetch'))
    }))

    await wrapper.get('button').trigger('click')
    await flushPromises()
    expect(wrapper.find('svg').exists()).toBe(false)
    expect(wrapper.get('button').text()).toContain('Einen Moment')
    await vi.advanceTimersByTimeAsync(1000)

    expect(wrapper.get('svg path').attributes('d')).toBe(pathOf('http://192.0.2.10:5080/t/#c=K7QF2M9XPT'))
    expect(wrapper.find('[role="alert"]').exists()).toBe(false)
  })

  it('says so if the server does not come back, and stops asking when the page is gone', async () => {
    const { wrapper, fetch } = await open(local, vi.fn((url) => (url === '/api/network-access' ? Promise.resolve(new Response(null, { status: 204 })) : json({ ...view, isBlocked: true }))))

    await wrapper.get('button').trigger('click')
    await vi.advanceTimersByTimeAsync(31_000)
    expect(wrapper.get('[role="alert"]').text()).toContain('noch nicht zugelassen')

    await wrapper.get('button').trigger('click')
    await flushPromises()
    wrapper.unmount()
    const calls = fetch.mock.calls.length
    await vi.advanceTimersByTimeAsync(31_000)
    expect(fetch).toHaveBeenCalledTimes(calls)
  })
})
