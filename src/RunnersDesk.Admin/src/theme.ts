/** Light and dark design (ADR 0021): follows the device until somebody chooses the other one with the button. */
import { computed, onMounted, onUnmounted, readonly, ref, type Ref } from 'vue'

/** A design of the interface. */
export type Theme = 'light' | 'dark'

/** Kept per browser, not per club or account (ADR 0021). */
const storageKey = 'runnersdesk.theme'

/** The media query that tells the design of the device. */
const deviceQuery = '(prefers-color-scheme: dark)'

/** The chosen design; null follows the device. */
function readChoice(): Theme | null {
  try {
    const value = localStorage.getItem(storageKey)
    return value === 'light' || value === 'dark' ? value : null
  } catch {
    // Storage can be blocked. The button works all the same, only not beyond a reload.
    return null
  }
}

/** Keeps the choice for the next visit, or forgets it with null. */
function saveChoice(choice: Theme | null): void {
  try {
    if (choice) localStorage.setItem(storageKey, choice)
    else localStorage.removeItem(storageKey)
  } catch {
    // See readChoice.
  }
}

/** Puts the choice on the document, where style.css finds it. Without one, the browser follows the device by itself. */
function applyChoice(choice: Theme | null): void {
  if (choice) document.documentElement.dataset.theme = choice
  else delete document.documentElement.dataset.theme
}

/** Shows the stored choice before the page is built, so that it does not appear in the wrong colours first. */
export function applyStoredTheme(): void {
  applyChoice(readChoice())
}

/** The current design and the switch between both. */
export function useTheme(): { theme: Readonly<Ref<Theme>>; toggle: () => void } {
  const device = window.matchMedia(deviceQuery)
  const deviceTheme = ref<Theme>(device.matches ? 'dark' : 'light')
  const choice = ref(readChoice())
  const theme = computed(() => choice.value ?? deviceTheme.value)

  /** Keeps up when the device changes its design, for example in the evening. */
  function onDeviceChange(event: MediaQueryListEvent): void {
    deviceTheme.value = event.matches ? 'dark' : 'light'
  }
  onMounted(() => device.addEventListener('change', onDeviceChange))
  onUnmounted(() => device.removeEventListener('change', onDeviceChange))

  function toggle(): void {
    const next: Theme = theme.value === 'dark' ? 'light' : 'dark'
    // Back at the design of the device there is nothing left to choose: from then on the page follows the device again.
    choice.value = next === deviceTheme.value ? null : next
    saveChoice(choice.value)
    applyChoice(choice.value)
  }

  return { theme: readonly(theme), toggle }
}
