<script setup lang="ts">
/** A line icon in the colour of the text around it. It only decorates; the words next to it or a label carry the meaning. */

/** Outlines on a field of 24 by 24. */
const icons = {
  overview: 'M3 11 12 4l9 7M6 9.5V20h12V9.5',
  events: 'M4 6h16v14H4zM4 10.5h16M8 3v5M16 3v5',
  prepare: 'M5 4h14v16H5zM9 9h6M9 13h6',
  timing: 'M12 21a8 8 0 1 0 0-16 8 8 0 0 0 0 16zM12 9v4l3 2M9 2h6',
  device: 'M7 3h10v18H7zM11 18h2',
  settings: 'M12 15.5a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7zM19.4 13a7.6 7.6 0 0 0 0-2l2-1.6-2-3.4-2.4 1a7.4 7.4 0 0 0-1.7-1L15 3.5h-4l-.3 2.5a7.4 7.4 0 0 0-1.7 1l-2.4-1-2 3.4L6.6 11a7.6 7.6 0 0 0 0 2l-2 1.6 2 3.4 2.4-1a7.4 7.4 0 0 0 1.7 1l.3 2.5h4l.3-2.5a7.4 7.4 0 0 0 1.7-1l2.4 1 2-3.4z',
  backup: 'M4 6c0-3 16-3 16 0v12c0 3-16 3-16 0zM4 6c0 3 16 3 16 0M4 12c0 3 16 3 16 0',
  download: 'M12 4v11M7 10.5l5 5 5-5M5 20h14',
  copy: 'M9 9h11v11H9zM5.5 15H4V4h11v1.5',
  done: 'M5 12.5 10 17.5 19.5 7',
  missing: 'M12 19a7 7 0 1 0 0-14 7 7 0 0 0 0 14z',
  close: 'M6 6l12 12M18 6 6 18',
  open: 'M6 9l6 6 6-6',
  warning: 'M12 4 2.8 20h18.4zM12 10v4.5M12 17.3v.2',
  sun: 'M12 16.5a4.5 4.5 0 1 0 0-9 4.5 4.5 0 0 0 0 9zM12 2v2.5M12 19.5V22M2 12h2.5M19.5 12H22M4.9 4.9l1.8 1.8M17.3 17.3l1.8 1.8M4.9 19.1l1.8-1.8M17.3 6.7l1.8-1.8',
  moon: 'M20.5 14.2A8.5 8.5 0 0 1 9.8 3.5a8.5 8.5 0 1 0 10.7 10.7z',
  info: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM12 11v5.5M12 7.6v.2',
  external: 'M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5',
  document: 'M6 3h8l4 4v14H6zM14 3v4h4M9 12h6M9 16h6',
  lock: 'M6 11h12v9H6zM8.5 11V8a3.5 3.5 0 0 1 7 0v3',
  key: 'M8 19a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM10.8 12.2 19 4M15.5 7.5l3 3',
  menu: 'M4 7h16M4 12h16M4 17h16',
  print: 'M7 9V4h10v5M7 17H4V9h16v8h-3M7 14h10v6H7z',
  signOut: 'M10 4H5v16h5M14 8l4 4-4 4M18 12H9',
  quit: 'M12 3v9M7 6.5a8 8 0 1 0 10 0',
  people: 'M9 11.5a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7zM3 19.5c0-5 12-5 12 0M18 8v6M15 11h6',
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
