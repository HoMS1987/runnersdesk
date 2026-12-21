import { beforeEach, describe, expect, it } from 'vitest'
import { lastOptions, updateCalls } from './test/pwa-register-stub'
import { pwaState, registerPwa } from './pwa'

describe('pwa', () => {
  beforeEach(() => {
    pwaState.offlineReady = false
    pwaState.needRefresh = false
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
