<script setup lang="ts">
/** A field for a number with limits. What makes no sense changes nothing, and when somebody leaves the field it shows again what counts. */
import { ref, useId, watch } from 'vue'

const { label, min, max } = defineProps<{
  /** What the number is. */
  label: string
  min: number
  max: number
}>()
const number = defineModel<number>({ required: true })
const id = useId()
/** What is in the field. */
const typed = ref('')
watch(number, (value) => (typed.value = String(value)), { immediate: true })

/** Whether what is in the field counts. */
const isValid = () => String(typed.value).trim() !== '' && Number(typed.value) >= min && Number(typed.value) <= max

/** Follows the typing. */
function follow(): void {
  if (isValid()) number.value = Number(typed.value)
}
</script>

<template>
  <div>
    <label :for="id">{{ label }}</label>
    <input
      :id="id"
      v-model="typed"
      type="number"
      step="any"
      :min="min"
      :max="max"
      :aria-invalid="!isValid()"
      @input="follow"
      @blur="typed = String(number)"
    />
  </div>
</template>

<style scoped>
label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
input {
  width: 100%;
}
</style>
