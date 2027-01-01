/** What a new event suggests from an earlier one (A-10). */
import type { EventSummary } from './events'

/** Name and day for the next time an event takes place. */
export interface NextEvent {
  name: string
  /** As `2027-10-09`. */
  day: string
}

/**
 * The number of a yearly event at the beginning of its name, as in "12. Herbstlauf".
 * Followed by a whole word for a month or Advent it is a date, as in "1. Mai-Lauf", and means the same every year.
 */
const numberOfEvent = /^\d+(?=\.\s+(?!(?:Januar|Februar|März|April|Mai|Juni|Juli|August|September|Oktober|November|Dezember|Advent)(?!\p{L})))/iu

/**
 * Suggests the next time of a yearly event: the same weekday around the same date, and the year and the number in the name counted on.
 * It is never in the past, also if the event took place several years ago.
 * @param event The earlier event.
 * @param now The time on this computer.
 */
export function nextAfter(event: Pick<EventSummary, 'name' | 'day'>, now = new Date()): NextEvent {
  // All days are midnight in UTC, where no change of the clock makes a day shorter or longer.
  const [year, month, dayOfMonth] = event.day.split('-').map(Number) as [number, number, number]
  const today = Date.UTC(now.getFullYear(), now.getMonth(), now.getDate())
  const weekday = new Date(Date.UTC(year, month - 1, dayOfMonth)).getUTCDay()

  let nextYear = year
  let next: Date
  do {
    nextYear++
    next = new Date(Date.UTC(nextYear, month - 1, dayOfMonth))
    next.setUTCDate(next.getUTCDate() + daysToNearest(weekday, next.getUTCDay()))
  } while (next.getTime() < today)

  // Only the year itself, not a part of a longer number.
  const yearInName = new RegExp(`(?<!\\d)${year}(?!\\d)`, 'g')
  return {
    name: event.name
      .replace(yearInName, String(nextYear))
      // By one, also after a break of several years: only events that took place count.
      .replace(numberOfEvent, (number) => String(Number(number) + 1)),
    day: next.toISOString().slice(0, 10),
  }
}

/** Days from one weekday to the nearest other one, at most three in each direction. Weekdays count from 0 to 6. */
function daysToNearest(wanted: number, given: number): number {
  const ahead = (wanted - given + 7) % 7
  return ahead > 3 ? ahead - 7 : ahead
}
