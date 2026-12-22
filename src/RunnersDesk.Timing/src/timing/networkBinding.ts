/**
 * Keeps the Android app on the Wi-Fi of the laptop.
 *
 * Without internet in the Wi-Fi, Android moves apps to mobile data after a while, and the laptop is then out of reach
 * (measured 2026-12-22, docs/https-im-lokalen-netz.md). The native side ties the app to the Wi-Fi while the server is
 * in it; this module only tells it where the server is. A page in the browser has no such means.
 */
export interface NetworkBinding {
  /**
   * Reports the server the app talks to from now on.
   *
   * @param address Origin such as `http://192.168.1.20:5080`, or `null` while none is known.
   */
  useServer(address: string | null): void
}

/** The native side, implemented by `LocalNetworkPlugin.java` in the Android project. */
export interface LocalNetworkLike {
  /** Sets the server's IPv4 address; `null` returns the app to the phone's normal route. */
  setServer(options: { ip: string | null }): Promise<void>
}

/** Where the binding runs; App passes the real environment, tests fakes. */
export interface NetworkBindingEnvironment {
  /** True inside the Android app; elsewhere nothing happens. */
  nativeApp: boolean
  /**
   * Loads the native plugin; only called inside the app.
   *
   * @remarks Resolves to an object that holds the plugin, never to the plugin itself: Capacitor plugins are proxies
   * that answer `then` as well, so a promise resolved with one calls the missing native method `then`.
   */
  loadPlugin?: () => Promise<{ plugin: LocalNetworkLike }>
}

/** Registers the app's own plugin on first use, so the page in the browser never loads Capacitor. */
async function loadLocalNetwork(): Promise<{ plugin: LocalNetworkLike }> {
  const { registerPlugin } = await import('@capacitor/core')
  return { plugin: registerPlugin<LocalNetworkLike>('LocalNetwork') }
}

/**
 * The IPv4 address in a server address, or `null` if the server has a name or an IPv6 address.
 *
 * @remarks A name stays unbound: it would have to be resolved first, and the QR code of the laptop carries its IP.
 */
export function serverIpv4(address: string | null): string | null {
  if (address === null) return null
  // URL has already refused invalid numbers, so four groups of digits are an IPv4 address.
  const { hostname } = new URL(address)
  return /^\d+(\.\d+){3}$/.test(hostname) ? hostname : null
}

/** Builds the binding for the given environment. Never throws: without it the app works as it would in a browser. */
export function createNetworkBinding(env: NetworkBindingEnvironment): NetworkBinding {
  let loading: Promise<{ plugin: LocalNetworkLike }> | undefined

  return {
    useServer(address) {
      if (!env.nativeApp) return
      const ip = serverIpv4(address)
      loading ??= (env.loadPlugin ?? loadLocalNetwork)()
      loading
        .then(({ plugin }) => plugin.setServer({ ip }))
        // Not shown to the helper: the header already says "Keine Verbindung" if the laptop is out of reach.
        .catch((error: unknown) => console.warn('The app could not be tied to the Wi-Fi.', error))
    },
  }
}
