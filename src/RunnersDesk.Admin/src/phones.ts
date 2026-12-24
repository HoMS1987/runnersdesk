import { useI18n } from 'vue-i18n'

/** Kind of device, as far as the browser of the phone reveals it. */
export type PhoneKind = 'Other' | 'Android' | 'IPhone' | 'IPad' | 'Windows' | 'Mac'

/** Per-device summary delivered with the taps by GET /api/timing/events. */
export interface DeviceView {
  /** The phone. */
  deviceId: string
  /** Number of taps received from it. */
  tapCount: number
  /** Server clock minus phone monotonic clock in ms from the last sample (add it to a phone time to get server time); null without a sample. */
  lastOffsetMs: number | null
  /** Round trip of the last clock sample in ms. */
  lastRttMs: number | null
  /** Server clock when the phone last sent something or joined. */
  lastContactAt: number
  /** Whether the phone may send times. */
  connected: boolean
  /** Number the phone got on joining; null for one that sent its times before phones had to join. */
  number: number | null
  /** Name given on this page; null while the phone goes by its number. */
  name: string | null
  /** Kind of device. */
  kind: PhoneKind
}

/** Returns a function that says what a phone is called: its name, else its number, else the end of its id. */
export function usePhoneLabel(): (device: Pick<DeviceView, 'deviceId' | 'number' | 'name'>) => string {
  const { t } = useI18n()
  return ({ deviceId, number, name }) => {
    if (name) return name
    if (number) return t('phones.numbered', { number })
    // The ids are UUID v7: their first characters are a timestamp, so phones set up within about a minute share them.
    return t('phones.unknown', { id: deviceId.slice(-8) })
  }
}
