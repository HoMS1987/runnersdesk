/** The file of an event that was taken over last and can be undone, for registrations and for times. */
import { ref, watch, type Ref } from 'vue'

/**
 * Asks which file can be undone.
 * @param address Where the server says it. The answer 204 means that there is none.
 * @param version Changes whenever it has to be asked again.
 * @returns The file; null if there is none.
 */
export function useLastFile<T>(address: () => string, version: () => unknown): Ref<T | null> {
  const last = ref(null) as Ref<T | null>
  /** Counts loads so a slow, older answer cannot overwrite a newer one. */
  let generation = 0

  async function load(): Promise<void> {
    const mine = ++generation
    let found: T | null = null
    try {
      const response = await fetch(address())
      if (response.status === 200) found = (await response.json()) as T
    } catch {
      // The page says that the server is away. Without this line nothing is missing that somebody needs.
    }
    if (mine === generation) last.value = found
  }

  watch([address, version], load, { immediate: true })
  return last
}
