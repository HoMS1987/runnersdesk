<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import ConnectedDevices from './ConnectedDevices.vue'
import { offsetSeconds } from './i18n'
import { mergeByNumber, useDeviceLabel, type DeviceView } from './devices'
import { useTiming, type TapView } from './timing'

const { t, d, n } = useI18n()
const { overview, loadFailed, reload } = useTiming()

const label = useDeviceLabel()

/** What the phone of a tap is called. The server lists every phone that has sent something. */
function deviceOf(tap: TapView): string {
  return label(overview.value?.devices.find((device) => device.deviceId === tap.deviceId) ?? { ...tap, number: null, name: null })
}

/** Server time column: the time, a hint when it is only estimated, or the reason it is missing. */
function formatServerTime(tap: TapView): string {
  if (tap.serverTime === null) return t('live.clockUnsynced')
  const time = d(tap.serverTime, 'clock')
  return tap.precision === 'Approximate' ? t('live.approximate', { time }) : time
}

/** Summary line of one device. */
function deviceLine(device: DeviceView): string {
  const clock =
    device.lastOffsetMs === null || device.lastRttMs === null
      ? t('live.clockUnsynced')
      : t('live.clock', {
          offset: n(offsetSeconds(device.lastOffsetMs), 'offset'),
          roundTrip: Math.round(device.lastRttMs),
        })
  return t('live.device', { device: label(device), taps: t('live.taps', device.tapCount), clock })
}

const hasTaps = computed(() => (overview.value?.taps.length ?? 0) > 0)
</script>

<template>
  <ConnectedDevices v-if="overview" :devices="overview.devices" :now="overview.now" @changed="reload" />
  <section>
    <h2>{{ t('live.heading') }}</h2>
    <p v-if="loadFailed" role="alert">{{ t('live.loadFailed') }}</p>
    <ul v-if="overview?.devices.length">
      <li v-for="device in mergeByNumber(overview.devices)" :key="device.number ?? device.deviceId">{{ deviceLine(device) }}</li>
    </ul>
    <table v-if="hasTaps">
      <thead>
        <tr>
          <th>{{ t('live.columns.device') }}</th>
          <th>{{ t('live.columns.number') }}</th>
          <th>{{ t('live.columns.time') }}</th>
          <th>{{ t('live.columns.deviceClock') }}</th>
          <th>{{ t('live.columns.received') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="tap in overview!.taps" :key="tap.id">
          <td>{{ deviceOf(tap) }}</td>
          <td>{{ tap.seq }}</td>
          <td>{{ formatServerTime(tap) }}</td>
          <td>{{ d(tap.wallTs, 'clock') }}</td>
          <td>{{ d(tap.receivedAt, 'clock') }}</td>
        </tr>
      </tbody>
    </table>
    <p v-else-if="overview">{{ t('live.empty') }}</p>
  </section>
</template>

<style scoped>
table {
  width: 100%;
}
/* Very narrow, or magnified four times (WCAG 1.4.10): the five columns still fit without scrolling sideways. */
@media (max-width: 420px) {
  table {
    font-size: 0.8125rem;
  }
  th,
  td {
    padding-right: 0.375rem;
  }
  th {
    font-size: inherit;
    hyphens: auto;
    overflow-wrap: anywhere;
  }
}
</style>
