import { enableAutoUnmount, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'
import StatusMessage from './StatusMessage.vue'

enableAutoUnmount(afterEach)

const short = 'Kim ist gespeichert.'
/** Opens the component with a text and keeps what it says about that text, as a page with `v-model` does. */
function open(text: string, stays = false) {
  const message = mount(StatusMessage, {
    props: { modelValue: text, stays, 'onUpdate:modelValue': (value: string) => message.setProps({ modelValue: value }) },
  })
  return message
}
/** Lets time pass and waits until the page shows the result. */
async function pass(ms: number) {
  vi.advanceTimersByTime(ms)
  await nextTick()
}

// Proves that a message goes away by itself, but not before it can be read and not while somebody is at it.
describe('StatusMessage', () => {
  beforeEach(() => void vi.useFakeTimers())
  afterEach(() => void vi.useRealTimers())

  it('goes away after a few seconds', async () => {
    const message = open(short)
    await pass(5500)
    expect(message.text()).toBe(short)
    await pass(200)
    expect(message.text()).toBe('')
    // A screen reader notices the next one only in an element that is still there.
    expect(message.find('[role="status"]').exists()).toBe(true)
  })

  it('leaves more time for a longer text', async () => {
    const message = open(short.repeat(5))
    await pass(11_900)
    expect(message.find('.message').exists()).toBe(true)
    await pass(200)
    expect(message.find('.message').exists()).toBe(false)
  })

  it('gives the next message its own time', async () => {
    const message = open(short)
    await pass(5000)
    await message.setProps({ modelValue: 'Ida ist gespeichert.' })
    await pass(5000)
    expect(message.text()).toBe('Ida ist gespeichert.')
    await pass(700)
    expect(message.text()).toBe('')
  })

  it.each([
    ['points at it', 'pointerenter', 'pointerleave'],
    ['has its button in focus', 'focusin', 'focusout'],
  ])('stays while somebody %s', async (_, begin, end) => {
    const message = open(short)
    await message.get('.message').trigger(begin)
    await pass(60_000)
    expect(message.text()).toBe(short)
    await message.get('.message').trigger(end)
    await pass(5700)
    expect(message.text()).toBe('')
  })

  // The button goes with the message and then sends no event any more.
  it('lets the next message go away after this one was closed by hand', async () => {
    const message = open(short)
    await message.get('.message').trigger('pointerenter')
    await message.get('button').trigger('click')
    expect(message.text()).toBe('')
    await message.setProps({ modelValue: short })
    await pass(5700)
    expect(message.text()).toBe('')
  })

  it('stays until it is closed if somebody has to do something', async () => {
    const message = open(short, true)
    await pass(600_000)
    expect(message.text()).toBe(short)
    await message.get('button').trigger('click')
    expect(message.text()).toBe('')
  })
})
