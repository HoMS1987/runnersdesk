import { createI18n } from 'vue-i18n'
import de from './locales/de.json'
import en from './locales/en.json'

/** Languages with a translation file (A-95). A new one needs its file, an entry in `messages` and one here. */
export const languages = ['de', 'en'] as const

/** A language of the interface. */
export type Language = (typeof languages)[number]

/**
 * Picks the first language the person prefers and we have. English is the fallback, because someone whose browser
 * uses neither is more likely to read English than German.
 * @param preferred Language tags in order of preference, as in `navigator.languages`, e.g. `de-AT`.
 */
export function pickLanguage(preferred: readonly string[]): Language {
  for (const tag of preferred) {
    const language = languages.find((l) => l === tag.toLowerCase().split('-')[0])
    if (language) return language
  }
  return 'en'
}

/** Clock time with tenths. Intl cuts them instead of rounding, so 59.96 s never shows as 60.0. */
const clock = {
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  fractionalSecondDigits: 1,
  hourCycle: 'h23',
} as const

/** Time of day without seconds. */
const time = { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' } as const

/** Time of day to tell apart what happened within one minute. */
const seconds = { ...time, second: '2-digit' } as const

/** Date in digits; in English with the name of the month, because day and month are easily mixed up there. */
const date = { day: '2-digit', month: '2-digit', year: 'numeric' } as const
const dateInWords = { day: 'numeric', month: 'short', year: 'numeric' } as const

/** Day of an event. The weekday shows at once whether it is the right weekend. */
const day = { ...date, weekday: 'short' } as const
const dayInWords = { ...dateInWords, weekday: 'short' } as const

/** The weekday alone, for a sentence. */
const weekday = { weekday: 'long' } as const

/** Size of a file in megabytes. */
const size = { minimumFractionDigits: 1, maximumFractionDigits: 1 } as const

/** Difference between two clocks in seconds, always with a sign. */
const offset = { minimumFractionDigits: 2, maximumFractionDigits: 2, signDisplay: 'always' } as const

/** Translations and formats for the whole page. Components get them with `useI18n()`. */
export const i18n = createI18n({
  legacy: false,
  locale: pickLanguage(navigator.languages) as Language,
  fallbackLocale: 'en',
  // The type makes the build fail when English misses a text; the test compares both directions.
  messages: { de, en } satisfies Record<Language, typeof de>,
  datetimeFormats: { de: { clock, time, seconds, date, day, weekday }, en: { clock, time, seconds, date: dateInWords, day: dayInWords, weekday } },
  numberFormats: { de: { offset, size }, en: { offset, size } },
})

/** Sets the language of the document; screen readers choose their voice by it. The router sets the title. */
export function applyToDocument(): void {
  document.documentElement.lang = i18n.global.locale.value
}

/**
 * Seconds for the format `offset`.
 * @param offsetMs Clock difference in ms.
 * @returns The value rounded to hundredths. A tiny negative one becomes 0, so it shows as "+0.00" and not "-0.00".
 */
export function offsetSeconds(offsetMs: number): number {
  return Number((offsetMs / 1000).toFixed(2)) || 0
}

/**
 * Megabytes for the format `size`.
 * @param bytes Size in bytes.
 * @returns At least 0.1, so that a small file does not look empty.
 */
export function megabytes(bytes: number): number {
  return bytes && Math.max(bytes / 1_000_000, 0.1)
}
