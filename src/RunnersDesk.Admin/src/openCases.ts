/** What only the club can decide after a race (A-57, A-111): missing times and equal ones. */
import type { RunnerStatus } from './registrations'

/** Somebody without a time, with a typed one, or with something the club has said about the result. */
export interface Case {
  id: string
  raceId: string
  number: number | null
  /** Null after the person was deleted. */
  firstName: string | null
  lastName: string | null
  /** Running time; null without one. */
  timeMs: number | null
  status: RunnerStatus
  /** The club still has to say something. */
  isOpen: boolean
  /** Why the club has disqualified somebody, in its own words. */
  reason: string | null
  /** Somebody has typed the time. Only such a time can be changed here. */
  isTimeTyped: boolean
}

/** Longest reason the server takes (RaceEntry.ReasonMaxLength). */
export const longestReason = 500

/** Runners of a race with exactly the same time. */
export interface SameTime {
  raceId: string
  timeMs: number
  isOpen: boolean
  runners: {
    id: string
    number: number | null
    firstName: string | null
    lastName: string | null
    /** Where the club has put the runner among them, from 1; null as long as it is open. The same position is a shared place. */
    position: number | null
  }[]
}

/** Answer of GET …/cases. */
export interface Cases {
  cases: Case[]
  sameTimes: SameTime[]
}

/** What the club can say about somebody without a result, in the order of the choice. */
export const statuses = ['DidNotStart', 'DidNotFinish', 'Disqualified'] as const
