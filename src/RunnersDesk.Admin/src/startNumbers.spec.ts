import { describe, expect, it } from 'vitest'
import type { Race } from './events'
import type { Registration } from './registrations'
import { fits, overlaps, planRace, suggestFirst, takenNumbers, waitingIn } from './startNumbers'

// Test data only; no real club or runner data.
const race = (id: string): Race => ({ id, name: id, distanceMeters: null, plannedStart: null, withoutScoring: false, entries: 0, ageClasses: null, certificateDesignId: null })
const races = [race('A'), race('B'), race('C')]
let ids = 0
const person = (raceId: string, number: number | null, lastName: string | null = 'Muster', firstName: string | null = 'Anna'): Registration => ({
  id: `p${ids++}`,
  raceId,
  number,
  firstName,
  lastName,
  gender: null,
  birthYear: null,
  birthDate: null,
  club: null,
  town: null,
  ageClass: null,
  hasTime: false,
  status: 'Regular',
  sameTime: false,
  deletesPerson: true,
  version: 1,
})
/** Several registrations for a race, numbered from a first number on, or all without one. */
const many = (raceId: string, count: number, from: number | null = null) =>
  Array.from({ length: count }, (_, i) => person(raceId, from === null ? null : from + i))
const suggested = (all: Registration[]) => Object.fromEntries(suggestFirst(waitingIn(races, all, 'de'), all))

// Proves that numbers follow the names, leave out those somebody has, and do not collide between the races.
describe('startNumbers', () => {
  it('puts those without a number in the order of the list, race by race', () => {
    const all = [
      person('B', null, 'Test', 'Ida'),
      person('A', null, 'Zander'),
      person('A', null, 'Öhm'),
      person('A', 7, 'Adler'),
      person('A', null, 'Öhm', 'Alex'),
      // A deleted person.
      person('A', null, null, null),
    ]
    const names = waitingIn(races, all, 'de').map(({ race, entries }) => [race.id, entries.map((r) => `${r.firstName} ${r.lastName}`)])
    expect(names).toEqual([
      ['A', ['Alex Öhm', 'Anna Öhm', 'Anna Zander']],
      ['B', ['Ida Test']],
    ])
  })

  it('leaves out numbers somebody has', () => {
    const all = [...many('A', 4), person('B', 2), person('B', 4), person('B', 99)]
    const plan = planRace(waitingIn(races, all, 'de')[0]!, 1, takenNumbers(all))
    expect([plan.numbers, plan.skipped]).toEqual([[1, 3, 5, 6], 2])
  })

  it.each([
    ['nobody has a number', () => [...many('A', 92), ...many('B', 100), ...many('C', 1)], { A: 1, B: 101, C: 201 }],
    ['a race fills more than a hundred', () => [...many('A', 100), ...many('B', 101), ...many('C', 1)], { A: 1, B: 101, C: 301 }],
    ['somebody comes late', () => [...many('A', 10, 1), ...many('A', 2), ...many('B', 5, 101), ...many('B', 1)], { A: 11, B: 106 }],
    ['there is no room after the numbers of the race', () => [...many('A', 99, 1), ...many('A', 3), ...many('B', 1, 101)], { A: 201 }],
    ['one race has numbers and another has none', () => [...many('B', 5, 301), ...many('B', 1), ...many('A', 2)], { A: 401, B: 306 }],
  ])('suggests a first number when %s', (_, all, expected) => {
    expect(suggested(all())).toEqual(expected)
  })

  it('names the races whose numbers overlap', () => {
    const all = [...many('A', 5), ...many('B', 5), ...many('C', 5)]
    const overlapping = (firsts: number[]) => {
      const plans = waitingIn(races, all, 'de').map((one, i) => planRace(one, firsts[i]!, new Set()))
      return overlaps(plans).map(([a, b]) => a.id + b.id)
    }
    expect(overlapping([1, 6, 11])).toEqual([])
    expect(overlapping([1, 5, 100])).toEqual(['AB'])
    expect(overlapping([10, 100, 6])).toEqual(['AC'])
  })

  it('knows the largest number', () => {
    const [two] = waitingIn(races, many('A', 2), 'de')
    expect([999_998, 999_999].map((first) => fits(planRace(two!, first, new Set())))).toEqual([true, false])
  })
})
