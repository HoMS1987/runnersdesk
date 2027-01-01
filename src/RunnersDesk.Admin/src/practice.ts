/** The practice event: everything can be tried out in it with invented people, without touching anything real. */
import { send } from './session'

/** Answer of GET /api/practice. */
export interface Practice {
  /** The club wants to see it in the interface. */
  isOffered: boolean
  /** The practice event; null if there is none. */
  eventId: string | null
}

/** What can be done with the practice event as a whole. */
export type PracticeAction = 'create' | 'restart' | 'delete'

/** What became of it: the event to go on with (null after deleting), or the key of the text for what went wrong. */
export type PracticeOutcome = { eventId: string | null } | { problem: string }

/** Loads whether there is a practice event. Throws if the server does not answer. */
export async function loadPractice(): Promise<Practice> {
  const response = await fetch('/api/practice')
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  return (await response.json()) as Practice
}

/**
 * Creates the practice event, begins it again or deletes it.
 * @param action What to do.
 * @param name What a new one is called.
 */
export async function changePractice(action: PracticeAction, name: string): Promise<PracticeOutcome> {
  try {
    const response = action === 'delete'
      ? await fetch('/api/practice', { method: 'DELETE' })
      : await send('POST', '/api/practice', { name, again: action === 'restart' })
    // Somebody else has created one meanwhile, or has switched practising off.
    if (response.status === 409) return { problem: `practice.refused.${((await response.json()) as { reason: string }).reason}` }
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    if (action === 'delete') return { eventId: null }
    return { eventId: ((await response.json()) as { id: string }).id }
  } catch {
    return { problem: `practice.${action}.failed` }
  }
}
