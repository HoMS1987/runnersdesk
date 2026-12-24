<script setup lang="ts">
/** The brand mark. When it appears, its two lanes run in from the left edge of the window and become the R. */
defineProps<{
  /** Shows it without the movement, which belongs to a few occasions only (docs/erscheinungsbild.md). */
  still?: boolean
}>()
</script>

<template>
  <svg aria-hidden="true" :class="{ still }" width="36" height="36" viewBox="0 0 100 100">
    <g transform="translate(10.1 -1) skewX(-10)">
      <path class="leg" d="M54 62 74 71 66 85" />
      <!-- Both lanes begin at -70, outside the window, so that there is a way to run. At rest only the part of the icon shows. -->
      <path class="lane" d="M-70 17H55a22.5 22.5 0 0 1 0 45H33L28 85" />
      <path class="lane inner" d="M-70 31H55a8.5 8.5 0 0 1 0 17H35" />
    </g>
  </svg>
</template>

<style scoped>
svg {
  overflow: visible;
  fill: none;
  stroke: var(--mark);
  stroke-width: 8;
  stroke-linecap: round;
  stroke-linejoin: round;
}
/* One dash as long as the longer lane of the icon. It starts 82 units along the path, which is x = 12 in the icon. */
.lane {
  stroke-dasharray: 170 400;
  stroke-dashoffset: -82;
}
/* x = 26 in the icon. */
.inner {
  stroke: var(--accent);
  stroke-dashoffset: -96;
}
.leg {
  stroke-dasharray: 40 100;
}
@media (prefers-reduced-motion: no-preference) {
  svg:not(.still) .lane {
    animation: run 1s cubic-bezier(0.3, 0, 0.2, 1) backwards;
  }
  svg:not(.still) .inner {
    animation-delay: 0.08s;
  }
  svg:not(.still) .leg {
    animation: step 0.2s 0.9s ease-out backwards;
  }
}
/* Both begin with the dash completely before the path and end with the rules above, so the mark at rest is the same with
   and without movement. */
@keyframes run {
  from {
    stroke-dashoffset: 180;
  }
}
@keyframes step {
  from {
    stroke-dashoffset: 50;
  }
}
</style>
