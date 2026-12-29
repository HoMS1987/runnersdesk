/**
 * Whether phone and server understand each other (ADR 0018). After an update of the laptop a phone can still have the app from
 * before, or a page that was opened before.
 */

/**
 * Version of the protocol this phone speaks. Raised, together with `TimingProtocol.Protocol` on the server, only when the other
 * side would misunderstand the messages; a new optional field is no reason.
 */
export const PROTOCOL_VERSION = 1

/**
 * - `ok`: the versions fit, or nothing is known.
 * - `phoneOlder`: the phone needs a newer app or page.
 * - `serverOlder`: the server needs an update.
 */
export type ProtocolState = 'ok' | 'phoneOlder' | 'serverOlder'

/** Compares the version in the answers of one server with the own one. */
export interface ProtocolCheck {
  readonly state: ProtocolState
  /**
   * Reads the version from the body of an answer. Must come before anything else in the answer is used.
   *
   * @returns Whether the versions fit.
   */
  note(answer: unknown): boolean
  /** The server is out of reach. It may come back with another version, and nobody may be told to load the page again meanwhile. */
  lost(): void
}

/**
 * Creates the comparison for one server.
 *
 * @param onChange Called after every change of {@link ProtocolCheck.state}.
 * @param own Version of this phone; only tests pass another one.
 */
export function createProtocolCheck(onChange?: () => void, own: number = PROTOCOL_VERSION): ProtocolCheck {
  let state: ProtocolState = 'ok'

  /** Sets the state and reports a change. */
  function set(next: ProtocolState): void {
    if (state === next) return
    state = next
    onChange?.()
  }

  return {
    get state() {
      return state
    },
    note(answer) {
      const named = (answer as { protocol?: unknown } | null | undefined)?.protocol
      // Servers from before this check name none; they speak version 1.
      const version = typeof named === 'number' ? named : 1
      set(version === own ? 'ok' : version > own ? 'phoneOlder' : 'serverOlder')
      return version === own
    },
    lost: () => set('ok'),
  }
}
