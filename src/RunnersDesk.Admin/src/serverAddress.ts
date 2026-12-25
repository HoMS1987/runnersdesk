/** The address under which other devices reach the server. */
import { computed, ref, type Ref } from 'vue'

/** An address of the computer the server runs on. */
export interface LocalAddress {
  /** Name of the network adapter, e.g. "WLAN". */
  network: string
  /** IPv4 address. */
  address: string
}

/** The part of the join code answer that is about the network. */
export interface ServerAddresses {
  /** Port of the server. */
  port: number
  /** Addresses of the server, the most likely one first. */
  addresses: LocalAddress[]
  /** The firewall keeps other devices out, so no address works for them. */
  isBlocked: boolean
}

/** Where a page was opened; tests pass one. */
export type PageAddress = Pick<Location, 'hostname' | 'origin'>

/**
 * Finds the address for a QR code.
 * @param view What the server says about its network; null until it has answered.
 * @param page Where this page was opened.
 */
export function useServerAddress(view: Readonly<Ref<ServerAddresses | null>>, page: PageAddress = window.location) {
  /** True if the page was opened with an address that means "this computer" and is therefore useless for a phone. */
  const openedLocally = /^(localhost|127(\.\d+){3}|\[::1\])$/.test(page.hostname)

  /** Address the operator chose; ignored once the computer no longer has it. */
  const chosen = ref<string | null>(null)

  /** The address when the page was opened locally: the chosen one while it exists, else the first. */
  const selected = computed({
    get: () => {
      const all = view.value?.addresses.map((a) => a.address) ?? []
      return chosen.value !== null && all.includes(chosen.value) ? chosen.value : (all[0] ?? null)
    },
    set: (address) => (chosen.value = address),
  })

  /** Start of every address for other devices, without a slash at the end; null while there is none. */
  const origin = computed(() => {
    // Opened with a network address or a name: that one demonstrably works.
    if (!openedLocally) return page.origin
    return view.value && selected.value !== null ? `http://${selected.value}:${view.value.port}` : null
  })

  return { openedLocally, selected, origin }
}
