/**
 * The permission to reach devices in the local network, which Android demands from version 17 on
 * (https://developer.android.com/privacy-and-security/local-network-permission). Without it the app never reaches a
 * laptop in the same Wi-Fi. The helper is asked only when it is needed: in the app, on such a phone, and for a server
 * in the local network. Recording times never waits for it.
 */
import { loadLocalNetworkPlugin, type LocalAccessPermission, type LocalNetworkPlugin } from './localNetworkPlugin'

/**
 * What the screen has to show: nothing (`ok`), the explanation before Android's question (`ask`), or that the
 * permission is missing, where Android may ask again (`refused`) or only the settings help (`blocked`).
 */
export type LocalAccessState = 'ok' | 'ask' | 'refused' | 'blocked'

/** Keeps track of the permission for the current server. */
export interface LocalNetworkAccess {
  /** What the screen has to show now. */
  readonly state: LocalAccessState
  /** Reports the server the app talks to from now on, or `null` while none is known. */
  useServer(address: string | null): void
  /** Reads the permission again, e.g. after the helper returns from the settings. */
  recheck(): void
  /** Shows Android's question. */
  request(): void
  /** Opens the page of this app in the phone's settings. */
  openSettings(): void
}

/** Where it runs; App passes the real environment, tests fakes. */
export interface LocalNetworkAccessEnvironment {
  /** True inside the Android app; elsewhere the state stays `ok`. */
  nativeApp: boolean
  /** Called whenever the state changed. */
  onChange?: () => void
  /** Loads the native plugin; only called inside the app. */
  loadPlugin?: () => Promise<{ plugin: Pick<LocalNetworkPlugin, 'localAccess' | 'requestLocalAccess' | 'openAppSettings'> }>
}

/**
 * True if the server is in the local network, as far as its address tells.
 *
 * @param address Origin such as `http://192.168.1.20:5080`.
 * @remarks A public name that leads to a private address is not recognised, because that needs a DNS answer.
 */
export function isLocalServer(address: string): boolean {
  const host = new URL(address).hostname
  if (host === 'localhost' || host.startsWith('127.') || host === '[::1]') return false
  const ip = /^(\d+)\.(\d+)\.\d+\.\d+$/.exec(host)
  if (ip) {
    const [a, b] = [Number(ip[1]), Number(ip[2])]
    return a === 10 || (a === 172 && b >= 16 && b <= 31) || (a === 192 && b === 168) || (a === 169 && b === 254)
  }
  // Unique local (fc00::/7) and link-local (fe80::/10) addresses.
  if (host.startsWith('[')) return /^\[(f[cd]|fe[89ab])/.test(host)
  // Names that only the local network can answer: "laptop.local" and "laptop".
  return host.endsWith('.local') || !host.includes('.')
}

const STATES: Record<LocalAccessPermission, LocalAccessState> = {
  granted: 'ok',
  prompt: 'ask',
  'prompt-with-rationale': 'refused',
  denied: 'blocked',
}

/** Builds it for the given environment. Never throws: if the state cannot be read, nothing is shown. */
export function createLocalNetworkAccess(env: LocalNetworkAccessEnvironment): LocalNetworkAccess {
  const load = env.loadPlugin ?? loadLocalNetworkPlugin
  let state: LocalAccessState = 'ok'
  let needed = false
  /** Counts the calls; an answer that a newer call has overtaken is dropped. */
  let generation = 0

  function set(next: LocalAccessState): void {
    if (next === state) return
    state = next
    env.onChange?.()
  }

  /** Runs one plugin call and takes over the state it answers with. */
  function read(call: 'localAccess' | 'requestLocalAccess'): void {
    const own = ++generation
    load()
      .then(({ plugin }) => plugin[call]())
      .then((answer) => {
        if (own === generation) set(STATES[answer.state])
      })
      .catch((error: unknown) => console.warn('The local network permission is unknown.', error))
  }

  return {
    get state() {
      return state
    },
    useServer(address) {
      needed = env.nativeApp && address !== null && isLocalServer(address)
      if (needed) {
        read('localAccess')
      } else {
        generation++
        set('ok')
      }
    },
    recheck() {
      if (needed) read('localAccess')
    },
    request() {
      if (needed) read('requestLocalAccess')
    },
    openSettings() {
      load()
        .then(({ plugin }) => plugin.openAppSettings())
        .catch((error: unknown) => console.warn('The settings could not be opened.', error))
    },
  }
}
