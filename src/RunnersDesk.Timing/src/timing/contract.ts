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
  /** UUID v7 of this event; identifies it for resending and de-duplication. Never sort by it. */
  id: string
  /** UUID of the phone that recorded the event, created once per database. */
  deviceId: string
  /**
   * UUID of the time base the monotonic timestamp belongs to (Spec 6.1, 6.5). A new one is created
   * per page load, and again when the monotonic and the wall clock drift apart by more than 1 s
   * after `visibilitychange`. `monoTs` values are only comparable within the same time base.
   */
  timeBase: string
  /** Per-device sequence number, starting at 1; defines the order of events of one phone. */
  seq: number
  /** Kind of event; decides whether `payload` is set. */
  type: EventType
  /** Phone monotonic clock (`performance.now()`) at the event, in ms. Valid within `timeBase` only. */
  monoTs: number
  /** Phone wall clock (`Date.now()`) at the event, in ms. */
  wallTs: number
  /** Set for ClockSample only; null for Tap. */
  payload: ClockSamplePayload | null
}

/**
 * Result of one clock measurement round trip.
 *
 * @remarks A ClockSample event has monoTs = t3 and wallTs = w3.
 */
export interface ClockSamplePayload {
  /** Phone monotonic time when the request was sent. */
  t0: number
  /** Server time when the request arrived. */
  t1: number
  /** Server time when the response was sent. */
  t2: number
  /** Phone monotonic time when the response arrived. */
  t3: number
  /** Phone `Date.now()` at t0. */
  w0: number
  /** Phone `Date.now()` at t3. */
  w3: number
  /**
   * Stretch of the server clock that t1 and t2 belong to; changes when that clock jumps or the server starts again. Measurements
   * on both sides of a change let the server join its times (ADR 0044).
   */
  serverBase?: string
}

/**
 * Body of `POST /api/timing/events`: a batch of events the phone has not yet had confirmed.
 *
 * @remarks The local upload `status` is not part of the wire contract and is stripped before sending.
 */
export interface UploadRequest {
  /** Events in ascending `seq` order, at most 100 per request (Spec 6.2). */
  events: TimingEventDto[]
  /** This phone gives events new numbers when the server names a free one, so the server may hold back later events meanwhile. */
  renumbers: true
  /** {@link PROTOCOL_VERSION} of this phone. A server that speaks another one answers 409 with its own and stores nothing. */
  protocol: number
}

/** Answer of `POST /api/timing/events`. */
export interface UploadResponse {
  /** Ids the server has stored, including events it already had (a resend after a lost answer). */
  stored: string[]
  /**
   * Ids the server refused; `reason` is `invalid` or `conflict`. With `nextSeq` only the number of the event was taken, and
   * the event is welcome with a new one from there on. Without it the refusal is for good.
   */
  rejected: { id: string; reason: string; nextSeq?: number | null }[]
  /** What the laptop calls this phone (DeviceLabel); checked by readDeviceLabel, because a missing one is no failure. */
  device?: unknown
  /** Version of the protocol the server speaks; read by ProtocolCheck, because servers before it send none. */
  protocol?: number
  /** Which database the server uses (ServerState); checked by readServerState, because a missing one is no failure. */
  server?: unknown
}

/** Identifies the database of a server. */
export interface ServerState {
  /** Stays the same for the life of the data, also when they move to another laptop with a backup. */
  id: string
  /** New after a backup was restored; times confirmed before may be missing there. */
  restore: string
}
