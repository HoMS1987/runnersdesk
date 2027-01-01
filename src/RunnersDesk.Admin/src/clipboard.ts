/** Puts text on the clipboard. */

/**
 * Copies a text. Over plain HTTP browsers offer no clipboard, so the older way through a selection follows.
 * @param text What to copy.
 * @param select Selects the same text on the page. It stays selected, so that somebody can still copy it with the keyboard.
 * @returns Whether it worked.
 */
export async function copyText(text: string, select: () => void): Promise<boolean> {
  try {
    await navigator.clipboard.writeText(text)
    return true
  } catch {
    select()
    return document.execCommand?.('copy') ?? false
  }
}
