<script setup lang="ts">
/** Connecting devices, and the devices and times that arrive. */
import { useI18n } from 'vue-i18n'
import JoinCode from '../JoinCode.vue'
import TimingLive from '../TimingLive.vue'

const { t } = useI18n()
</script>

<template>
  <h1>{{ t('pages.timing.title') }}</h1>
  <div class="columns">
    <JoinCode />
    <div><TimingLive /></div>
  </div>
</template>

<style scoped>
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
