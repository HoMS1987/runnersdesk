<script setup lang="ts">
/** The options of a list for choosing age classes: those of the club first, then the delivered ones. Belongs into a `<select>`. */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { AgeClassChoice } from './ageClasses'

const { choices, current } = defineProps<{
  /** Everything that can be chosen. */
  choices: readonly AgeClassChoice[]
  /** What the event or the race has now; null if it has none of its own. */
  current: AgeClassChoice | null
}>()
const { t } = useI18n()

const groups = computed(() =>
  (['Own', 'Delivered'] as const)
    .map((source) => ({ source, choices: choices.filter((choice) => choice.source === source) }))
    .filter((group) => group.choices.length),
)
</script>

<template>
  <!-- Nobody else can choose it any more, but without it the list would show something wrong. -->
  <option v-if="current?.source === 'Kept'" :value="current.key">{{ t('ageClasses.kept', { name: current.name }) }}</option>
  <optgroup v-for="group in groups" :key="group.source" :label="t(`ageClasses.sources.${group.source}`)">
    <option v-for="choice in group.choices" :key="choice.key" :value="choice.key">{{ choice.name }}</option>
  </optgroup>
</template>
