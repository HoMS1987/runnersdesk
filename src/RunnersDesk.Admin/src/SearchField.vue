<script setup lang="ts">
/**
 * A field for searching in a long list. The list follows after a short pause in typing.
 * It is a component of its own, because otherwise every letter would draw the page again with all its rows, which takes an old laptop a moment.
 */
import { ref, useTemplateRef, watch } from 'vue'

/** What to search for. */
const searched = defineModel<string>({ required: true })

/** What is in the field. */
const text = ref(searched.value)
const pauseMs = 200
watch(text, (typed, _before, onCleanup) => {
  const timer = setTimeout(() => (searched.value = typed), pauseMs)
  // Runs before the next letter and when the field goes away.
  onCleanup(() => clearTimeout(timer))
})

const field = useTemplateRef('field')

/** Empties the field at once, because nobody is typing, and leaves the focus in it. */
function clear(): void {
  text.value = ''
  searched.value = ''
  field.value?.focus()
}
defineExpose({ clear })
</script>

<template>
  <input ref="field" v-model="text" type="search" autocomplete="off" />
</template>
