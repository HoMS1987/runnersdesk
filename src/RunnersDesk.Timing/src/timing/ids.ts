/**
 * Creates a UUID version 7 (RFC 9562): 48-bit Unix millisecond timestamp, version nibble 7,
 * variant bits 10, and random bits for the rest.
 *
 * @remarks `crypto.randomUUID` is not used because it is missing in insecure contexts, and phones
 * reach the laptop over plain HTTP in the local network. No monotonic counter is added: events are
 * ordered by `seq`, and nothing may sort by id (Spec 6.1).
 * @returns The UUID in lower-case canonical form.
 */
export function newUuid(): string {
  const bytes = new Uint8Array(16)
  crypto.getRandomValues(bytes)

  // Overwrite the first 6 bytes with the timestamp. Division instead of bit shifts, because
  // JavaScript bit operators work on 32 bits and the timestamp needs 48.
  let ms = Date.now()
  for (let i = 5; i >= 0; i--) {
    bytes[i] = ms % 256
    ms = Math.floor(ms / 256)
  }

  bytes[6] = (bytes[6]! & 0x0f) | 0x70 // version 7
  bytes[8] = (bytes[8]! & 0x3f) | 0x80 // variant 10

  const hex = Array.from(bytes, (b) => b.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
}
