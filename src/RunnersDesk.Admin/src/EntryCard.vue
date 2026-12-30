<script setup lang="ts">
/** The frame of the pages before the interface itself: the mark at the top, everything else in one narrow column. */
import BrandMark from './BrandMark.vue'

defineProps<{
  /** Where the person is in a sequence of pages. */
  step?: string
}>()
</script>

<template>
  <!-- tabindex: App.vue moves the focus here when the page before has gone. -->
  <main class="entry" tabindex="-1">
    <div class="card">
      <div class="brand"><BrandMark />RunnersDesk<span v-if="step" class="muted step">{{ step }}</span></div>
      <slot />
    </div>
  </main>
</template>

<style scoped>
.entry {
  grid-area: 1 / 1 / -1 / -1;
  display: grid;
  /* Not wider than the window, whatever is inside. */
  grid-template-columns: minmax(0, 1fr);
  overflow: auto;
}
.entry:focus {
  outline: none;
}
.card {
  box-sizing: border-box;
  width: min(560px, 100%);
  margin: auto;
  padding: 1.5rem 1rem;
}
.brand {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  margin-bottom: 1.25rem;
  font-size: 1.25rem;
  font-weight: 700;
}
.step {
  margin-left: auto;
  font-size: 0.9375rem;
  font-weight: 500;
}
</style>
