/** The events of the club, and the one that is open (A-10, A-11). */
import { computed, inject, onUnmounted, provide, ref, watch, type ComputedRef, type InjectionKey, type Ref } from 'vue'
import type { AgeClassChoice } from './ageClasses'

/** How far an event is, as the server names it (RaceEventState.cs). */
export type EventState = 'Planned' | 'Running' | 'Closed'

/** One event in the answer of GET /api/events. */
export interface EventSummary {
  id: string
  name: string
  /** Its day as `2027-10-09`. */
  day: string
  location: string | null
  state: EventState
  /** How many people take part; somebody in two races counts once. */
  runners: number
  /** Somebody has a time. */
  hasTimes: boolean
  /** The event for practising, with invented people only. */
  isPractice: boolean
}

/** One race of an event. */
export interface Race {
  id: string
  name: string
  /** Its length; null if it is not known. */
  distanceMeters: number | null
  /** Planned start as `10:00:00`; null if there is none. */
  plannedStart: string | null
  /** Nobody gets a place. */
  withoutScoring: boolean
  /** How many are registered for it. */
  entries: number
  /** Its own age classes; null for those of the event. */
  ageClasses: AgeClassChoice | null
  /** The design of its last certificates; null for the one of RunnersDesk. */
  certificateDesignId: string | null
}

/** The ids of the races in which people get places. The others, for example for small children, need neither numbers nor age classes. */
export const scoredRaces = (races: readonly Race[]) => new Set(races.filter((race) => !race.withoutScoring).map((race) => race.id))

/** Answer of GET /api/events/{id}. */
export interface EventView {
  id: string
  name: string
  /** Its day as `2027-10-09`. */
  day: string
  location: string | null
  state: EventState
  /** Its age classes. */
  ageClasses: AgeClassChoice
  /** The age classes it can have. */
  ageClassChoices: AgeClassChoice[]
  races: Race[]
  /** When it was closed, in milliseconds since 1970; null as long as it is not. */
  closedAt: number | null
  /** The event for practising, with invented people only. */
  isPractice: boolean
}

/** What the pages get from {@link useEvent}. */
export interface OpenEvent {
  /** The open event; kept while a later load fails, null without one and before the first answer. */
  event: Readonly<Ref<EventView | null>>
  /** Why there is nothing newer: the server did not answer, or it does not know the event. */
  problem: Readonly<Ref<'' | 'loadFailed' | 'missing'>>
  /** Loads the event again, for example after a change. */
  reload: () => Promise<void>
}

const eventKey: InjectionKey<OpenEvent> = Symbol('event')

/**
 * Loads the open event and offers it to everything inside the calling component.
 * @param id The event from the address; undefined on pages outside an event.
 */
export function provideEvent(id: () => string | undefined): OpenEvent {
  const event = ref<EventView | null>(null)
  const problem = ref<'' | 'loadFailed' | 'missing'>('')
  /** Counts loads so a slow, older answer cannot overwrite a newer one. */
  let generation = 0

  async function reload(): Promise<void> {
    const mine = ++generation
    const wanted = id()
    if (event.value?.id !== wanted) event.value = null
    problem.value = ''
    if (!wanted) return
    try {
      const response = await fetch(`/api/events/${wanted}`)
      if (mine !== generation) return
      if (response.status === 404) {
        event.value = null
        problem.value = 'missing'
        return
      }
      if (!response.ok) throw new Error(`HTTP ${response.status}`)
      const body = (await response.json()) as EventView
      if (mine === generation) event.value = body
    } catch {
      if (mine === generation) problem.value = 'loadFailed'
    }
  }

  watch(id, reload, { immediate: true })
  onUnmounted(() => generation++)

  const open: OpenEvent = { event, problem, reload }
  provide(eventKey, open)
  return open
}

/** The event of the surrounding {@link provideEvent}. */
export function useEvent(): OpenEvent {
  const open = inject(eventKey)
  if (!open) throw new Error('useEvent needs provideEvent in a component around it')
  return open
}

/** Midnight at the start of a day of the server, on this computer. `new Date('2027-10-09')` alone would mean midnight in London. */
export function dateOf(day: string): Date {
  return new Date(`${day}T00:00:00`)
}

/** Whether a day of the server is over on this computer. */
export function isOver(day: string): boolean {
  const next = dateOf(day)
  next.setDate(next.getDate() + 1)
  return Date.now() >= next.getTime()
}

/** Whether the server takes this text of a field for a day. While somebody types the year 2027, the field already gives 0002 and 0202. */
export function isPlausibleDay(day: string): boolean {
  return /^(19|20)\d\d-/.test(day)
}

/** Why the server does not change an event (EventProblem in RaceEventStore.cs). */
export type EventRefusal = 'Closed' | 'NameTaken' | 'HasEntries' | 'ChangedMeanwhile' | 'AgeClassesGone'

/**
 * The event somebody most likely wants to open: the next one, or the last one that is not closed yet. Never the one for practising,
 * because it takes place on the day it was created and would hide the real next one.
 * @param events All events of the club.
 */
export function currentEvent(events: readonly EventSummary[]): EventSummary | undefined {
  const open = events
    .filter((event) => event.state !== 'Closed' && !event.isPractice)
    .sort((a, b) => a.day.localeCompare(b.day))
  return open.find((event) => !isOver(event.day)) ?? open.at(-1)
}

/** The reason the server gives for refusing a change (409); null for every other answer. */
export async function refusedBecause(response: Response): Promise<EventRefusal | null> {
  return response.status === 409 ? ((await response.json()) as { reason: EventRefusal }).reason : null
}

/** Whether something in the open event can be changed by this person. */
export function useEditable(event: Readonly<Ref<EventView | null>>, may: () => boolean): ComputedRef<boolean> {
  return computed(() => may() && event.value !== null && event.value.state !== 'Closed')
}
