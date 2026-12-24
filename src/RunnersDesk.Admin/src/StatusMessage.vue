<script setup lang="ts">
/** Says at the bottom of the window that something has worked. It stays until it is closed or replaced. */
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'

/** The text; empty for none. */
const text = defineModel<string>({ required: true })
const { t } = useI18n()
</script>

<template>
  <!-- Always there: a screen reader reads out changes only in an element it already knows. -->
  <div role="status">
    <div v-if="text" class="message">
      <span>{{ text }}</span>
      <button type="button" :aria-label="t('frame.closeMessage')" @click="text = ''"><AppIcon name="close" :size="18" /></button>
    </div>
  </div>
</template>

<style scoped>
.message {
  position: fixed;
  z-index: 1;
  bottom: 1.125rem;
  left: 50%;
  display: flex;
  align-items: center;
  gap: 0.75rem;
  box-sizing: border-box;
  width: max-content;
  max-width: calc(100vw - 2rem);
  padding: 0.375rem 0.5rem 0.375rem 1.25rem;
  border-radius: 10px;
  background: var(--text);
  color: var(--background);
  box-shadow: var(--shadow);
  transform: translateX(-50%);
}
button {
  display: grid;
  flex: none;
  place-items: center;
  width: 44px;
  padding: 0;
  border: 0;
  background: none;
  color: inherit;
}
</style>
