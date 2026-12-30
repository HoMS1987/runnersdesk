<script setup lang="ts">
/** A line icon in the colour of the text around it. It only decorates; the words next to it or a label carry the meaning. */

/** Outlines on a field of 24 by 24. */
const icons = {
  menu: 'M4 7h16M4 12h16M4 17h16',
  close: 'M6 6l12 12M18 6 6 18',
  info: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM12 11v5.5M12 7.6v.2',
  external: 'M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5',
  document: 'M6 3h8l4 4v14H6zM14 3v4h4M9 12h6M9 16h6',
  list: 'M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01',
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
