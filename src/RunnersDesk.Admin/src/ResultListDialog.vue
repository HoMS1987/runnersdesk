<script setup lang="ts">
/** Asks what a result list looks like (A-61, A-63, A-69). */
import { computed, reactive, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useEvent } from './events'
import PdfDialog from './PdfDialog.vue'
import { isWithoutTime, listKinds, nameDisplays, type Result } from './results'

const props = defineProps<{
  /** Address of the race. */
  base: string
  /** Name of the race. */
  race: string
  /** Its results. */
  results: readonly Result[]
  /** Something to know before; empty for nothing. */
  hint: string
}>()

const { t, n, locale } = useI18n()
const { event } = useEvent()
const dialog = useTemplateRef('dialog')
const title = computed(() => t('results.listOf', { race: props.race }))
const choice = reactive({
  kind: 'Overall' as (typeof listKinds)[number],
  names: 'Full' as (typeof nameDisplays)[number],
  hideMinors: false,
  town: true,
})

const address = computed(() => {
  const query = new URLSearchParams({
    kind: choice.kind,
    names: choice.names,
    hideMinors: String(choice.hideMinors),
    town: String(choice.town),
    language: locale.value,
  })
  return `${props.base}/results.pdf?${query}`
})
/** How many are on the list of whom nobody can tell whether they are children. Those without a place stand there as well. */
const unknownAge = computed(() =>
  props.results.filter((r) => !isWithoutTime(r) && r.lastName !== null && r.birthYear === null).length,
)
defineExpose({ open: () => dialog.value?.open() })
</script>

<template>
  <PdfDialog ref="dialog" :title="title" :file="`${event?.name}, ${title}`" :address="address" :hint="hint">
    <label for="list-kind">{{ t('results.kind') }}</label>
    <select id="list-kind" v-model="choice.kind">
      <option v-for="kind in listKinds" :key="kind" :value="kind">{{ t(`results.kinds.${kind}`) }}</option>
    </select>
    <label for="list-names">{{ t('results.names') }}</label>
    <select id="list-names" v-model="choice.names">
      <option v-for="names in nameDisplays" :key="names" :value="names">{{ t(`results.nameDisplays.${names}`) }}</option>
    </select>
    <!-- Without any names there is nothing left to hide and no town either. -->
    <template v-if="choice.names !== 'None'">
      <label class="check"><input v-model="choice.hideMinors" type="checkbox" />{{ t('results.hideMinors') }}</label>
      <p v-if="choice.hideMinors && unknownAge" role="status" class="hint">
        {{ t('results.unknownAge', { count: n(unknownAge) }, unknownAge) }}
      </p>
      <label class="check"><input v-model="choice.town" type="checkbox" />{{ t('results.town') }}</label>
    </template>
  </PdfDialog>
</template>

<style scoped>
.check {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  min-height: 44px;
}
.check input {
  flex: none;
  width: 20px;
  min-height: 20px;
  margin: 0;
}
</style>
