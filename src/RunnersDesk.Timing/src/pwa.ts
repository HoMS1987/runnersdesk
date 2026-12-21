import { reactive } from 'vue'
import { registerSW } from 'virtual:pwa-register'
import { isNativeApp } from './timing/serverAddress'

/**
 * What the page knows about its service worker, for display only (Spec 6.6).
 *
 * @remarks Reactive so the screen updates when the service worker reports back later.
 */
export interface PwaState {
  /** True when everything needed to start without the laptop is cached. */
  offlineReady: boolean
  /** True when a newer version has been downloaded and waits for the next visit. */
  needRefresh: boolean
}

/** Shared state; `App.vue` only reads it, `registerPwa` writes it. */
export const pwaState = reactive<PwaState>({ offlineReady: false, needRefresh: false })

/**
 * Registers the service worker and feeds {@link pwaState}.
 *
 * @remarks
 * The function returned by `registerSW` is deliberately never called: applying an update reloads the
 * page, and a reload during timing could cost a recorded time (Spec 6.6, anti-goal in Spec 2). The new
 * version is only announced and takes over the next time the page is opened without a running tab.
 *
 * The Android app carries its page inside the package, so it always starts without the laptop and has no use for
 * a service worker; there the offline start is simply reported as ready (ADR 0018).
 */
export function registerPwa(): void {
  if (isNativeApp()) {
    pwaState.offlineReady = true
    return
  }

  // A page that is already controlled by a service worker was started from the cache earlier, so the
  // offline start is known to work; the `onOfflineReady` callback only fires on the very first install.
  if (typeof navigator !== 'undefined' && navigator.serviceWorker?.controller) {
    pwaState.offlineReady = true
  }

  registerSW({
    onOfflineReady() {
      pwaState.offlineReady = true
    },
    onNeedRefresh() {
      pwaState.needRefresh = true
    },
    // In prompt mode vite-plugin-pwa reloads the page as soon as a new worker takes control, unless this
    // callback is given. A reload during timing could cost a recorded time (Spec 6.6, anti-goal in Spec 2),
    // so the takeover is only announced, exactly like a waiting update.
    onNeedReload() {
      pwaState.needRefresh = true
    },
  })
}
