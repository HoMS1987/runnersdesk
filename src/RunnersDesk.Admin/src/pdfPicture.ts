/** Draws the page of a PDF. A file of its own, because pdf.js is larger than the rest of the interface and is only loaded when needed. */
// The build for older browsers: the laptop of a club is not always up to date.
import { getDocument, GlobalWorkerOptions } from 'pdfjs-dist/legacy/build/pdf.mjs'
import worker from 'pdfjs-dist/legacy/build/pdf.worker.min.mjs?url'

GlobalWorkerOptions.workerSrc = worker

/**
 * Draws the first page of a PDF.
 * @param address Where the PDF is.
 * @param pixels Width of the picture.
 */
export async function drawPdf(address: string, pixels: number): Promise<Blob> {
  const loading = getDocument({ url: address })
  try {
    const page = await (await loading.promise).getPage(1)
    const viewport = page.getViewport({ scale: pixels / page.getViewport({ scale: 1 }).width })
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(viewport.width)
    canvas.height = Math.round(viewport.height)
    await page.render({ canvas, viewport }).promise
    const png = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/png'))
    if (!png) throw new Error('The browser could not create the picture')
    return png
  } finally {
    // Ends the worker as well.
    void loading.destroy()
  }
}
