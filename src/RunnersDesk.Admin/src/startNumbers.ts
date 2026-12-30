/** Works out start numbers for registrations without one (A-15). The page shows this plan and sends exactly it, so nobody gets another number than the one shown. */
import type { Race } from './events'
import { byName, type Registration } from './registrations'

/** Largest start number the server takes (ImportedRunner.cs). */
const largest = 999_999

/** The registrations of a race without a start number, in the order in which they get one. Deleted people get none. */
export interface Waiting {
  race: Race
  /** Sorted by name, as in the list. */
  entries: Registration[]
}

/** The numbers for one race. */
export interface RacePlan extends Waiting {
  /** One for each registration, in the same order. */
  numbers: number[]
  /** How many numbers in between somebody has already; they are left out. */
  skipped: number
}

/** Who still needs a number, for each race with somebody who does. */
export function waitingIn(races: readonly Race[], registrations: readonly Registration[], language: string): Waiting[] {
  const open = registrations.filter((r) => r.number === null && r.lastName !== null).sort(byName(language))
  return races.map((race) => ({ race, entries: open.filter((r) => r.raceId === race.id) })).filter(({ entries }) => entries.length > 0)
}

/** The numbers from the first one on, without those somebody has. */
export function planRace(waiting: Waiting, first: number, taken: ReadonlySet<number>): RacePlan {
  const numbers: number[] = []
  let next = first
  let skipped = 0
  for (; numbers.length < waiting.entries.length; next++) {
    if (taken.has(next)) skipped++
    else numbers.push(next)
  }
  return { ...waiting, numbers, skipped }
}

/**
 * A first number for each race: after the numbers the race has already, otherwise the next hundred, so that the races are easy to tell apart and
 * there is room for late entries.
 */
export function suggestFirst(waiting: readonly Waiting[], registrations: readonly Registration[]): Map<string, number> {
  const taken = takenNumbers(registrations)
  /** Those somebody has and those suggested here. */
  const used = new Set(taken)
  const suggested = new Map<string, number>()
  for (const one of waiting) {
    const own = registrations.flatMap((r) => (r.raceId === one.race.id && r.number !== null ? r.number : []))
    let first = own.length ? highest(own) + 1 : nextHundred(used)
    const { numbers, skipped } = planRace(one, first, taken)
    if (skipped > 0 || numbers.some((number) => used.has(number))) first = nextHundred(used)
    suggested.set(one.race.id, first)
    for (const number of planRace(one, first, taken).numbers) used.add(number)
  }
  return suggested
}

/** Every number somebody has. */
export const takenNumbers = (registrations: readonly Registration[]) => new Set(registrations.flatMap((r) => r.number ?? []))
/** Whether every number of the plan is one the server takes. */
export const fits = (plan: RacePlan) => plan.numbers.at(-1)! <= largest

/** The races whose numbers overlap, as pairs. */
export function overlaps(plans: readonly RacePlan[]): [Race, Race][] {
  return plans.flatMap((plan, index) => {
    const own = new Set(plan.numbers)
    return plans.slice(index + 1).filter((other) => other.numbers.some((number) => own.has(number))).map((other): [Race, Race] => [plan.race, other.race])
  })
}

// Not Math.max(...numbers): thousands of arguments are more than some browsers take.
const highest = (numbers: Iterable<number>) => [...numbers].reduce((a, b) => Math.max(a, b), 0)
const nextHundred = (used: ReadonlySet<number>) => Math.ceil(highest(used) / 100) * 100 + 1
