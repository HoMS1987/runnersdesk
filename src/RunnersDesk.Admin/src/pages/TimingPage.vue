<script setup lang="ts">
/** Connecting devices, and the devices and times that arrive. */
import { useI18n } from 'vue-i18n'
import JoinCode from '../JoinCode.vue'
import { useSession } from '../session'
import TimingLive from '../TimingLive.vue'

const { t } = useI18n()
const { session } = useSession()
</script>

<template>
  <h1>{{ t('pages.timing.title') }}</h1>
  <!-- Until times of phones reach the results. Nobody may count on them on race day. -->
  <p class="note">{{ t('live.notInResults') }}</p>
  <div class="columns">
    <JoinCode v-if="session?.mayConnectDevices" />
    <!-- The club has switched it off for locked computers. -->
    <section v-else>
      <h2>{{ t('join.heading') }}</h2>
      <p class="muted">{{ t('join.locked') }}</p>
    </section>
    <div><TimingLive /></div>
  </div>
</template>

<style scoped>
h2 {
  margin-top: 0;
}
.columns {
  display: grid;
  grid-template-columns: 18rem minmax(0, 1fr);
  gap: 0 2.5rem;
  align-items: start;
}
@media (max-width: 1000px) {
  .columns {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
