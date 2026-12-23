/** The app's own native plugin for the local network, implemented by `LocalNetworkPlugin.java` in the Android project. */
export interface LocalNetworkPlugin {
  /** Sets the server's IPv4 address for the Wi-Fi binding; `null` returns the app to the phone's normal route. */
  setServer(options: { ip: string | null }): Promise<void>
  /** Whether the app may reach devices in the local network; always `granted` before Android 17. */
  localAccess(): Promise<{ state: LocalAccessPermission }>
  /** Shows Android's question if it is still allowed to, and resolves with the state after the answer. */
  requestLocalAccess(): Promise<{ state: LocalAccessPermission }>
  /** Opens the page of this app in the phone's settings. */
  openAppSettings(): Promise<void>
}

/**
 * State of the permission as Capacitor reports it: never asked (`prompt`), refused but Android may ask again
 * (`prompt-with-rationale`), or refused for good (`denied`).
 */
export type LocalAccessPermission = 'granted' | 'prompt' | 'prompt-with-rationale' | 'denied'

let loading: Promise<{ plugin: LocalNetworkPlugin }> | undefined

/**
 * Registers the plugin on first use, so the page in the browser never loads Capacitor.
 *
 * @remarks Resolves to an object that holds the plugin, never to the plugin itself: Capacitor plugins are proxies that
 * answer `then` as well, so a promise resolved with one calls the missing native method `then`.
 */
export function loadLocalNetworkPlugin(): Promise<{ plugin: LocalNetworkPlugin }> {
  loading ??= import('@capacitor/core').then(({ registerPlugin }) => ({
    plugin: registerPlugin<LocalNetworkPlugin>('LocalNetwork'),
  }))
  return loading
}
