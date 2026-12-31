import { afterEach, describe, expect, it } from 'vitest'
import { applyToDocument, i18n, offsetSeconds, pickLanguage } from './i18n'
import de from './locales/de.json'
import en from './locales/en.json'

/** Source of every component, to look for texts that bypass the translation files. */
const components = import.meta.glob<string>('./**/*.vue', { query: '?raw', import: 'default', eager: true })

/** Source of everything that is delivered, to look for the names of texts. */
const sources = import.meta.glob<string>(['./**/*.vue', './**/*.ts', '!./**/*.spec.ts'], { query: '?raw', import: 'default', eager: true })

/** All texts of a file as `path -> text`. */
function flatten(node: object, path = ''): Record<string, string> {
  return Object.fromEntries(
    Object.entries(node).flatMap(([key, value]) =>
      typeof value === 'string' ? [[path + key, value]] : Object.entries(flatten(value as object, `${path}${key}.`)),
    ),
  )
}

/** The `{names}` a text expects, without duplicates. */
const placeholders = (text: string) => [...new Set(text.match(/\{\w+\}/g) ?? [])].sort()

// Proves that both languages are complete and that no component carries its own display text (A-95).
describe('i18n', () => {
  afterEach(() => {
    i18n.global.locale.value = 'de'
  })

  it('has the same texts with the same placeholders and plural forms in both languages', () => {
    const german = flatten(de)
    const english = flatten(en)
    expect(Object.keys(english).sort()).toEqual(Object.keys(german).sort())
    for (const [key, text] of Object.entries(german)) {
      expect(placeholders(english[key]), key).toEqual(placeholders(text))
      expect(english[key].split('|').length, key).toBe(text.split('|').length)
      expect(english[key].trim(), key).not.toBe('')
    }
  })

  // Without this, a wrong name shows up on the page itself. Names put together from parts are not covered.
  it('has a text for every name in quotes', () => {
    const german = flatten(de)
    const groups = Object.keys(de).join('|')
    const names = Object.entries(sources).flatMap(([file, source]) =>
      [...source.matchAll(new RegExp(`'((?:${groups})(?:\\.\\w+)+)'`, 'g'))].map((match) => ({ file, name: match[1]! })),
    )
    expect(names.length).toBeGreaterThan(300)
    // Some components take the name of a group of texts.
    const texts = Object.keys(german)
    expect(names.filter(({ name }) => !texts.some((key) => key === name || key.startsWith(`${name}.`)))).toEqual([])
  })

  it('finds no fixed text in the templates', () => {
    expect(Object.keys(components).length).toBeGreaterThan(0)
    for (const [file, source] of Object.entries(components)) {
      const template = source.slice(source.indexOf('\n<template>'), source.lastIndexOf('</template>'))
      const text = template
        .replace(/<!--[\s\S]*?-->/g, '')
        .replace(/\{\{[\s\S]*?\}\}/g, '')
        .replace(/<\/?[a-z](?:"[^"]*"|[^">])*>/gi, '')
        // The product name is the same in every language.
        .replaceAll('RunnersDesk', '')
      expect(text.match(/\p{L}+/gu) ?? [], file).toEqual([])
    }
  })

  it.each([
    [['de-DE', 'en'], 'de'],
    [['de'], 'de'],
    [['en-GB', 'de'], 'en'],
    [['pl-PL', 'de-DE'], 'de'],
    [['pl'], 'en'],
    [[], 'en'],
  ])('picks for %j the language %s', (preferred, expected) => {
    expect(pickLanguage(preferred)).toBe(expected)
  })

  it('formats times and offsets for the language and cuts tenths', () => {
    const time = new Date(2026, 11, 21, 0, 5, 59, 960)
    expect(i18n.global.d(time, 'clock')).toBe('00:05:59,9')
    expect(i18n.global.n(offsetSeconds(30), 'offset')).toBe('+0,03')
    expect(i18n.global.n(offsetSeconds(-1234), 'offset')).toBe('-1,23')
    expect(i18n.global.n(offsetSeconds(-2), 'offset')).toBe('+0,00')
    i18n.global.locale.value = 'en'
    expect(i18n.global.d(time, 'clock')).toBe('00:05:59.9')
    expect(i18n.global.n(offsetSeconds(30), 'offset')).toBe('+0.03')
  })

  it('tells the document its language', () => {
    i18n.global.locale.value = 'en'
    applyToDocument()
    expect(document.documentElement.lang).toBe('en')
  })
})
