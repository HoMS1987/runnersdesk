<script setup lang="ts">
/** The brand mark. It never moves here: nothing may distract from taking times (docs/erscheinungsbild.md). */
</script>

<template>
  <svg aria-hidden="true" viewBox="0 0 100 100">
    <g transform="translate(10.1 -1) skewX(-10)">
      <path d="M54 62 74 71 66 85" />
      <path d="M12 17H55a22.5 22.5 0 0 1 0 45H33L28 85" />
      <path class="inner" d="M26 31H55a8.5 8.5 0 0 1 0 17H35" />
    </g>
  </svg>
</template>

<style scoped>
svg {
  fill: none;
  stroke: var(--mark);
  stroke-width: 8;
  stroke-linecap: round;
  stroke-linejoin: round;
}
.inner {
  stroke: var(--accent);
}
</style>
