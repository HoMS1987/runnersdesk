/** The registrations of the open event (A-31, A-37). */
import { onUnmounted, ref, watch, type Ref } from 'vue'
import { scoredRaces, type Race } from './events'

/** Genders as the server names them (AgeClass.cs), in the order of the choice. */
export const genders = ['Female', 'Male', 'NonBinary'] as const

/** What the club has said about somebody's result, as the server names it (Places.cs). */
export type RunnerStatus = 'Regular' | 'DidNotStart' | 'DidNotFinish' | 'Disqualified'

/** One registration in the answer of GET /api/events/{id}/registrations. */
export interface Registration {
  id: string
  raceId: string
  /** Start number; null until one is given out. */
  number: number | null
  /** Null after the person was deleted; the other values about the person are null then as well. */
  firstName: string | null
  lastName: string | null
  gender: (typeof genders)[number] | null
  birthYear: number | null
  /** Date of birth as `1987-10-03`. */
  birthDate: string | null
  /** Club and town on race day. */
  club: string | null
  town: string | null
  ageClass: string | null
  /** There is a time, which would be lost with the registration. */
  hasTime: boolean
  /** Whether the person did not start, gave up or was disqualified. */
  status: RunnerStatus
  /** Somebody else has exactly the same time, and nobody has said yet who was first. */
  sameTime: boolean
  /** Removing the registration deletes the person as well. */
  deletesPerson: boolean
  /** Version of the person; the server refuses a change that is based on an old one. */
  version: number
}

/** What somebody types about a registration. Everything is text, as in the fields. */
export interface RegistrationInput {
  raceId: string
  firstName: string
  lastName: string
  birth: string
  gender: string
  number: string
  club: string
  town: string
  /** Whether the person agrees to being remembered for later races (A-34). Only for a new registration. */
  agreed: boolean
}

/** Somebody who can be suggested for a registration. */
export type KnownPerson = Pick<Registration, 'id' | 'firstName' | 'lastName' | 'gender' | 'birthYear' | 'birthDate' | 'club' | 'town'>

/** What the pages get from {@link useRegistrations}. */
export interface LoadedRegistrations {
  /** All registrations; kept while a later load fails, null before the first answer. */
  registrations: Readonly<Ref<Registration[] | null>>
  /** The last load has failed. */
  failed: Readonly<Ref<boolean>>
  /** Loads them again, for example after a change. */
  reload: () => Promise<void>
}

/**
 * Loads the registrations of an event and again whenever it is another one.
 * @param eventId The event; undefined while it is not known.
 */
export function useRegistrations(eventId: () => string | undefined): LoadedRegistrations {
  const registrations = ref<Registration[] | null>(null)
  const failed = ref(false)
  /** Counts loads so a slow, older answer cannot overwrite a newer one. */
  let generation = 0

  async function reload(): Promise<void> {
    const mine = ++generation
    const id = eventId()
    if (!id) return
    try {
      const response = await fetch(`/api/events/${id}/registrations`)
      if (!response.ok) throw new Error(`HTTP ${response.status}`)
      const body = (await response.json()) as Registration[]
      if (mine !== generation) return
      registrations.value = body
      failed.value = false
    } catch {
      if (mine === generation) failed.value = true
    }
  }

  watch(
    eventId,
    () => {
      registrations.value = null
      void reload()
    },
    { immediate: true },
  )
  onUnmounted(() => generation++)
  return { registrations, failed, reload }
}

/**
 * Loads the people of earlier events who agreed to being suggested (A-34). Typing works without them, so nothing is said if that fails.
 * @param eventId The event; undefined while it is not known.
 */
export function useKnownPeople(eventId: () => string | undefined): { known: Readonly<Ref<KnownPerson[]>>; reload: () => Promise<void> } {
  const known = ref<KnownPerson[]>([])
  /** Counts loads so a slow, older answer cannot overwrite a newer one. */
  let generation = 0

  async function reload(): Promise<void> {
    const mine = ++generation
    const id = eventId()
    if (!id) return
    try {
      const response = await fetch(`/api/events/${id}/known-runners`)
      if (!response.ok) return
      const body = (await response.json()) as KnownPerson[]
      if (mine === generation) known.value = body
    } catch {
      // What was loaded before stays.
    }
  }

  watch(
    eventId,
    () => {
      known.value = []
      void reload()
    },
    { immediate: true },
  )
  onUnmounted(() => generation++)
  return { known, reload }
}

/** Empty fields for a new registration. */
export function emptyInput(raceId = ''): RegistrationInput {
  return { raceId, firstName: '', lastName: '', birth: '', gender: '', number: '', club: '', town: '', agreed: false }
}

/**
 * The fields for a stored registration.
 * @param from The registration.
 * @param language Language of the interface; it decides how a date is written.
 */
export function inputOf(from: Registration, language: string): RegistrationInput {
  return {
    raceId: from.raceId,
    firstName: from.firstName ?? '',
    lastName: from.lastName ?? '',
    birth: birthOf(from, language),
    gender: from.gender ?? '',
    number: from.number === null ? '' : String(from.number),
    club: from.club ?? '',
    town: from.town ?? '',
    agreed: false,
  }
}

/** Date or year of birth in a form the server reads (BirthText.cs), as somebody of this language would type it; empty if unknown. */
export function birthOf({ birthDate, birthYear }: Pick<Registration, 'birthDate' | 'birthYear'>, language: string): string {
  // "1987-10-03" becomes "03.10.1987" in German and stays as it is in English.
  if (birthDate) return language === 'de' ? birthDate.split('-').reverse().join('.') : birthDate
  return birthYear === null ? '' : String(birthYear)
}

/** Whether the text is empty or a start number the server takes. */
export function isNumberOrEmpty(text: string): boolean {
  const number = text.trim()
  // At most six digits, as LargestNumber in ImportedRunner.cs.
  return number === '' || (/^\d{1,6}$/.test(number) && Number(number) > 0)
}

/** Tells who still needs a time. Races without scoring can do without, whoever gave up has none, and a deleted person gets none any more. */
export function lacksTime(races: readonly Race[]): (registration: Registration) => boolean {
  const scored = scoredRaces(races)
  return (r) => !r.hasTime && r.status === 'Regular' && r.lastName !== null && scored.has(r.raceId)
}

/** Tells about whom the club still has to say something after the race. The server has the same rule (OpenCases.cs). */
export function isOpenCase(races: readonly Race[]): (registration: Registration) => boolean {
  const withoutTime = lacksTime(races)
  return (r) => withoutTime(r) || r.sameTime || (r.hasTime && r.status === 'DidNotStart')
}

/** Only letters and digits, in lower case and without accents, so that "Müller-Weg" is found as "muller weg". The server compares names in the same way (ColumnMapping.Simplify). */
export function plain(text: string): string {
  return text
    .toLowerCase()
    // These letters have no accent that could be split off below.
    .replaceAll('ß', 'ss')
    .replaceAll('ł', 'l')
    .replaceAll('ø', 'o')
    // Splits "ü" into "u" and its dots; what is no letter or digit goes away with them.
    .normalize('NFD')
    .replace(/[^\p{L}\p{N}]/gu, '')
}

/**
 * Compares two registrations for sorting: by last name, then first name; deleted people have no name and stand at the end, by start number.
 * @param language The language whose alphabet counts.
 */
export function byName(language: string): (a: Registration, b: Registration) => number {
  const order = new Intl.Collator(language, { numeric: true })
  // Each line only counts if the ones above it say that both are equal (0).
  return (a, b) =>
    // 0 with a name and 1 without one, so that those without come last.
    Number(a.lastName === null) - Number(b.lastName === null) ||
    order.compare(a.lastName ?? '', b.lastName ?? '') ||
    order.compare(a.firstName ?? '', b.firstName ?? '') ||
    (a.number ?? 0) - (b.number ?? 0)
}

/** A registration somebody has begun to type. */
interface TypedRegistration {
  eventId: string
  /** Who is typing it. */
  user: string | null
  input: RegistrationInput
}
// Only in the memory of this window, for the same reason as the file with registrations (registrationFile.ts).
let typed: TypedRegistration | null = null
/** Remembers what somebody has typed so far, for example while the computer is locked; null to forget it. */
export function keepTyped(registration: TypedRegistration | null): void {
  typed = registration
}
/** What this person has typed for this event. Somebody else's is forgotten. */
export function keptTyped(eventId: string, user: string | null): RegistrationInput | null {
  if (typed && typed.user !== user) typed = null
  return typed?.eventId === eventId ? typed.input : null
}

/** Whether somebody still needs a start number. A deleted person does not. */
export const needsNumber = (r: Registration) => r.number === null && r.lastName !== null
/**
 * Whether somebody has no age class although it counts. In a race without scoring it does not.
 * @param races The races of the event.
 */
export function lacksAgeClass(races: readonly Race[]): (r: Registration) => boolean {
  const scored = scoredRaces(races)
  return (r) => r.ageClass === null && r.lastName !== null && scored.has(r.raceId)
}

/** "Muster, Anna", as in every list that is sorted by the last name. */
export const listName = (from: Registration) => `${from.lastName}, ${from.firstName}`
/** "Anna Muster", for sentences. */
export const fullName = (from: Pick<RegistrationInput, 'firstName' | 'lastName'> | Registration) => `${from.firstName} ${from.lastName}`.trim()

/** Why the server did not store or remove something; null if it did. */
export type Refusal = 'Closed' | 'NumberTaken' | 'AlreadyEntered' | 'ChangedMeanwhile' | 'HasTime' | 'Birth' | 'Unknown'

/** Reads the reason from an answer; throws if the server had another problem. */
export async function refusalOf(response: Response): Promise<Refusal | null> {
  if (response.ok) return null
  if (response.status === 404) return 'Unknown'
  // 422: only the server knows how it reads a year or date of birth.
  if (response.status === 409 || response.status === 422) return ((await response.json()) as { reason: Refusal }).reason
  throw new Error(`HTTP ${response.status}`)
}
