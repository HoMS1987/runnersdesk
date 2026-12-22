import { describe, expect, it } from 'vitest'
import { shouldOfferHomeScreen, type HomeScreenEnvironment } from './homeScreenHint'

const IPHONE = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_7 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/27.2 Mobile/15E148 Safari/604.1'
// Safari on the iPad pretends to be a Mac; only the touch screen tells them apart.
const MAC = 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/27.2 Safari/605.1.15'
const ANDROID = 'Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/151.0.0.0 Mobile Safari/537.36 EdgA/151.0.0.0'

/** The Safari tab on an iPhone over HTTPS, the one case that gets the hint; each test changes one thing. */
const safariTab: HomeScreenEnvironment = {
  nativeApp: false,
  secureContext: true,
  standalone: false,
  userAgent: IPHONE,
  maxTouchPoints: 5,
}

describe('home screen hint', () => {
  it.each([
    ['a Safari tab on the iPhone', {}],
    ['a Safari tab on the iPad', { userAgent: MAC }],
  ])('is offered in %s', (_name, change) => {
    expect(shouldOfferHomeScreen({ ...safariTab, ...change })).toBe(true)
  })

  it.each([
    ['the web app on the home screen', { standalone: true }],
    // Over plain HTTP the icon would bring neither offline start nor lasting storage.
    ['plain HTTP', { secureContext: false }],
    ['the Android app', { nativeApp: true }],
    ['Android', { userAgent: ANDROID, standalone: undefined }],
    ['Safari on a Mac', { userAgent: MAC, maxTouchPoints: 0 }],
    // The steps in the hint describe Safari.
    ['Chrome on the iPhone', { userAgent: IPHONE.replace('Version/27.2', 'CriOS/151.0.0.0') }],
  ])('is not offered in %s', (_name, change) => {
    expect(shouldOfferHomeScreen({ ...safariTab, ...change })).toBe(false)
  })
})
