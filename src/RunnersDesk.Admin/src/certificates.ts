/** Certificates the club designs itself (A-64): their data, and what the pages calculate with it. */
import { i18n } from './i18n'

/** Fonts of a certificate, as the server names them (CertificateTemplate.cs). */
export const certificateFonts = ['Sans', 'Serif'] as const
/** One of {@link certificateFonts}. */
export type CertificateFont = (typeof certificateFonts)[number]
/** Where the text stands in its field. */
export const alignments = ['Center', 'Left', 'Right'] as const

/** One line of text. All lengths are in millimetres from the upper left corner. */
export interface CertificateField {
  /** The text with placeholders such as `{name}`. */
  text: string
  left: number
  top: number
  width: number
  /** Height of the letters in points. */
  size: number
  font: CertificateFont
  bold: boolean
  /** Colour as `#14206B`. */
  color: string
  alignment: (typeof alignments)[number]
  /** A line above the text, for a signature. */
  lineAbove: boolean
}

/** A part of the page in millimetres. */
export interface Area {
  left: number
  top: number
  width: number
  height: number
}

/** Everything on a certificate but its background. */
export interface CertificateTemplate {
  fields: CertificateField[]
  /** Where the logo of the club stands; null without it. */
  logo: Area | null
  pageWidth: number
  pageHeight: number
}

/** What lies behind the texts. */
export type BackgroundKind = 'None' | 'Pdf' | 'Picture'

/** One design in the answer of GET /api/certificate-designs. */
export interface DesignSummary {
  id: string
  name: string
  pageWidth: number
  pageHeight: number
  background: BackgroundKind
  /** It shows a place, so somebody has to choose which one. */
  namesPlace: boolean
}

/** Answer of GET /api/certificate-designs/{id}. */
export interface CertificateDesign {
  id: string
  name: string
  template: CertificateTemplate
  background: BackgroundKind
  /** Changes with the file. */
  backgroundId: string | null
}

/** Values for the placeholders; null for what a person does not have. */
export type SampleValues = Record<string, string | null>

/** Answer of GET /api/certificate-designs/samples. */
export interface Samples {
  ordinary: SampleValues
  /** A name and a club about as long as they get. */
  longest: SampleValues
}

/** Where the server keeps the designs. */
export const designsAddress = '/api/certificate-designs'
/** Most fields of a design and longest text of a field (CertificateDesignEndpoints.cs). */
export const maxFields = 60
export const maxTextLength = 200
/** Longest name of a design (CertificateDesign.cs). */
export const maxNameLength = 100
/** Largest background in bytes (CertificateDesignEndpoints.cs). */
export const maxBackgroundBytes = 10 * 1024 * 1024
/** Shortest and longest side of a page in millimetres. */
export const pageLimits = { min: 50, max: 1000 } as const

/** A point, the unit of letters, in millimetres. */
export const millimetersPerPoint = 25.4 / 72
/** Height of a line of text, compared with its letters (CertificatePdf.cs). */
export const lineHeight = 1.2

/** Placeholders in the order in which the page offers them (CertificatePlaceholders.cs). */
export const placeholders = ['name', 'place', 'ranking', 'time', 'race', 'event', 'date', 'club', 'ageClass', 'gender', 'number'] as const
/** One of {@link placeholders}. */
type Placeholder = (typeof placeholders)[number]

/** Name of a placeholder in the language of the page. */
const labelOf = (name: Placeholder) => i18n.global.t(`certificates.values.${name}`)

/** The text as people read and write it: `{name}` becomes `[Name]`. */
export const toShown = (stored: string) =>
  stored.replace(/\{([^{}]*)\}/g, (whole, name) => {
    const known = placeholders.find((one) => one === name)
    return known ? `[${labelOf(known)}]` : whole
  })

/**
 * The text as the server stores it: `[Name]` becomes `{name}`, no matter how somebody writes it.
 * @returns The text, and everything in brackets that is no placeholder. Curly brackets mean something to the server only, so they count as well.
 */
export function toStored(shown: string): { text: string; unknown: string[] } {
  const unknown: string[] = shown.match(/\{[^{}]*\}/g) ?? []
  const text = shown.replace(/\[([^[\]]*)\]/g, (whole, label: string) => {
    const known = placeholders.find((name) => labelOf(name).toLowerCase() === label.trim().toLowerCase())
    if (known) return `{${known}}`
    unknown.push(whole)
    return whole
  })
  return { text, unknown }
}

/** The text of a field for one person; null if something is missing, because then the whole field is left out. */
export function fill(text: string, values: SampleValues): string | null {
  let complete = true
  const filled = text.replace(/\{([^{}]*)\}/g, (_, name: string) => {
    const value = values[name]?.trim()
    if (!value) complete = false
    return value ?? ''
  })
  return complete ? filled : null
}

/** Usual sizes of a page in millimetres, each as width and height. */
export const pageFormats = { A4Portrait: [210, 297], A4Landscape: [297, 210], A5Portrait: [148, 210], A5Landscape: [210, 148] } as const
/** Key of a usual size. */
export type PageFormat = keyof typeof pageFormats

/** The usual size a page has; null for another one. Programs round differently, so half a millimetre does not count. */
export const formatOf = (width: number, height: number): PageFormat | null =>
  (Object.keys(pageFormats) as PageFormat[]).find((key) => {
    const [usualWidth, usualHeight] = pageFormats[key]
    return Math.abs(usualWidth - width) <= 0.5 && Math.abs(usualHeight - height) <= 0.5
  }) ?? null

/** What can be added to a certificate. The texts of all but the logo are in the translations. */
export const additions = ['name', 'place', 'ranking', 'time', 'event', 'date', 'club', 'number', 'text', 'signature', 'logo'] as const
/** One of {@link additions}. */
export type Addition = (typeof additions)[number]
/** Height of the letters in points on A4 for each of them. */
const sizes: Record<Exclude<Addition, 'logo'>, number> = { name: 34, place: 30, ranking: 15, time: 18, event: 20, date: 13, club: 14, number: 12, text: 16, signature: 10 }

/** One decimal is as exact as a printer. */
const round = (value: number) => Math.round(value * 10) / 10

/** A new field in the lower part of the page, as wide as the other ones on a page of this size. */
export function newField(kind: Exclude<Addition, 'logo'>, page: CertificateTemplate): CertificateField {
  const share = kind === 'signature' ? 0.3 : 0.76
  const scale = Math.min(page.pageWidth / 210, page.pageHeight / 297)
  return {
    text: toStored(i18n.global.t(`certificates.newTexts.${kind}`)).text,
    left: round((page.pageWidth * (1 - share)) / 2),
    top: round(page.pageHeight * 0.76),
    width: round(page.pageWidth * share),
    size: Math.max(4, round(sizes[kind] * scale)),
    font: kind === 'name' || kind === 'place' || kind === 'event' ? 'Serif' : 'Sans',
    bold: kind === 'name' || kind === 'place',
    color: '#12151C',
    alignment: 'Center',
    lineAbove: kind === 'signature',
  }
}

/** The logo at the top of the page, where the certificate of RunnersDesk has it. */
export const newLogo = (page: CertificateTemplate): Area => ({
  left: round(page.pageWidth * 0.355),
  top: round(page.pageHeight * 0.07),
  width: round(page.pageWidth * 0.29),
  height: round(page.pageHeight * 0.11),
})

/** So much of something always stays on the page, otherwise nobody could get hold of it again. */
const keptOnPage = 5
/** Within this distance in millimetres something jumps to the middle. */
const snapDistance = 2

/**
 * Where something goes that somebody moves.
 * @param left Wanted distance from the left edge.
 * @param top Wanted distance from the upper edge.
 * @param width Its width.
 * @param page The page.
 * @param snap It jumps to the middle of the page if it is close. With the arrow keys it does not, or it could never leave the middle.
 */
export function placeAt(left: number, top: number, width: number, page: CertificateTemplate, snap: boolean): { left: number; top: number; centered: boolean } {
  const middle = (page.pageWidth - width) / 2
  const centered = snap && Math.abs(left - middle) < snapDistance
  const inside = Math.min(Math.max(Math.round(left), keptOnPage - width), page.pageWidth - keptOnPage)
  return {
    left: round(centered ? middle : inside),
    top: round(Math.min(Math.max(Math.round(top), 0), page.pageHeight - keptOnPage)),
    centered,
  }
}
