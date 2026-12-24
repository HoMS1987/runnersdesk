<script setup lang="ts">
/** The start page: what is still to do, each with the way there. */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from '../AppIcon.vue'
import { useTiming } from '../timing'

const { t } = useI18n()
const { overview } = useTiming()

/** Without a device no times can arrive. Unknown (null) until the server has answered. */
const noDevice = computed(() => overview.value && !overview.value.devices.some((device) => device.connected))
</script>

<template>
  <h1>{{ t('pages.overview.title') }}</h1>
  <template v-if="noDevice !== null">
    <h2>{{ t('overview.toDo') }}</h2>
    <ul v-if="noDevice">
      <li>
        <span class="warning"><AppIcon name="warning" :size="18" /></span>
        <span class="text">
          <strong>{{ t('overview.noDevice') }}</strong>
          <span class="muted">{{ t('overview.noDeviceHint') }}</span>
        </span>
        <RouterLink to="/timing" class="button">{{ t('overview.connectDevice') }}</RouterLink>
      </li>
    </ul>
    <p v-else class="muted">{{ t('overview.nothingToDo') }}</p>
  </template>
</template>

<style scoped>
ul {
  margin: 0;
  padding: 0;
  list-style: none;
}
li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.625rem;
  padding: 0.5rem 0;
  border-bottom: 1px solid var(--line);
}
.text {
  display: flex;
  flex: 1;
  flex-wrap: wrap;
  gap: 0 0.625rem;
}
.warning {
  display: grid;
  place-items: center;
  width: 30px;
  height: 30px;
  border-radius: 6px;
  background: var(--warning-surface);
  color: var(--warning-text);
}
</style>
