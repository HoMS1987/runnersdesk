import { describe, expect, it } from 'vitest'
import { colorsIn, darkInk, isColor, isReadableOnPaper, textOn } from './colors'

/** Pixels of one colour, as a canvas returns them. */
const area = (count: number, red: number, green: number, blue: number, opacity = 255) => Array.from({ length: count }, () => [red, green, blue, opacity]).flat()

// Proves that the page says the same about a colour as the PDFs do, and that it finds the colours people would name.
describe('colors', () => {
  it('knows which colours can be read on paper, and what can be read on them', () => {
    expect(['#14206B', '#1E6B3A', '#F2C230', '#FFFFFF'].map(isReadableOnPaper)).toEqual([true, true, false, false])
    // Two greys next to each other: 4.54 and 4.48 to 1.
    expect([isReadableOnPaper('#767676'), isReadableOnPaper('#777777')]).toEqual([true, false])
    expect(['#14206B', '#F2C230', '#000000', '#FFFFFF'].map(textOn)).toEqual(['#FFFFFF', darkInk, '#FFFFFF', darkInk])
  })

  it('accepts only complete colours', () => {
    expect(['#1e6b3a', '#1E6B3A', '#1E6B3', '1E6B3A', '#1E6B3G', '#1E6B3A0', ''].map(isColor)).toEqual([true, true, false, false, false, false, false])
  })

  it('finds the colours of a logo, the most frequent first', () => {
    const logo = [...area(30, 242, 194, 48), ...area(60, 30, 107, 58), ...area(200, 255, 255, 255), ...area(50, 20, 20, 24)]
    expect(colorsIn(logo)).toEqual([{ name: 'Green', color: '#1E6B3A' }, { name: 'Yellow', color: '#F2C230' }])
  })

  it('leaves out what is transparent, and details', () => {
    expect(colorsIn([...area(98, 30, 107, 58), ...area(2, 200, 20, 20), ...area(500, 20, 32, 200, 120)])).toEqual([{ name: 'Green', color: '#1E6B3A' }])
    expect(colorsIn([...area(97, 30, 107, 58), ...area(3, 200, 20, 20)]).map((one) => one.name)).toEqual(['Green', 'Red'])
    expect(colorsIn(area(10, 90, 90, 100))).toEqual([])
  })

  it('offers one shade for each name, and the average of nearly equal pixels', () => {
    const shades = [...area(15, 150, 170, 250), ...area(20, 40, 70, 200), ...area(20, 44, 74, 204)]
    expect(colorsIn(shades)).toEqual([{ name: 'Blue', color: '#2A48CA' }])
  })

  it('offers at most three', () => {
    const many = [...area(40, 200, 20, 20), ...area(30, 30, 107, 58), ...area(20, 20, 32, 200), ...area(10, 242, 194, 48)]
    expect(colorsIn(many).map((one) => one.name)).toEqual(['Red', 'Green', 'Blue'])
  })

  it('names the colours as people do', () => {
    const named: [string, number, number, number][] = [
      ['Red', 220, 30, 30], ['Red', 200, 20, 50], ['Orange', 245, 130, 30], ['Brown', 120, 70, 30], ['Yellow', 242, 194, 48],
      ['Green', 30, 107, 58], ['Turquoise', 20, 170, 180], ['Blue', 20, 32, 107], ['Violet', 120, 40, 170], ['Pink', 230, 60, 150],
    ]
    for (const [name, red, green, blue] of named) expect(colorsIn(area(1, red, green, blue))[0]!.name, `${red} ${green} ${blue}`).toBe(name)
  })
})
