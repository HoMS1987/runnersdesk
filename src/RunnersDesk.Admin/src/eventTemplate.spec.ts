import { describe, expect, it } from 'vitest'
import { nextAfter } from './eventTemplate'

const now = new Date('2027-01-01T12:00:00')

// Proves that the suggested day keeps the weekday and lies ahead, and that the year in the name fits it.
describe('nextAfter', () => {
  it.each([
    ['a Saturday of last year', 'Herbstlauf 2026', '2026-10-10', 'Herbstlauf 2027', '2027-10-09'],
    ['an event whose next time is in a leap year', 'Osterlauf 2027', '2027-03-28', 'Osterlauf 2028', '2028-03-26'],
    ['an event of this year, which is still to come', 'Herbstlauf 2027', '2027-10-09', 'Herbstlauf 2028', '2028-10-07'],
    ['an event several years ago', 'Herbstlauf 2021', '2021-10-09', 'Herbstlauf 2027', '2027-10-09'],
    ['today as the next time', 'Neujahrslauf 2026', '2026-01-02', 'Neujahrslauf 2027', '2027-01-01'],
    ['a leap day', 'Schaltlauf 2028', '2028-02-29', 'Schaltlauf 2029', '2029-02-27'],
    ['the end of the year', 'Silvesterlauf 2026', '2026-12-31', 'Silvesterlauf 2027', '2027-12-30'],
    ['a name without the year', 'Herbstlauf', '2026-10-10', 'Herbstlauf', '2027-10-09'],
    ['a numbered event', '12. Herbstlauf 2026', '2026-10-10', '13. Herbstlauf 2027', '2027-10-09'],
    ['a numbered event that paused for some years', '9. Herbstlauf 2021', '2021-10-09', '10. Herbstlauf 2027', '2027-10-09'],
    ['a numbered event with a month inside its name', '4. Mailauf', '2026-05-09', '5. Mailauf', '2027-05-08'],
    ['a name that begins with a date', '1. Mai-Lauf 2026', '2026-05-01', '1. Mai-Lauf 2027', '2027-04-30'],
    ['a name that begins with another date', '3. Oktober Lauf', '2026-10-03', '3. Oktober Lauf', '2027-10-02'],
    ['a name that begins with a Sunday in Advent', '2. Advent-Lauf', '2026-12-06', '2. Advent-Lauf', '2027-12-05'],
    ['a distance at the beginning', '10 km von Musterdorf', '2026-10-10', '10 km von Musterdorf', '2027-10-09'],
    ['another number in the name', 'Lauf über 20260 m', '2026-10-10', 'Lauf über 20260 m', '2027-10-09'],
  ])('suggests the next time after %s', (_, name, day, nextName, nextDay) => {
    expect(nextAfter({ name, day }, now)).toEqual({ name: nextName, day: nextDay })
    expect(new Date(nextDay).getUTCDay()).toBe(new Date(day).getUTCDay())
  })
})
