/** Reads and draws pictures for the logo of the club. All of it happens in the browser, so the server only ever gets a small PNG. */
import { colorsIn, type LogoColor } from './colors'

/** Longest side in pixels (LogoFile.cs). */
const maxPixels = 800
/** Enough to find the colours of a logo, and fast. */
const samplePixels = 100

/** Address of the logo. The id changes with the picture, so the browser may keep it. */
export const logoAddress = (id: string) => `/api/club/logo?${id}`

/** Loads a picture. Nothing in it is run, not even in an SVG. */
async function load(address: string): Promise<HTMLImageElement> {
  const image = new Image()
  image.src = address
  await image.decode()
  return image
}

/**
 * Draws a picture on a canvas of its own.
 * @param image The picture.
 * @param longest Longest side in pixels.
 * @param mayGrow Drawings have no size of their own and stay sharp; photos must not get larger.
 * @param paper Colour behind the picture; transparent without it.
 */
function draw(image: HTMLImageElement, longest: number, mayGrow: boolean, paper?: string): CanvasRenderingContext2D {
  // Some browsers do not know the size of a drawing that names none.
  const width = image.naturalWidth || longest
  const height = image.naturalHeight || longest
  const scale = longest / Math.max(width, height)
  const factor = mayGrow ? scale : Math.min(1, scale)
  const canvas = document.createElement('canvas')
  // A very thin picture must not disappear.
  canvas.width = Math.max(1, Math.round(width * factor))
  canvas.height = Math.max(1, Math.round(height * factor))
  const context = canvas.getContext('2d')!
  context.imageSmoothingQuality = 'high'
  if (paper) {
    context.fillStyle = paper
    context.fillRect(0, 0, canvas.width, canvas.height)
  }
  context.drawImage(image, 0, 0, canvas.width, canvas.height)
  return context
}

/**
 * Draws any picture the browser can show. What a photo says about its camera or place gets lost on the way.
 * @param file The file somebody has chosen.
 * @param longest Longest side in pixels.
 * @param paper Colour behind the picture; transparent without it.
 * @throws If it is no picture.
 */
export async function drawFile(file: File, longest: number, paper?: string): Promise<CanvasRenderingContext2D> {
  const address = URL.createObjectURL(file)
  try {
    return draw(await load(address), longest, file.type === 'image/svg+xml', paper)
  } finally {
    URL.revokeObjectURL(address)
  }
}

/**
 * Makes a PNG of the right size for the logo.
 * @param file The file somebody has chosen.
 * @throws If it is no picture.
 */
export async function preparePicture(file: File): Promise<Blob> {
  const { canvas } = await drawFile(file, maxPixels)
  const png = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/png'))
  if (!png) throw new Error('The browser could not create the PNG')
  return png
}

/** The main colours of the stored logo. */
export async function colorsOfLogo(id: string): Promise<LogoColor[]> {
  const context = draw(await load(logoAddress(id)), samplePixels, false)
  return colorsIn(context.getImageData(0, 0, context.canvas.width, context.canvas.height).data)
}
