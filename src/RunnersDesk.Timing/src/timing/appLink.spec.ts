import { describe, expect, it } from 'vitest'
import manifest from '../../android/app/src/main/AndroidManifest.xml?raw'
import strings from '../../android/app/src/main/res/values/strings.xml?raw'
import { buildAppLink, isAppMissing, loadKey, loadOrder, readAppLink, removeOrder, saveKey, saveOrder } from './appLink'

const order = { server: 'http://192.168.1.20:5080', code: 'K7QF2M9XPT', sameDeviceAs: '01a29992-1111-7000-8000-000000000001' }

/** What Android hands to the app: the address before `#Intent`, with the scheme named in it. */
function asAndroidDoes(link: string): string {
  const [data, intent] = link.split('#Intent;')
  return data.replace(/^intent:/, `${/scheme=([^;]+)/.exec(intent)![1]}:`)
}

function storage(items = new Map<string, string>()) {
  return {
    getItem: (key: string) => items.get(key) ?? null,
    setItem: (key: string, value: string) => void items.set(key, value),
    removeItem: (key: string) => void items.delete(key),
  }
}

// Proves that what the page in the browser hands over arrives in the Android app.
describe('appLink', () => {
  it.each([
    order,
    { server: 'https://runnersdesk.example', code: 'K7QF2-M9XPT' },
    // Typed by hand, so it can hold anything; none of it may end the link early.
    { server: order.server, code: 'a;end#&b=ä' },
  ])('hands over %j', (given) => {
    expect(readAppLink(asAndroidDoes(buildAppLink(given, 'http://192.168.1.20:5080/t/')))).toEqual(given)
  })

  it('names the app and the way back without it', () => {
    const parts = buildAppLink(order, 'http://192.168.1.20:5080/t/').split('#Intent;')[1].split(';')
    expect(parts).toContain('package=com.runnersdesk')
    const back = parts.find((p) => p.startsWith('S.browser_fallback_url='))!.split('=')[1]
    expect(decodeURIComponent(back)).toBe('http://192.168.1.20:5080/t/#app-missing')
    expect(isAppMissing(new URL(decodeURIComponent(back)).hash)).toBe(true)
    expect(isAppMissing('#c=K7QF2M9XPT')).toBe(false)
  })

  it.each([
    [''],
    ['nonsense'],
    ['https://example.org/?server=http%3A%2F%2F192.168.1.20&code=A'],
    ['com.runnersdesk://join'],
    ['com.runnersdesk://join?server=http%3A%2F%2F192.168.1.20%3A5080'],
    ['com.runnersdesk://join?code=A'],
    ['com.runnersdesk://join?server=javascript%3Aalert(1)&code=A'],
  ])('refuses %j', (link) => {
    expect(readAppLink(link)).toBeNull()
  })

  it('joins without the shared number if the id of the browser is damaged', () => {
    expect(readAppLink('com.runnersdesk://join?server=http%3A%2F%2F192.168.1.20%3A5080&code=A&device=1'))
      .toEqual({ server: order.server, code: 'A' })
  })

  // Scheme and host are written down twice, here and for Android; if they differ, the button finds no app.
  it('uses the address the Android project listens to', () => {
    const scheme = /name="custom_url_scheme">([^<]+)</.exec(strings)![1]
    const host = /android:scheme="@string\/custom_url_scheme"\s+android:host="([^"]+)"/.exec(manifest)?.[1]
    expect(asAndroidDoes(buildAppLink(order, 'http://x/'))).toMatch(new RegExp(`^${scheme}://${host}\\?`))
    expect(manifest).toContain('android.intent.category.BROWSABLE')
  })

  it('keeps a key only for the server that gave it', () => {
    const items = storage()
    expect(loadKey('http://a', items)).toBeNull()
    saveKey('http://a', 'secret', items)
    expect(loadKey('http://a', items)).toBe('secret')
    expect(loadKey('http://b', items)).toBeNull()
  })

  it('keeps an order until it is removed', () => {
    const items = storage()
    expect(loadOrder(items)).toBeNull()
    saveOrder(order, items)
    expect(loadOrder(items)).toEqual(order)
    removeOrder(items)
    expect(loadOrder(items)).toBeNull()
  })

  it('takes broken storage as empty', () => {
    const items = storage(new Map([['runnersdesk.access', '{'], ['runnersdesk.join', '3']]))
    expect(loadKey(order.server, items)).toBeNull()
    expect(loadOrder(items)).toBeNull()
  })
})
