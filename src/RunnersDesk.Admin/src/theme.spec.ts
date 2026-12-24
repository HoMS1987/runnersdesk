import { mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick } from 'vue'
import { applyStoredTheme, useTheme } from './theme'

/** A device whose design the test changes with `set`. */
function fakeDevice(dark: boolean) {
  const listeners = new Set<(event: { matches: boolean }) => void>()
  const query = {
    matches: dark,
    addEventListener: (_: string, listener: (event: { matches: boolean }) => void) => listeners.add(listener),
    removeEventListener: (_: string, listener: (event: { matches: boolean }) => void) => listeners.delete(listener),
  }
  vi.stubGlobal('matchMedia', () => query)
  return {
    listeners,
    set(matches: boolean) {
      query.matches = matches
      listeners.forEach((listener) => listener({ matches }))
    },
  }
}

/** A button like the one in the header; its text is the current design. */
const Button = defineComponent(() => {
  const { theme, toggle } = useTheme()
  return () => h('button', { onClick: toggle }, theme.value)
})

/** The storage of the browser. Newer versions of Node bring an unusable one of their own that hides the one of jsdom. */
function fakeStorage() {
  const items = new Map<string, string>()
  return {
    items,
    getItem: vi.fn((key: string) => items.get(key) ?? null),
    setItem: vi.fn((key: string, value: string) => void items.set(key, value)),
    removeItem: vi.fn((key: string) => void items.delete(key)),
  }
}

/** What style.css sees; undefined follows the device. */
const applied = () => document.documentElement.dataset.theme

// Proves ADR 0021: the interface follows the device until somebody chooses, and keeps the choice in this browser.
describe('theme', () => {
  const before = window.matchMedia
  let storage: ReturnType<typeof fakeStorage>
  beforeEach(() => {
    storage = fakeStorage()
    vi.stubGlobal('localStorage', storage)
  })
  afterEach(() => {
    vi.stubGlobal('matchMedia', before)
    delete document.documentElement.dataset.theme
  })

  it('follows the device, also when it changes while the page is open', async () => {
    const device = fakeDevice(false)
    applyStoredTheme()
    const button = mount(Button)
    expect(button.text()).toBe('light')

    device.set(true)
    await nextTick()

    expect(button.text()).toBe('dark')
    expect(applied()).toBeUndefined()
  })

  it.each([[false, 'dark'], [true, 'light']] as const)('keeps the choice against a device that is dark: %s', async (dark, chosen) => {
    const device = fakeDevice(dark)
    const button = mount(Button)
    await button.trigger('click')
    expect(button.text()).toBe(chosen)
    expect(applied()).toBe(chosen)

    // The next visit, with a device that changed twice meanwhile
    button.unmount()
    delete document.documentElement.dataset.theme
    applyStoredTheme()
    const later = mount(Button)
    device.set(!dark)
    device.set(dark)
    await nextTick()

    expect(applied()).toBe(chosen)
    expect(later.text()).toBe(chosen)
  })

  // Without this, one try of the button would end following the device for good.
  it('follows the device again after switching back', async () => {
    const device = fakeDevice(false)
    const button = mount(Button)
    await button.trigger('click')
    await button.trigger('click')
    expect(applied()).toBeUndefined()

    device.set(true)
    await nextTick()

    expect(button.text()).toBe('dark')
    expect(storage.items.size).toBe(0)
  })

  it('works without storage', async () => {
    fakeDevice(false)
    const blocked = () => {
      throw new DOMException('blocked')
    }
    storage.getItem.mockImplementation(blocked)
    storage.setItem.mockImplementation(blocked)
    applyStoredTheme()
    const button = mount(Button)

    await button.trigger('click')

    expect(button.text()).toBe('dark')
    expect(applied()).toBe('dark')
  })

  it('stops listening when the page is closed', () => {
    const device = fakeDevice(false)
    const button = mount(Button)
    expect(device.listeners.size).toBe(1)

    button.unmount()

    expect(device.listeners.size).toBe(0)
  })
})
