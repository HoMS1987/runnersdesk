/** Age classes (A-22, A-23): their data, and what the pages work out with it. */

/** Address of the endpoints. */
export const ageClassesAddress = '/api/age-classes'
/** Limits of the server (AgeClassEndpoints.cs). */
export const maxSetName = 100
export const maxClassName = 20
export const highestAge = 120

/** Where the age classes of an event come from. `Kept` means that only this event or race still has them. */
export type AgeClassSource = 'Delivered' | 'Own' | 'Kept'

/** Age classes that can be chosen for an event or a race. */
export interface AgeClassChoice {
  /** What is sent when they are chosen. */
  key: string
  name: string
  source: AgeClassSource
}

/** Which age counts: the one reached in the year of the race, or the one on its day. */
export type AgeReference = 'CalendarYear' | 'EventDate'

/** The names a class has, one for each gender or one for everybody. */
export const genderKeys = ['female', 'male', 'nonBinary'] as const
export const nameKeys = [...genderKeys, 'everybody'] as const
/** One of {@link nameKeys}. */
export type NameKey = (typeof nameKeys)[number]

/** The class that starts at an age, as the server stores it. It ends where the next one starts. */
export type AgeClassRow = { minAge: number } & Record<NameKey, string | null>

/** An event that is not closed and uses age classes of the club. */
export interface AgeClassUse {
  eventId: string
  name: string
  /** The races that use them on their own; empty if the whole event does. */
  races: string[]
  /** How many registrations get their age class from them. */
  entries: number
}

/** One set of age classes in the answer of GET /api/age-classes. */
export interface AgeClassSet {
  /** Null for those that come with RunnersDesk. */
  id: string | null
  name: string
  reference: AgeReference
  rows: AgeClassRow[]
  usedBy: AgeClassUse[]
}

/** Answer of GET /api/age-classes. */
export interface AgeClassOverview {
  own: AgeClassSet[]
  delivered: AgeClassSet[]
}

/** A class while somebody edits it. Everything is text, because a field can also be empty or hold something else. */
export type EditedClass = { id: string; from: string } & Record<NameKey, string>

/** Loads all age classes. */
export async function loadAgeClasses(): Promise<AgeClassOverview> {
  const response = await fetch(ageClassesAddress)
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  return (await response.json()) as AgeClassOverview
}

let lastId = 0
/** A new id for a line of the table. */
const nextId = () => `class-${++lastId}`

/** A stored class for editing. */
export function toEdited(row: AgeClassRow): EditedClass {
  return {
    id: nextId(),
    from: String(row.minAge),
    female: row.female ?? '',
    male: row.male ?? '',
    nonBinary: row.nonBinary ?? '',
    everybody: row.everybody ?? '',
  }
}

/** An edited class as the server takes it. Names of the other kind were only kept in case somebody switches back. */
export function toRow(edited: EditedClass, apart: boolean): AgeClassRow {
  return {
    minAge: ageOf(edited.from) ?? NaN,
    female: apart ? edited.female.trim() : null,
    male: apart ? edited.male.trim() : null,
    nonBinary: apart ? edited.nonBinary.trim() : null,
    everybody: apart ? null : edited.everybody.trim(),
  }
}

/** The age in a field; null if it is none the server takes. */
export function ageOf(text: string): number | null {
  const trimmed = text.trim()
  return /^\d{1,3}$/.test(trimmed) && Number(trimmed) <= highestAge ? Number(trimmed) : null
}

/** The names that count, without empty ones. */
export function namesOf(names: Record<NameKey, string | null>, apart: boolean): string[] {
  const keys: readonly NameKey[] = apart ? genderKeys : ['everybody']
  return keys.map((key) => names[key]?.trim() ?? '').filter((name) => name !== '')
}

/** All classes by age. One without a usable age comes last, where somebody finds it. */
export function byAge(classes: readonly EditedClass[]): EditedClass[] {
  const rank = (one: EditedClass) => ageOf(one.from) ?? Infinity
  return [...classes].sort((a, b) => (rank(a) === rank(b) ? 0 : rank(a) - rank(b)))
}

/** The last age before the next class starts; null if there is no older one. */
export function lastAge(classes: readonly EditedClass[], from: number): number | null {
  const later = classes.map((one) => ageOf(one.from)).filter((age) => age !== null && age > from) as number[]
  return later.length ? Math.min(...later) - 1 : null
}

/** What is wrong with a class. */
export type ClassProblem = 'age' | 'ageTwice' | 'noName' | 'nameTwice'

/** Finds the first problem of every class that has one. */
export function findProblems(classes: readonly EditedClass[], apart: boolean): Map<string, ClassProblem> {
  const ages = classes.map((one) => ageOf(one.from))
  const names = classes.flatMap((one) => namesOf(one, apart)).map((name) => name.toLowerCase())
  const isTwice = <T>(all: readonly T[], one: T) => all.indexOf(one) !== all.lastIndexOf(one)
  const problems = new Map<string, ClassProblem>()
  for (const [i, one] of classes.entries()) {
    const own = namesOf(one, apart).map((name) => name.toLowerCase())
    if (ages[i] === null) problems.set(one.id, 'age')
    else if (isTwice(ages, ages[i])) problems.set(one.id, 'ageTwice')
    else if (!own.length) problems.set(one.id, 'noName')
    else if (own.some((name) => isTwice(names, name))) problems.set(one.id, 'nameTwice')
  }
  return problems
}

/** Replaces a number in a name; null if the name does not contain it. The number has to be whole, so that 3 is not found in 30 or 13. */
function replaceNumber(name: string, before: string, number: number, by: number): string | null {
  const whole = new RegExp(`(?<!\\d)${before}${number}(?!\\d)`)
  return whole.test(name) ? name.replace(whole, `${before}${by}`) : null
}

/** What adding a class does. */
export interface Addition {
  /** Names for the new class. */
  names: Record<NameKey, string>
  /** The class before it, which gets shorter, with its names after that; null if there is none. */
  before: EditedClass | null
}

/**
 * Suggests names for a class that starts at an age, in the style of the others: after "F30" comes "F35".
 *
 * Classes such as U14 are named after the age they end before. If a new class starts within one, the new one ends there and takes over its name,
 * and the older part gets another one: from 12 on, U14 becomes U12 and U14.
 * @param classes The classes there are.
 * @param age Where the new one starts. No other starts there.
 */
export function suggest(classes: readonly EditedClass[], age: number): Addition {
  const sorted = byAge(classes).filter((one) => ageOf(one.from) !== null)
  const before = sorted.filter((one) => ageOf(one.from)! < age).at(-1) ?? null
  const last = lastAge(sorted, age)
  const end = last === null ? null : last + 1
  const names = {} as Record<NameKey, string>
  const shortened = before && { ...before }

  for (const key of nameKeys) {
    // The same name with another number, for a class named after its end or after its start. Null if it is named otherwise, such as "Frauen".
    const asUnder = (one: EditedClass, by: number) => {
      const itsLast = lastAge(sorted, ageOf(one.from)!)
      return itsLast === null ? null : replaceNumber(one[key], 'U', itsLast + 1, by)
    }
    const asFrom = (one: EditedClass) => replaceNumber(one[key], '', ageOf(one.from)!, age)
    const first = (find: (one: EditedClass) => string | null) => sorted.map(find).find((name) => name !== null)

    const renamed = before && end !== null ? asUnder(before, age) : null
    if (renamed !== null) {
      names[key] = before![key]
      shortened![key] = renamed
      continue
    }
    // Only classes for the young are named after their end, up to U23.
    const isYoung = age < 20 && end !== null && end <= 23
    const prefix = { female: 'W', male: 'M', nonBinary: 'NB', everybody: '' }[key]
    // Without a name for this gender anywhere, as in the classes of the WMA, there is none here either.
    const isUsed = key === 'everybody' || !sorted.length || sorted.some((one) => one[key].trim() !== '')
    const styled = (before && asFrom(before)) ?? (isYoung ? first((one) => asUnder(one, end)) : first(asFrom))
    names[key] = isUsed ? (styled ?? `${prefix}${isYoung ? `U${end}` : age}`) : ''
  }
  return { names, before: shortened }
}

/** Gives every class the names it needs after the switch between "apart" and "together", unless it had some already. */
export function fillNames(classes: readonly EditedClass[], apart: boolean): EditedClass[] {
  if (classes.some((one) => namesOf(one, apart).length)) return [...classes]
  return classes.map((one) => {
    if (apart) {
      const name = one.everybody.trim()
      // "W30", but "W bis 64".
      const gap = /^(U?\d|$)/.test(name) ? '' : ' '
      return { ...one, female: `W${gap}${name}`, male: `M${gap}${name}`, nonBinary: `NB${gap}${name}` }
    }
    const female = one.female.trim()
    const common = female.startsWith('W') && one.male.trim() === `M${female.slice(1)}` ? female.slice(1).trim() : ''
    const from = ageOf(one.from)
    const last = from === null ? null : lastAge(classes, from)
    const span = last === null ? `${one.from}+` : `${one.from}–${last}`
    return { ...one, everybody: common && common !== 'HK' ? common : span }
  })
}

/** The class somebody of an age belongs to; null for none. */
export function classAt(classes: readonly EditedClass[], age: number): EditedClass | null {
  return byAge(classes).filter((one) => (ageOf(one.from) ?? Infinity) <= age).at(-1) ?? null
}
