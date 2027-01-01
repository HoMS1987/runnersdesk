/** The clubs, running groups and teams the runners start for (A-09). The server calls them teams, because the club is the one that uses RunnersDesk. */
import { plain } from './registrations'

/** One club in the answer of GET /api/teams. */
export interface RunnersClub {
  id: string
  /** The name as lists show it. */
  name: string
  /** How many people start for it or have started for it. */
  runners: number
  /** Other ways to write the name that lead to this club. */
  spellings: string[]
}

/** Answer of GET /api/teams. */
export interface RunnersClubs {
  teams: RunnersClub[]
  /** Suggestions: the ids of clubs that could be the same, the one with the most runners first. */
  similar: string[][]
}

/** Loads all clubs. */
export async function loadClubs(): Promise<RunnersClubs> {
  const response = await fetch('/api/teams')
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  return (await response.json()) as RunnersClubs
}

/**
 * Whether the search fits the name of a club or another spelling of it.
 * @param club The club.
 * @param search What somebody has typed.
 */
export function clubFits(club: RunnersClub, search: string): boolean {
  const wanted = plain(search)
  return [club.name, ...club.spellings].some((name) => plain(name).includes(wanted))
}
