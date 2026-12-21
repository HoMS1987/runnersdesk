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
})
