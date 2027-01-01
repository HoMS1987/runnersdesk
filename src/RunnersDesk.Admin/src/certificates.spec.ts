import { describe, expect, it } from 'vitest'
import { additions, fill, formatOf, newField, newLogo, placeAt, placeholders, toShown, toStored, type CertificateTemplate } from './certificates'
import { i18n } from './i18n'

const page: CertificateTemplate = { fields: [], logo: null, pageWidth: 210, pageHeight: 297 }

// Proves that people only see words of their language, and that nothing gets lost or leaves the page.
describe('certificates', () => {
  it('shows every placeholder in the language of the page and reads it again', () => {
    for (const locale of ['de', 'en'] as const) {
      i18n.global.locale.value = locale
      const shown = placeholders.map((name) => toShown(`{${name}}`))
      expect(new Set(shown).size).toBe(placeholders.length)
      expect(shown.join()).not.toMatch(/[{}]|certificates\./)
      expect(shown.map((text) => toStored(text).text)).toEqual(placeholders.map((name) => `{${name}}`))
    }
    i18n.global.locale.value = 'de'
    expect(toShown('{place} Platz in {time}')).toBe('[Platz] Platz in [Zeit]')
  })

  it('does not mind how somebody writes a placeholder, and names what it does not know', () => {
    expect(toStored('[ name ] und [NAME]')).toEqual({ text: '{name} und {name}', unknown: [] })
    expect(toStored('[Nmae] am [Tag], {name}').unknown).toEqual(['{name}', '[Nmae]'])
    expect(toStored('Ohne Klammern (so)')).toEqual({ text: 'Ohne Klammern (so)', unknown: [] })
  })

  it('leaves a field out if a detail is missing', () => {
    expect(fill('{race} in {time}', { race: '10 km', time: '45:12' })).toBe('10 km in 45:12')
    expect(fill('{race} in {time}', { race: '10 km', time: null })).toBeNull()
    expect(fill('{club}', { club: '  ' })).toBeNull()
    expect(fill('', {})).toBe('')
  })

  it('knows the usual sizes of paper although programs round them', () => {
    expect(formatOf(209.9, 297)).toBe('A4Portrait')
    expect(formatOf(210, 148.2)).toBe('A5Landscape')
    expect(formatOf(210, 290)).toBeNull()
  })

  it('creates new fields that fit on the page, also on a small one', () => {
    for (const size of [page, { ...page, pageWidth: 148, pageHeight: 105 }]) {
      for (const kind of additions) {
        const added = kind === 'logo' ? newLogo(size) : newField(kind, size)
        expect(added.left + added.width / 2, kind).toBeCloseTo(size.pageWidth / 2, 0)
        expect(added.top, kind).toBeLessThan(size.pageHeight - 20)
        if ('text' in added) expect(toStored(toShown(added.text)).unknown, kind).toEqual([])
      }
    }
    expect(newField('name', page)).toMatchObject({ text: '{name}', size: 34, font: 'Serif', lineAbove: false })
    expect(newField('signature', page)).toMatchObject({ text: 'Vorsitz', lineAbove: true, width: 63 })
  })

  it('jumps to the middle, but lets the arrow keys leave it', () => {
    expect(placeAt(26.4, 50.2, 160, page, true)).toEqual({ left: 25, top: 50, centered: true })
    expect(placeAt(27.2, 50, 160, page, true)).toEqual({ left: 27, top: 50, centered: false })
    expect(placeAt(26, 50, 160, page, false)).toEqual({ left: 26, top: 50, centered: false })
    // The middle can lie between two millimetres.
    expect(placeAt(25, 50, 159, page, true).left).toBe(25.5)
  })

  it('always keeps a bit of a field on the page', () => {
    expect(placeAt(-500, -20, 160, page, true)).toMatchObject({ left: -155, top: 0 })
    expect(placeAt(900, 900, 160, page, true)).toMatchObject({ left: 205, top: 292 })
  })
})
