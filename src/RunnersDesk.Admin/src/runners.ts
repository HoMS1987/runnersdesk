/** The file of all runners of the club, whatever event they come from (A-01 to A-03). */
import { birthOf, plain, type genders, type RunnerStatus } from './registrations'

/** One person in the answer of GET /api/runners. */
export interface RunnerSummary {
  id: string
  firstName: string
  lastName: string
  birthYear: number | null
  club: string | null
  town: string | null
  /** Whether the person agreed to being remembered for later races (A-34). */
  agreed: boolean
  /** Name of the latest event the person is registered for; null without one. */
  lastEvent: string | null
  /** Its day as `2027-10-09`. */
  lastDay: string | null
  /** Was not there for so long that the data can be deleted. */
  due: boolean
}

/** Answer of GET /api/runners/keeping: how long the data of runners is kept. */
export interface Keeping {
  /** After how many years without a race the club is asked to tidy up. */
  years: number
  /** Limits of the server for {@link years}. */
  fewestYears: number
  mostYears: number
}

/** Loads how long the data of runners is kept. */
export async function loadKeeping(): Promise<Keeping> {
  const response = await fetch('/api/runners/keeping')
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  return (await response.json()) as Keeping
}

/** A race somebody was registered for. */
export interface Participation {
  /** The registration. */
  id: string
  eventId: string
  eventName: string
  /** Day of the event as `2027-10-09`. */
  day: string
  raceName: string
  /** Running time in milliseconds, rounded for the results. */
  timeMs: number | null
  /** Place among all; null without one, and as long as the club has not decided about an equal time. */
  place: number | null
  ageClass: string | null
  ageClassPlace: number | null
  status: RunnerStatus
}

/** Answer of GET /api/runners/{id}. */
export interface RunnerView {
  id: string
  firstName: string
  lastName: string
  gender: (typeof genders)[number] | null
  birthYear: number | null
  /** Date of birth as `1987-10-03`. */
  birthDate: string | null
  club: string | null
  town: string | null
  email: string | null
  phone: string | null
  /** Day of the consent as `2026-10-10`; null without one. */
  agreedOn: string | null
  /** Result lists leave out the name. */
  hideName: boolean
  /** The server refuses a change that is based on an old version. */
  version: number
  /** The races, the latest first. */
  participations: Participation[]
  /** The names of all clubs, so that nobody writes the same one in two ways. */
  clubs: string[]
}

/** What can be changed about a person. Texts are as in the fields, so an empty one means that nothing is known. */
export interface RunnerInput {
  firstName: string
  lastName: string
  birth: string
  gender: string
  club: string
  town: string
  email: string
  phone: string
  agreed: boolean
  hideName: boolean
}

/**
 * The fields for a stored person.
 * @param from The person.
 * @param language Language of the interface; it decides how a date is written.
 */
export function runnerInput(from: RunnerView, language: string): RunnerInput {
  return {
    firstName: from.firstName,
    lastName: from.lastName,
    birth: birthOf(from, language),
    gender: from.gender ?? '',
    club: from.club ?? '',
    town: from.town ?? '',
    email: from.email ?? '',
    phone: from.phone ?? '',
    agreed: from.agreedOn !== null,
    hideName: from.hideName,
  }
}

/** By what the list can be sorted. */
export const runnerOrders = ['name', 'year', 'club', 'last'] as const
/** One of {@link runnerOrders}. */
export type RunnerOrder = (typeof runnerOrders)[number]

/**
 * Compares two people for sorting. Whoever lacks the value stands at the end, and people with the same value are sorted by name.
 * @param order By what to sort.
 * @param language The language whose alphabet counts.
 */
export function byOrder(order: RunnerOrder, language: string): (a: RunnerSummary, b: RunnerSummary) => number {
  const collator = new Intl.Collator(language, { numeric: true })
  const byName = (a: RunnerSummary, b: RunnerSummary) =>
    collator.compare(a.lastName, b.lastName) || collator.compare(a.firstName, b.firstName)
  const valueOf: Record<RunnerOrder, (runner: RunnerSummary) => string | null> = {
    name: () => '',
    year: (runner) => runner.birthYear?.toString() ?? null,
    club: (runner) => runner.club ?? runner.town,
    last: (runner) => runner.lastDay,
  }
  // The latest event comes first, everything else begins with the smallest value.
  const direction = order === 'last' ? -1 : 1
  return (a, b) => {
    const [first, second] = [valueOf[order](a), valueOf[order](b)]
    // 0 with a value and 1 without one.
    const missing = Number(first === null) - Number(second === null)
    return missing || direction * collator.compare(first ?? '', second ?? '') || byName(a, b)
  }
}

/**
 * People with the same name who could be the same person: the year of birth is equal, or one of the two is not known.
 * @param known Everybody the club has.
 * @param firstName The typed first name.
 * @param lastName The typed last name.
 * @param year The year of birth, if one was typed.
 */
export function possibleDuplicates(known: readonly RunnerSummary[], firstName: string, lastName: string, year: number | null): RunnerSummary[] {
  const [first, last] = [plain(firstName), plain(lastName)]
  if (!first || !last) return []
  return known.filter((runner) => {
    const sameName = plain(runner.firstName) === first && plain(runner.lastName) === last
    const sameYear = year === null || runner.birthYear === null || runner.birthYear === year
    return sameName && sameYear
  })
}
