/** Taking over registrations from a file (A-30): what the server says about the file, and what has to survive between the pages. */

/** What a column of the file can mean here, in the order of the choice. */
export const fields = ['FirstName', 'LastName', 'FullName', 'FullNameLastFirst', 'Birth', 'Gender', 'Club', 'Town', 'Race', 'Number', 'Agreed'] as const
/** One of {@link fields}. */
export type Field = (typeof fields)[number]

/** Letters of a text file that does not say which it uses (LegacyLetters in TableFile.cs). */
export const letterSets = ['Western', 'CentralEuropean'] as const

/** What somebody can choose for every kind of file; the server gets it with the file each time. */
export interface TableChoices<Meaning extends string> {
  letters: (typeof letterSets)[number]
  /** Index of the sheet. */
  sheet: number
  /** Index of the first row with data. */
  firstRow: number
  /** The meaning of each column from left to right; null altogether to get a suggestion. */
  columns: (Meaning | null)[] | null
}

/** What somebody has chosen for a file with registrations. */
export interface Choices extends TableChoices<Field> {
  /** The race for each name the event does not know; the empty text is for rows without a race. */
  races: { text: string; raceId: string }[]
}

/** Answer of POST …/imports/columns and …/times/columns. */
export interface FileView<Meaning extends string = Field> {
  /** Names of the sheets; one empty name for a text file. */
  sheets: string[]
  sheet: number
  /** Null if the file says itself which letters it uses. */
  letters: Choices['letters'] | null
  /** How many rows have data. */
  rows: number
  firstRow: number
  /** The headings were recognised, so nobody has to say where the data begin. */
  headingsKnown: boolean
  /** The columns with something in them. */
  columns: { index: number; heading: string | null; field: Meaning | null; samples: string[] }[]
  /** If first and last name share a column: the first ones, taken apart. */
  names: { firstName: string; lastName: string }[]
}

/** Something to look at in a row (RowProblem.cs). */
export interface RowProblem {
  field: Field
  kind: 'Missing' | 'Invalid' | 'NameSplitGuessed' | 'Duplicate' | 'PossibleDuplicate' | 'Unknown' | 'Different'
  /** What the file says. */
  text: string | null
  /** Line of the first one with the same value; null if that one was stored before. */
  otherLine: number | null
}

/** A row somebody should look at. */
export interface CheckedRow {
  line: number
  firstName: string | null
  lastName: string | null
  outcome: 'Added' | 'NumberAdded' | 'Present' | 'Skipped'
  problems: RowProblem[]
}

/** What taking over the file would do, or has done. */
export interface CheckView {
  added: number
  /** Start numbers for registrations that were there before. */
  numbers: number
  /** Registrations that were there and stay as they are. */
  present: number
  skipped: number
  /** Rows to look at that are not skipped. */
  notable: number
  /** The rows to look at, the skipped ones first; not all of them if there are very many. */
  rows: CheckedRow[]
  /** Races of the file the event does not know, the most frequent first. */
  unknownRaces: { text: string; rows: number }[]
  /** Null if nothing was stored. */
  importId: string | null
}

/** Why a file cannot be used, or the event does not take it. */
export type FileProblem =
  | 'Empty'
  | 'Unreadable'
  | 'Protected'
  | 'TooLarge'
  | 'OtherFormat'
  | 'NotOpened'
  | 'Closed'
  | 'ChangedMeanwhile'
  | 'Unknown'
  | 'failed'

/** Largest file the server takes (TableFile.MaxBytes). */
const mostBytes = 20_000_000

/**
 * Reads a chosen file into memory. After that it does not matter whether somebody saves or closes it in Excel: what was checked is what is taken over.
 * @returns The file, or why it cannot be used.
 */
export async function readFile(chosen: File): Promise<File | FileProblem> {
  if (chosen.size > mostBytes) return 'TooLarge'
  try {
    return new File([await chosen.arrayBuffer()], chosen.name)
  } catch {
    // Another program holds it, or it is gone.
    return 'NotOpened'
  }
}

/** Sends the file to the server; the answer is what the server found or why it did not work. */
export async function sendFile<Answer>(address: string, file: File, choices: object): Promise<Answer | FileProblem> {
  const form = new FormData()
  form.append('file', file)
  form.append('choices', JSON.stringify(choices))
  try {
    const response = await fetch(address, { method: 'POST', body: form })
    if (response.ok) return (await response.json()) as Answer
    if (response.status === 404) return 'Unknown'
    if (response.status === 413) return 'TooLarge'
    if (response.status === 409 || response.status === 422) return ((await response.json()) as { reason: FileProblem }).reason
  } catch {
    // The server is away. Also 'failed', like every other answer.
  }
  return 'failed'
}

/** A file somebody is still working on. */
export interface OpenFile {
  eventId: string
  /** Who opened it. */
  user: string | null
  file: File
  choices: Choices
  /** The columns are done, and somebody looks at the rows. */
  checking: boolean
}
/** The rows of the last file that were not taken over. */
export interface LeftOut {
  eventId: string
  /** What was stored from the file. */
  importId: string
  fileName: string
  /** Who has read the file. */
  user: string | null
  rows: CheckedRow[]
}

// In the memory of this window only, not on a page: locking the computer takes every page away, and half the work must not be lost with it. The names
// are out of sight then, and nobody else gets them, because both belong to the person who opened the file.
let openFile: OpenFile | null = null
let leftOut: LeftOut | null = null

/** Remembers the file somebody works on; null once it is taken over or given up. */
export function keepOpenFile(file: OpenFile | null): void {
  openFile = file
}
/** The file this person has open for this event. Somebody else's is forgotten. */
export function keptOpenFile(eventId: string, user: string | null): OpenFile | null {
  if (openFile && openFile.user !== user) openFile = null
  return openFile?.eventId === eventId ? openFile : null
}
/** Remembers what was left out of the last file, for the list and the overview; null to forget it. */
export function keepLeftOut(rows: LeftOut | null): void {
  leftOut = rows
}
/** What was left out of the last file for this event; null if nothing was, after a reload of the page, and for somebody else. */
export function keptLeftOut(eventId: string, user: string | null): LeftOut | null {
  if (leftOut && leftOut.user !== user) leftOut = null
  return leftOut?.eventId === eventId && leftOut.rows.length > 0 ? leftOut : null
}
