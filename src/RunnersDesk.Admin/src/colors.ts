/** What can be read on the main colour of a club, and which colours a logo has (A-67). The PDFs follow the same rules (DocumentColor.cs). */

/** Names of colours, in the order of the colour wheel. Brown is a dark orange. */
export type ColorName = 'Red' | 'Orange' | 'Brown' | 'Yellow' | 'Green' | 'Turquoise' | 'Blue' | 'Violet' | 'Pink'

/** A colour found in a logo. */
export interface LogoColor {
  name: ColorName
  /** Such as `#1E6B3A`. */
  color: string
}

/** Text on paper that is not in the colour of the club. */
export const darkInk = '#12151C'
/** The least contrast for normal text (WCAG 2.2, 1.4.3). */
const readable = 4.5

/** Red, green and blue of a colour such as `#1E6B3A`, each from 0 to 255. */
const channels = (color: string) => [1, 3, 5].map((start) => parseInt(color.slice(start, start + 2), 16)) as [number, number, number]

/** How bright a colour looks, from 0 to 1 (WCAG 2.2). */
function luminance(color: string): number {
  const [red, green, blue] = channels(color).map((channel) => {
    const value = channel / 255
    return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4
  }) as [number, number, number]
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue
}

/** The contrast between two colours, from 1 to 21 (WCAG 2.2). */
function contrast(one: string, other: string): number {
  const [light, dark] = [luminance(one), luminance(other)].sort((a, b) => b - a) as [number, number]
  return (light + 0.05) / (dark + 0.05)
}

/** Whether text in this colour can be read on white paper. */
export const isReadableOnPaper = (color: string) => contrast(color, '#FFFFFF') >= readable
/** White or dark, whichever is easier to read on this colour. */
export const textOn = (color: string) => (contrast(color, '#FFFFFF') >= contrast(color, darkInk) ? '#FFFFFF' : darkInk)
/** Whether somebody has typed a complete colour. */
export const isColor = (text: string) => /^#[0-9a-f]{6}$/i.test(text)

/** Less difference between the channels than this looks grey, black or white. */
const leastColorfulness = 40
/** Pixels that let the ground through more than this are only the soft edge of a shape. */
const leastOpacity = 200
/** A colour with a smaller share of the coloured pixels is a detail nobody would call a colour of the club. */
const leastShare = 0.03
/** More would be hard to choose from. */
const mostColors = 3

/** Name of a colour that is not grey. */
function nameOf(red: number, green: number, blue: number): ColorName {
  const most = Math.max(red, green, blue)
  const range = most - Math.min(red, green, blue)
  // The angle on the colour wheel: red is at 0, green at 120, blue at 240 degrees.
  let hue = 0
  if (most === red) hue = ((green - blue) / range) * 60
  else if (most === green) hue = 120 + ((blue - red) / range) * 60
  else hue = 240 + ((red - green) / range) * 60
  hue = (hue + 360) % 360
  if (hue < 14 || hue >= 345) return 'Red'
  if (hue < 40) return most < 170 ? 'Brown' : 'Orange'
  if (hue < 70) return 'Yellow'
  if (hue < 165) return 'Green'
  if (hue < 200) return 'Turquoise'
  if (hue < 255) return 'Blue'
  return hue < 300 ? 'Violet' : 'Pink'
}

/**
 * The main colours of a picture, the most frequent first. Of several shades with the same name only the most frequent one counts.
 * @param pixels Red, green, blue and opacity of one pixel after the other, as a canvas returns them.
 */
export function colorsIn(pixels: ArrayLike<number>): LogoColor[] {
  /** Similar pixels together, with the sums for their average. A JPEG has thousands of slightly different ones in one area. */
  const shades = new Map<string, { name: ColorName; count: number; sums: [number, number, number] }>()
  const counts = new Map<ColorName, number>()
  let colored = 0
  for (let i = 0; i + 3 < pixels.length; i += 4) {
    const [red, green, blue, opacity] = [pixels[i]!, pixels[i + 1]!, pixels[i + 2]!, pixels[i + 3]!]
    if (opacity < leastOpacity || Math.max(red, green, blue) - Math.min(red, green, blue) < leastColorfulness) continue
    colored++
    const name = nameOf(red, green, blue)
    counts.set(name, (counts.get(name) ?? 0) + 1)
    const key = `${name} ${red >> 5} ${green >> 5} ${blue >> 5}`
    const shade = shades.get(key) ?? { name, count: 0, sums: [0, 0, 0] }
    shades.set(key, shade)
    shade.count++
    shade.sums[0] += red
    shade.sums[1] += green
    shade.sums[2] += blue
  }

  const mostFrequent = [...counts]
    .filter(([, count]) => count >= colored * leastShare)
    .sort(([, a], [, b]) => b - a)
    .slice(0, mostColors)
  return mostFrequent.map(([name]) => {
    const [shade] = [...shades.values()].filter((one) => one.name === name).sort((a, b) => b.count - a.count)
    const average = shade!.sums.map((sum) => Math.round(sum / shade!.count).toString(16).padStart(2, '0'))
    return { name, color: `#${average.join('').toUpperCase()}` }
  })
}
