/** The letters of the printed certificate for the page. With others, a name would fit on the screen and shrink in the PDF. */
import { certificateFonts, designsAddress, type CertificateFont } from './certificates'

/** Name of a font inside the page. */
export const familyOf = (font: CertificateFont) => `Certificate ${font}`

/** Loading, once for all pages. */
let loading: Promise<void> | undefined

/** Loads the fonts from the server. If one is missing, the browser takes a similar one, and only the widths are less exact. */
export function loadFonts(): Promise<void> {
  loading ??= Promise.all(
    certificateFonts.flatMap((font) =>
      [false, true].map(async (bold) => {
        const face = new FontFace(familyOf(font), `url(${designsAddress}/fonts/${font}?bold=${bold})`, { weight: bold ? '700' : '400' })
        document.fonts.add(await face.load())
      }),
    ),
  ).then(
    () => undefined,
    () => {
      // The next page tries again.
      loading = undefined
    },
  )
  return loading
}

/** Letters are measured this large, so that rounding does not matter. */
const measuredSize = 100
let context: CanvasRenderingContext2D | null = null

/**
 * Width of a text, compared with the height of its letters.
 * @param text The text.
 * @param font Its font.
 * @param bold Whether it is bold.
 */
export function widthOf(text: string, font: CertificateFont, bold: boolean): number {
  context ??= document.createElement('canvas').getContext('2d')!
  context.font = `${bold ? 700 : 400} ${measuredSize}px "${familyOf(font)}", ${font === 'Serif' ? 'serif' : 'sans-serif'}`
  // The PDF moves no letters closer together either.
  context.fontKerning = 'none'
  return context.measureText(text).width / measuredSize
}
