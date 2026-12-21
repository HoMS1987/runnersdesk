/**
 * Test stand-in for the `virtual:pwa-register` module that vite-plugin-pwa generates at build time.
 * Vitest aliases the virtual id to this file (see vite.config.ts), so tests run without the plugin.
 */

/** Callbacks the app passed to the last `registerSW` call, so tests can fire the service worker events. */
export let lastOptions: {
  onNeedRefresh?: () => void
  onNeedReload?: () => void
  onOfflineReady?: () => void
} | null = null

/** Number of times the returned update function was called; the app must never call it (Spec 6.6). */
export const updateCalls = { count: 0 }

/** Number of `registerSW` calls; the Android app must not register a service worker. */
export const registerCalls = { count: 0 }

/** Mirrors the signature of the real `registerSW`: remembers the options, returns an update function. */
export function registerSW(options?: NonNullable<typeof lastOptions>) {
  registerCalls.count++
  lastOptions = options ?? null
  return async () => {
    updateCalls.count++
  }
}
