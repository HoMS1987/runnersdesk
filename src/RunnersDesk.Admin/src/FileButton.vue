<script setup lang="ts">
/** A button that asks for a file. The field itself cannot be given our look; it stays reachable by keyboard. */
defineProps<{
  /** Something is running, so another file has to wait. */
  disabled: boolean
}>()
defineEmits<{ change: [event: Event] }>()
</script>

<template>
  <label class="button" :class="{ disabled }"><input type="file" :disabled="disabled" @change="$emit('change', $event)" /><slot /></label>
</template>

<style scoped>
label {
  position: relative;
  margin: 0;
}
input {
  position: absolute;
  inset: 0;
  opacity: 0;
}
label:has(:focus-visible) {
  outline: 3px solid var(--accent);
  outline-offset: 2px;
}
</style>
