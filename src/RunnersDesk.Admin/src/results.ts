/** Results of a race, and the files the server creates from them (A-08, A-60 to A-65). */
import type { RunnerStatus } from './registrations'

/** One runner in the answer of GET …/results, in the order of the places. */
export interface Result {
  id: string
  number: number | null
  /** Null after the person was deleted. */
  firstName: string | null
  lastName: string | null
  birthYear: number | null
  club: string | null
  town: string | null
  ageClass: string | null
  /** Null without a place, and as long as the club has not decided about an equal time. The same applies to the next two. */
  place: number | null
  genderPlace: number | null
  ageClassPlace: number | null
  /** Rounded running time; null without one. */
  timeMs: number | null
  status: RunnerStatus
  /** The place is missing because of an equal time. */
  sameTime: boolean
}

/** Kinds of result lists, as the server names them (ResultList.cs). */
export const listKinds = ['Overall', 'OverallByGender', 'AgeClasses'] as const
/** How much of the names a list shows. */
export const nameDisplays = ['Full', 'Shortened', 'None'] as const
/** Columns a club can leave out (OptionalColumns.cs), in the order of the list. */
export const optionalColumns = ['Number', 'Year', 'Club', 'AgeClass', 'AgeClassPlace'] as const
/** One of {@link optionalColumns}. */
export type OptionalColumn = (typeof optionalColumns)[number]
/** Who gets a certificate (RaceResults.cs). */
export const recipients = ['Everybody', 'FirstThreeOfAgeClass', 'FirstThreeOfGender', 'FirstThree'] as const
/** Which place a certificate names (CertificateTemplate.cs). */
export const certificatePlaces = ['AgeClass', 'Gender', 'Overall'] as const

/** Somebody has crossed the line, and it counts. */
export const isFinished = (result: Result) => result.place !== null || result.sameTime
/** Somebody at the finish without an age class: no place in a list by age class, and without a gender none in the one by gender either. */
export const lacksClass = (result: Result) => isFinished(result) && result.ageClass === null && result.lastName !== null
/** Somebody without a time, about whom the club has said nothing yet. A printed list leaves these people out. */
export const isWithoutTime = (result: Result) => result.status === 'Regular' && result.timeMs === null
/** Somebody with a time, but the club still has to say something: an equal time, or "did not start" in spite of the time. */
export const isUnclear = (result: Result) => result.sameTime || (result.status === 'DidNotStart' && result.timeMs !== null)

/**
 * Saves a file on this computer.
 * @param content What is in it.
 * @param fileName Name to save it under. Characters Windows does not allow are replaced.
 */
export function saveFile(content: Blob, fileName: string): void {
  const url = URL.createObjectURL(content)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName.replace(/[\\/:*?"<>|]/g, '-')
  link.click()
  // The browser may start reading only after the click, so the address has to stay valid for a while.
  setTimeout(() => URL.revokeObjectURL(url), 60_000)
}

/**
 * Lets the server create a PDF or an Excel file and saves it on this computer. A plain link could not tell why there is none.
 * @param address Where the server creates it.
 * @param fileName Name to save it under. Characters Windows does not allow are replaced.
 * @returns What went wrong; empty if it worked.
 */
export async function saveCreated(address: string, fileName: string): Promise<'' | 'nobody' | 'failed'> {
  try {
    const response = await fetch(address)
    if (response.status === 409) return 'nobody'
    if (!response.ok) return 'failed'
    saveFile(await response.blob(), fileName)
    return ''
  } catch {
    return 'failed'
  }
}

/** Asks which columns the club has left out of its last result list. Null if the server cannot say. */
export async function loadHiddenColumns(): Promise<OptionalColumn[] | null> {
  try {
    const response = await fetch('/api/club/list-columns')
    if (!response.ok) return null
    const answer = (await response.json()) as { hidden: string[] }
    return optionalColumns.filter((column) => answer.hidden.includes(column))
  } catch {
    return null
  }
}
