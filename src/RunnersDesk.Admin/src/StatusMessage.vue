<script setup lang="ts">
/**
 * Says something at the bottom of the window. That something has worked goes away by itself; what somebody has to know or do stays until it is
 * closed or replaced.
 */
import { onUnmounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'

/** The text; empty for none. */
const text = defineModel<string>({ required: true })
const { stays = false } = defineProps<{
  /** It does not go away by itself. */
  stays?: boolean
}>()
const { t } = useI18n()

/** Time to notice the message, and then to read each of its characters. People who read slowly need about twice the usual time. */
const noticeMs = 4000
const readMs = 80
/** Somebody points at the message or has its button in focus. It must not go away under their hands. */
const isHeld = ref(false)
let timer: ReturnType<typeof setTimeout> | undefined
watch(
  [text, isHeld],
  () => {
    clearTimeout(timer)
    if (!text.value) isHeld.value = false
    else if (!stays && !isHeld.value) timer = setTimeout(() => (text.value = ''), noticeMs + readMs * text.value.length)
  },
  { immediate: true },
)
onUnmounted(() => clearTimeout(timer))
</script>

<template>
  <!-- Always there: a screen reader reads out changes only in an element it already knows. -->
  <div role="status">
    <div
      v-if="text"
      class="message"
      @pointerenter="isHeld = true"
      @pointerleave="isHeld = false"
      @focusin="isHeld = true"
      @focusout="isHeld = false"
    >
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
