<script setup lang="ts">
/** A QR code. Always black on white: many cameras do not read an inverted one. */
import { encode } from 'uqr'
import { computed } from 'vue'

const props = defineProps<{
  /** What the code contains. */
  text: string
  /** Says to screen readers what the code is for. */
  label: string
}>()

/** The code as an SVG path. */
const qr = computed(() => {
  // Four modules of white around it are part of the standard; without them some cameras do not find the code.
  const { size, data } = encode(props.text, { ecc: 'M', border: 4 })
  const path = data.flatMap((row, y) => row.flatMap((dark, x) => (dark ? [`M${x} ${y}h1v1h-1z`] : []))).join('')
  return { size, path }
})
</script>

<template>
  <svg :viewBox="`0 0 ${qr.size} ${qr.size}`" role="img" :aria-label="label">
    <rect width="100%" height="100%" fill="#fff" />
    <path :d="qr.path" fill="#000" />
  </svg>
</template>

<style scoped>
svg {
  width: 16rem;
  height: 16rem;
  shape-rendering: crispEdges;
}
</style>
