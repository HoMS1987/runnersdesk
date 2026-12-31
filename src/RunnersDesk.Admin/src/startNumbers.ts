/**
 * Works out start numbers for registrations without one (A-15). The page shows this plan and sends exactly it, so nobody gets another number
 * than the one shown.
 */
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
  return races
    .map((race) => ({ race, entries: open.filter((r) => r.raceId === race.id) }))
    .filter(({ entries }) => entries.length > 0)
}

/**
 * The numbers from the first one on, without those somebody has.
 * @param waiting The race and those who need a number.
 * @param first The first number.
 * @param taken The numbers somebody has.
 */
export function planRace(waiting: Waiting, first: number, taken: ReadonlySet<number>): RacePlan {
  const numbers: number[] = []
  let skipped = 0
  for (let next = first; numbers.length < waiting.entries.length; next++) {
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
  // Those somebody has and those suggested here.
  const used = new Set(taken)
  const suggested = new Map<string, number>()
  for (const one of waiting) {
    const own = takenNumbers(registrations.filter((r) => r.raceId === one.race.id))
    let plan = planRace(one, own.size > 0 ? highest(own) + 1 : nextHundred(used), taken)
    // The numbers of another race are in the way. The next free hundred keeps the race together.
    const crowded = plan.skipped > 0 || plan.numbers.some((number) => used.has(number))
    if (crowded) plan = planRace(one, nextHundred(used), taken)

    suggested.set(one.race.id, plan.numbers[0]!)
    for (const number of plan.numbers) used.add(number)
  }
  return suggested
}

/** Every number somebody has. */
export const takenNumbers = (registrations: readonly Registration[]) => new Set(registrations.flatMap((r) => r.number ?? []))
/** Whether every number of the plan is one the server takes. */
export const fits = (plan: RacePlan) => plan.numbers.at(-1)! <= largest

/** The races that would share a number, as pairs. */
export function overlaps(plans: readonly RacePlan[]): [Race, Race][] {
  const pairs: [Race, Race][] = []
  plans.forEach((plan, index) => {
    const own = new Set(plan.numbers)
    // Only those after it, so that each pair is there once.
    for (const other of plans.slice(index + 1)) {
      if (other.numbers.some((number) => own.has(number))) pairs.push([plan.race, other.race])
    }
  })
  return pairs
}

/** The largest of the numbers; 0 if there are none. Not Math.max(...numbers), because browsers limit the number of arguments. */
const highest = (numbers: Iterable<number>) => [...numbers].reduce((a, b) => Math.max(a, b), 0)
/** The first number of the next hundred nobody uses, such as 201 after 101 to 134; 1 if there are none. */
const nextHundred = (used: ReadonlySet<number>) => Math.ceil(highest(used) / 100) * 100 + 1
