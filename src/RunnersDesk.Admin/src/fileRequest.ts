/** Sending a file to the server from a page, for registrations and for times. */
import { onUnmounted, ref, type Ref } from 'vue'
import { sendFile, type FileProblem } from './registrationFile'

/** What a page gets from {@link useFileRequest}. */
export interface FileRequest<Own extends string> {
  /** Something is on its way. */
  busy: Readonly<Ref<boolean>>
  /** What went wrong last, as the key of its text; empty if nothing did. Pages may set a reason of their own. */
  problem: Ref<FileProblem | Own | ''>
  /** Name of the file the problem is about, which is not always the open one. */
  problemFile: Ref<string>
  /**
   * Sends the file with what is chosen. If it did not work, {@link problem} says why.
   * @param step What the server should do: `/columns`, `/check`, or empty for taking over the file.
   * @returns The answer; null if it did not work or something newer was sent.
   */
  ask: <Answer extends object>(step: string, sent: File, chosen: object) => Promise<Answer | null>
}

/**
 * Sends files and keeps track of what is running and what went wrong.
 * @param address The address on the server, without the step.
 * @param onEventChanged Called when the event was closed or is gone, so that the page can say so.
 */
export function useFileRequest<Own extends string = never>(address: () => string, onEventChanged: () => void): FileRequest<Own> {
  const busy = ref(false)
  const problem = ref('') as Ref<FileProblem | Own | ''>
  const problemFile = ref('')
  /** Counts requests so a slow, older answer cannot overwrite a newer one. */
  let generation = 0
  onUnmounted(() => generation++)

  async function ask<Answer extends object>(step: string, sent: File, chosen: object): Promise<Answer | null> {
    const mine = ++generation
    busy.value = true
    const answer = await sendFile<Answer>(address() + step, sent, chosen)
    if (mine !== generation) return null
    busy.value = false
    // A string is a problem, everything else the answer.
    if (typeof answer !== 'string') {
      problem.value = ''
      return answer
    }
    problem.value = answer
    problemFile.value = sent.name
    if (answer === 'Closed' || answer === 'Unknown') onEventChanged()
    return null
  }

  return { busy, problem, problemFile, ask }
}
