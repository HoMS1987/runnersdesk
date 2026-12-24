<script setup lang="ts">
/** A line icon in the colour of the text around it. It only decorates; the words next to it or a label carry the meaning. */

/** Outlines on a field of 24 by 24. */
const icons = {
  overview: 'M3 11 12 4l9 7M6 9.5V20h12V9.5',
  timing: 'M12 21a8 8 0 1 0 0-16 8 8 0 0 0 0 16zM12 9v4l3 2M9 2h6',
  device: 'M7 3h10v18H7zM11 18h2',
  warning: 'M12 4 2.8 20h18.4zM12 10v4.5M12 17.3v.2',
  sun: 'M12 16.5a4.5 4.5 0 1 0 0-9 4.5 4.5 0 0 0 0 9zM12 2v2.5M12 19.5V22M2 12h2.5M19.5 12H22M4.9 4.9l1.8 1.8M17.3 17.3l1.8 1.8M4.9 19.1l1.8-1.8M17.3 6.7l1.8-1.8',
  moon: 'M20.5 14.2A8.5 8.5 0 0 1 9.8 3.5a8.5 8.5 0 1 0 10.7 10.7z',
} as const

defineProps<{
  /** Which icon. */
  name: keyof typeof icons
  /** Width and height in CSS pixels. */
  size?: number
}>()
</script>

<template>
  <svg aria-hidden="true" :width="size ?? 22" :height="size ?? 22" viewBox="0 0 24 24"><path :d="icons[name]" /></svg>
</template>

<style scoped>
svg {
  flex: none;
  fill: none;
  stroke: currentColor;
  stroke-width: 1.8;
  stroke-linecap: round;
  stroke-linejoin: round;
}
</style>
