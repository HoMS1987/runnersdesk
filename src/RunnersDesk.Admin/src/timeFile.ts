/** Taking over times from a file (A-54): what the server says about them, and what has to survive while the computer is locked. */
import type { Race } from './events'
import type { FileView, TableChoices } from './registrationFile'

/** What a column of the file can mean here. */
export type TimeField = 'Number' | 'Time'
/** What the times of a file mean (ImportedTimeKind in ImportedTime.cs). */
export type TimeKind = 'RaceTime' | 'TimeOfDay'

/** What somebody has chosen for a file with times. */
export interface TimeChoices extends TableChoices<TimeField> {
  /** Null as long as nobody has said it. */
  kind: TimeKind | null
  /** For times of day: when each race really started, as `10:00:00`. */
  starts: { raceId: string; time: string }[]
  /** How far the clock at the finish was ahead of the one that took the starts; negative if it was behind. */
  clockAheadSeconds: number
  /** The line with the right time for start numbers with several. */
  picks: { number: number; line: number }[]
  /** Times of the file take the place of stored ones. */
  replace: boolean
}

/** Answer of POST …/times/columns. */
export type TimeFileView = FileView<TimeField>

/** Somebody with a time. The name is null after the person was deleted. */
export interface TimeOfRunner {
  number: number
  firstName: string | null
  lastName: string | null
  timeMs: number
}

/** A row that is not taken over. */
export interface CheckedTime {
  line: number
  /** Null if it cannot be read. */
  number: number | null
  firstName: string | null
  lastName: string | null
  /** Running time; null if it is not known. */
  timeMs: number | null
  /** The time that is stored; null if there is none. */
  storedMs: number | null
  problems: {
    field: TimeField
    kind: 'Missing' | 'Invalid' | 'Unknown' | 'Different' | 'StartUnknown' | 'BeforeStart'
    /** What the file says. */
    text: string | null
  }[]
}

/** A start number with different times. */
export interface SeveralTimes {
  number: number
  firstName: string | null
  lastName: string | null
  /** Line of the time somebody has picked; null as long as it is open. */
  picked: number | null
  /** The time that is stored and stays if nobody picks one; null if there is none. */
  storedMs: number | null
  times: { line: number; timeMs: number }[]
}

/** What taking over the file would do, or has done. */
export interface TimeCheck {
  added: number
  replaced: number
  /** Runners who have exactly this time already. */
  present: number
  /** Runners who keep another time that is stored. */
  different: number
  /** Rows with a problem. */
  skipped: number
  /** Runners in races with scoring who still have no time. */
  withoutTime: number
  /** Races without any time are missing. */
  races: { raceId: string; times: number; fastest: TimeOfRunner; slowest: TimeOfRunner }[]
  several: SeveralTimes[]
  /** Rows with another problem than several times; not all of them if there are very many. */
  rows: CheckedTime[]
  /** How many rows are missing in {@link rows}. */
  moreRows: number
  /** Identifies the file for undoing it; null after a check, and if the file has changed nothing. */
  fileId: string | null
}

/** A time as people write it, for example "48:42", "1:02:04" or "48:42,3". Nothing is rounded here. */
export function timeText(ms: number, locale: string): string {
  const pad = (value: number) => String(value).padStart(2, '0')
  const seconds = Math.floor(ms / 1000)
  const hours = Math.floor(seconds / 3600)
  const minutes = Math.floor(seconds / 60) % 60
  // 300 milliseconds are ",3" and not ",300".
  const fraction = String(ms % 1000).padStart(3, '0').replace(/0+$/, '')
  const whole = `${hours > 0 ? `${hours}:${pad(minutes)}` : minutes}:${pad(seconds % 60)}`
  return fraction ? whole + (locale === 'de' ? ',' : '.') + fraction : whole
}

/** Nobody runs a kilometre faster, in milliseconds. The best over 1000 m need about 2:12. */
const fastestPerKm = 120_000
/** The same for sprints; the best run 100 m in about 9.6 s. */
const fastestPerKmInSprints = 90_000
/** If even the fastest is slower than walking slowly, the times mean something else. */
const slowestWinnerPerKm = 1_200_000
/** The same without a known distance: six hours. */
const slowestWinner = 21_600_000

/** Why the times of a race cannot be right. */
export type OddTimes = 'fast' | 'slow'
/**
 * Whether the times of a race can be right at all. Only what nobody can run counts, so a slow race is never doubted.
 * @param race The race, with its distance if it is known.
 * @param fastestMs Its fastest running time.
 */
export function oddTimes(race: Pick<Race, 'distanceMeters'>, fastestMs: number): OddTimes | null {
  if (race.distanceMeters === null) return fastestMs >= slowestWinner ? 'slow' : null
  const perKm = fastestMs / (race.distanceMeters / 1000)
  if (perKm < (race.distanceMeters < 1000 ? fastestPerKmInSprints : fastestPerKm)) return 'fast'
  return perKm > slowestWinnerPerKm ? 'slow' : null
}

/** The name of somebody with a time; empty for a deleted person. */
export const nameOfRunner = ({ firstName, lastName }: Pick<TimeOfRunner, 'firstName' | 'lastName'>): string =>
  [firstName, lastName].filter(Boolean).join(' ')

/** A file with times somebody is still working on. */
export interface OpenTimeFile {
  eventId: string
  /** Who opened it. */
  user: string | null
  file: File
  choices: TimeChoices
}

/** What was not taken over from the last file with times. */
export interface LeftOutTimes extends Pick<TimeCheck, 'rows' | 'moreRows' | 'several' | 'fileId'> {
  eventId: string
  /** Who has read the file. */
  user: string | null
  fileName: string
  /** What the times mean; the problems of times of day have texts of their own. */
  kind: TimeKind | null
}

// Only in the memory of this window, for the same reason as the file with registrations (registrationFile.ts).
let openFile: OpenTimeFile | null = null
let leftOut: LeftOutTimes | null = null

/** Remembers the file somebody works on; null once it is taken over or given up. */
export function keepTimeFile(file: OpenTimeFile | null): void {
  openFile = file
}
/** The file this person has open for this event. Somebody else's is forgotten. */
export function keptTimeFile(eventId: string, user: string | null): OpenTimeFile | null {
  if (openFile && openFile.user !== user) openFile = null
  return openFile?.eventId === eventId ? openFile : null
}
/** Remembers what was not taken over from the last file, for the overview; null to forget it. */
export function keepLeftOutTimes(times: LeftOutTimes | null): void {
  leftOut = times
}
/** What was not taken over from the last file for this event; null if nothing is known, and for somebody else. */
export function keptLeftOutTimes(eventId: string, user: string | null): LeftOutTimes | null {
  if (leftOut && leftOut.user !== user) leftOut = null
  return leftOut?.eventId === eventId ? leftOut : null
}
