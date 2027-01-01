/** Backgrounds of certificates: makes files ready for the server and shows the stored ones. */
import { onUnmounted, ref, watch } from 'vue'
import { designsAddress, maxBackgroundBytes, type BackgroundKind } from './certificates'
import { drawFile } from './logo'

/** Longest side of a picture in pixels: A4 with 300 dots per inch, as much as an office printer can show. */
const maxPixels = 3508

/** Key of the text that says why a file cannot be the background. */
export type BackgroundProblem = 'unreadable' | 'protected' | 'size' | 'tooLarge' | 'failed'

/**
 * Makes a file ready for the server. A PDF stays as it is; of anything else the browser makes a JPEG.
 * @param file The file somebody has chosen.
 * @returns The file, or why it cannot be used.
 */
export async function prepareBackground(file: File): Promise<Blob | BackgroundProblem> {
  try {
    // The ending can be wrong, and some systems do not know the type.
    const isPdf = (await file.slice(0, 4).text()) === '%PDF'
    const ready = isPdf ? file : await asJpeg(file)
    return ready.size > maxBackgroundBytes ? 'tooLarge' : ready
  } catch {
    return 'unreadable'
  }
}

/** Draws a picture on white paper, because a JPEG cannot be transparent. */
async function asJpeg(file: File): Promise<Blob> {
  const { canvas } = await drawFile(file, maxPixels, '#ffffff')
  const jpeg = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.9))
  if (!jpeg) throw new Error('The browser could not create the JPEG')
  return jpeg
}

/**
 * Stores a background.
 * @param id The design.
 * @param file The file somebody has chosen.
 * @returns Why it did not work; null if it did.
 */
export async function storeBackground(id: string, file: File): Promise<BackgroundProblem | null> {
  const ready = await prepareBackground(file)
  if (typeof ready === 'string') return ready
  try {
    const response = await fetch(`${designsAddress}/${id}/background`, { method: 'PUT', body: ready })
    if (response.ok) return null
    if (response.status !== 422) return 'failed'
    const { reason } = (await response.json()) as { reason: string }
    return reason === 'Protected' ? 'protected' : reason === 'Size' ? 'size' : 'unreadable'
  } catch {
    return 'failed'
  }
}

/** What {@link useBackground} needs to know of a design. */
interface Background {
  id: string
  background: BackgroundKind
  backgroundId: string | null
}

/**
 * Turns the background of a design into a picture for the page.
 * @param design The design; null before it is loaded.
 * @param pixels Width of the picture for a PDF.
 */
export function useBackground(design: () => Background | null, pixels: number) {
  /** Address of the picture; null without one. */
  const picture = ref<string | null>(null)
  /** The background is there but cannot be shown. */
  const failed = ref(false)
  /** A picture made here. The browser keeps it until it is told otherwise. */
  let made = ''
  /** Counts the backgrounds, so that a slow, older one cannot replace a newer one. */
  let generation = 0

  function forget(): void {
    generation++
    if (made) URL.revokeObjectURL(made)
    made = ''
    picture.value = null
    failed.value = false
  }

  watch(
    () => design()?.backgroundId,
    async (file) => {
      forget()
      const { id, background } = design() ?? {}
      if (!file) return
      const address = `${designsAddress}/${id}/background?${file}`
      if (background === 'Picture') {
        picture.value = address
        return
      }
      const mine = generation
      try {
        // Large, and only needed for a PDF as background.
        const { drawPdf } = await import('./pdfPicture')
        const drawn = URL.createObjectURL(await drawPdf(address, pixels))
        if (mine !== generation) return URL.revokeObjectURL(drawn)
        picture.value = made = drawn
      } catch {
        if (mine === generation) failed.value = true
      }
    },
    { immediate: true },
  )
  onUnmounted(forget)
  return { picture, failed }
}
