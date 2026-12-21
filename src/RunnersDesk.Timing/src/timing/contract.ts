/**
 * Wire contract between the phone and the server (timing spike design, section 6).
 * All times are milliseconds as floating point numbers.
 */

/** Kind of a timing event. */
export type EventType = 'Tap' | 'ClockSample'

/**
 * One timing event as it is stored on the phone and uploaded to the server.
 *
 * @remarks Ids are UUIDs. `seq` is >= 1 and counts per device (Spec 6.1).
 */
export interface TimingEventDto {
  id: string
  deviceId: string
  /** UUID of the time base (phone clock epoch) the monotonic timestamp belongs to. */
  timeBase: string
  /** Per-device sequence number, starting at 1. */
  seq: number
  type: EventType
  monoTs: number
  wallTs: number
  /** Set for ClockSample only; null for Tap. */
  payload: ClockSamplePayload | null
}

/**
 * Result of one clock measurement round trip.
 *
 * @remarks t0, t3: phone monotonic; t1, t2: server; w0, w3: phone Date.now() at t0 and t3.
 * A ClockSample event has monoTs = t3 and wallTs = w3.
 */
export interface ClockSamplePayload {
  t0: number
  t1: number
  t2: number
  t3: number
  w0: number
  w3: number
}
