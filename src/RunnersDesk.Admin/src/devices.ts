import { useI18n } from 'vue-i18n'

/** Kind of device, as far as the browser of the device reveals it. */
export type DeviceKind = 'Other' | 'Android' | 'IPhone' | 'IPad' | 'Windows' | 'Mac' | 'Linux'

/** Per-device summary delivered with the taps by GET /api/timing/events. */
export interface DeviceView {
  /** The device. */
  deviceId: string
  /** Number of taps received from it. */
  tapCount: number
  /** Server clock minus device monotonic clock in ms from the last sample (add it to a device time to get server time); null without a sample. */
  lastOffsetMs: number | null
  /** Round trip of the last clock sample in ms. */
  lastRttMs: number | null
  /** Server clock when the device last sent something or joined. */
  lastContactAt: number
  /** Whether the device may send times. */
  connected: boolean
  /** Number the device got on joining; null for one that sent its times before devices had to join. */
  number: number | null
  /** Name given on this page; null while the device goes by its number. */
  name: string | null
  /** Kind of device. */
  kind: DeviceKind
}

/**
 * Puts together what is one device for people: a browser and an app on the same phone have ids of their own but share the
 * number (`Device` on the server).
 *
 * @returns One entry per number, in the given order. It holds all times and the clock of the id heard of last.
 */
export function mergeByNumber(devices: DeviceView[]): DeviceView[] {
  const merged = new Map<number | string, DeviceView>()
  for (const device of devices) {
    // Without a number, only the id tells the devices apart.
    const key = device.number ?? device.deviceId
    const other = merged.get(key)
    if (!other) {
      merged.set(key, device)
      continue
    }
    merged.set(key, {
      ...(device.lastContactAt > other.lastContactAt ? device : other),
      tapCount: device.tapCount + other.tapCount,
      connected: device.connected || other.connected,
    })
  }
  return [...merged.values()]
}

/** Returns a function that says what a device is called: its name, else its number, else the end of its id. */
export function useDeviceLabel(): (device: Pick<DeviceView, 'deviceId' | 'number' | 'name'>) => string {
  const { t } = useI18n()
  return ({ deviceId, number, name }) => {
    if (name) return name
    if (number) return t('devices.numbered', { number })
    // The ids are UUID v7: their first characters are a timestamp, so devices set up within about a minute share them.
    return t('devices.unknown', { id: deviceId.slice(-8) })
  }
}
