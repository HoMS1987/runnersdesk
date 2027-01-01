/** Works out where an event stands: which step comes next and what is still open. */
import { isOver, scoredRaces, type EventView } from './events'
import { isOpenCase, needsNumber, type Registration } from './registrations'
import type { Right } from './session'

/** The way through an event, in this order. */
export const stages = ['prepare', 'registration', 'raceDay', 'results', 'closing'] as const
export type Stage = (typeof stages)[number]

/** What to do next. */
export interface NextStep {
  /** Its texts are below `eventOverview.next` in the translations. */
  key: 'races' | 'registrations' | 'numbers' | 'raceDay' | 'cases' | 'results' | 'closing'
  stage: Stage
  /** What somebody must be allowed to do for it. */
  right: Right
  /** The page for it, below the address of the event. */
  page: string
}

/**
 * The next step of an event; null once it is closed.
 * @param event The event.
 * @param registrations All its registrations.
 */
export function nextStep(event: EventView, registrations: readonly Registration[]): NextStep | null {
  if (event.state === 'Closed') return null
  if (event.races.length === 0) return { key: 'races', stage: 'prepare', right: 'ManageEvents', page: 'prepare' }
  if (registrations.length === 0) {
    return { key: 'registrations', stage: 'registration', right: 'ManageRegistrations', page: 'registrations/file' }
  }
  // Once there are times, the race is over. Whoever has no number yet is then among those without a time.
  if (registrations.some((r) => r.hasTime)) {
    if (registrations.some(isOpenCase(event.races))) return { key: 'cases', stage: 'raceDay', right: 'ManageTimes', page: 'times/open' }
    // Lists and certificates are usually made on race day. From the next day on it matters more that nobody forgets to close the event:
    // until then a move or another club still changes its results.
    return isOver(event.day)
      ? { key: 'closing', stage: 'closing', right: 'ManageTimes', page: 'closing' }
      : { key: 'results', stage: 'results', right: 'SeeRegistrations', page: 'results' }
  }
  // A race without scoring can do without numbers, so it must not hold up everything else.
  const scored = scoredRaces(event.races)
  if (registrations.some((r) => needsNumber(r) && scored.has(r.raceId))) {
    return { key: 'numbers', stage: 'registration', right: 'ManageRegistrations', page: 'registrations/numbers' }
  }
  return { key: 'raceDay', stage: 'raceDay', right: 'ManageTimes', page: 'times/file' }
}

/** Name of the task that has a right somebody else may lack, as in ClubTasks (Rights.cs). */
export const taskWith: Partial<Record<Right, string>> = {
  ManageEvents: 'Administration',
  ManageRegistrations: 'Registration',
  ManageTimes: 'Results',
}
