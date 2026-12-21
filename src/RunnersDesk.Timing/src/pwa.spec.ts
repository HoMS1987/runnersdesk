import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { lastOptions, registerCalls, updateCalls } from './test/pwa-register-stub'
import { pwaState, registerPwa } from './pwa'

describe('pwa', () => {
  beforeEach(() => {
    pwaState.offlineReady = false
    pwaState.needRefresh = false
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  // Android prototype: the app carries its page, so it always starts offline and needs no service worker.
  it('registers no service worker in the Android app and reports the offline start as ready', () => {
    vi.stubGlobal('Capacitor', { isNativePlatform: () => true })
    registerCalls.count = 0
    registerPwa()
    expect(registerCalls.count).toBe(0)
    expect(pwaState.offlineReady).toBe(true)
  })

  // Spec 6.6: the app reports "Offline-Start bereit" once the service worker has cached everything.
  it('sets offlineReady when the service worker reports it', () => {
    registerPwa()
    lastOptions!.onOfflineReady!()
    expect(pwaState.offlineReady).toBe(true)
  })

  // Spec 6.6: a new version is only announced; applying it would reload the page during timing.
  it('sets needRefresh but never applies the update', () => {
    updateCalls.count = 0
    registerPwa()
    lastOptions!.onNeedRefresh!()
    expect(pwaState.needRefresh).toBe(true)
    expect(updateCalls.count).toBe(0)
  })

  // Spec 6.6 and anti-goal: without `onNeedReload`, vite-plugin-pwa calls window.location.reload() once a new
  // worker takes control. The app must supply the callback so the library never reloads the page itself.
  it('supplies onNeedReload, which only announces the update and does not reload', () => {
    updateCalls.count = 0
    registerPwa()
    expect(lastOptions!.onNeedReload).toBeTypeOf('function')
    lastOptions!.onNeedReload!()
    expect(pwaState.needRefresh).toBe(true)
    expect(updateCalls.count).toBe(0)
  })
})
