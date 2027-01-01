<script setup lang="ts">
/** Gives out the results as an Excel file (A-08). Its columns are those the club has chosen for its result lists. */
import { computed, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useEvent } from './events'
import ExcelPreview from './ExcelPreview.vue'
import FileDialog from './FileDialog.vue'
import { loadHiddenColumns, nameDisplays, type OptionalColumn } from './results'

const { raceId } = defineProps<{
  /** The race the page shows. */
  raceId: string
}>()

const { t, locale } = useI18n()
const { event } = useEvent()
const dialog = useTemplateRef('dialog')
const choice = reactive({
  /** Whether only the race the page shows is in the file. */
  onlyThis: false,
  names: 'Full' as (typeof nameDisplays)[number],
  hideMinors: false,
  town: true,
})
/** The columns the club leaves out of its lists. */
const hidden = ref<OptionalColumn[]>([])

const race = computed(() => event.value?.races.find((one) => one.id === raceId))
const address = computed(() => {
  const query = new URLSearchParams({
    names: choice.names,
    hideMinors: String(choice.hideMinors),
    town: String(choice.town),
    language: locale.value,
  })
  if (choice.onlyThis) query.set('raceId', raceId)
  if (hidden.value.length) query.set('hide', hidden.value.join())
  return `/api/events/${event.value?.id}/results.xlsx?${query}`
})
const file = computed(() => {
  const list = choice.onlyThis ? t('results.listOf', { race: race.value?.name }) : t('results.listOfAll')
  return `${event.value?.name}, ${list}`
})

const hasNames = computed(() => choice.names !== 'None')
/** The columns of the file (ResultSheet.cs). */
const columns = computed(() => {
  const isThere = (column: OptionalColumn) => !hidden.value.includes(column)
  const names = choice.names === 'Full' ? ['Jonas Beispiel', 'Anna Muster'] : ['Jonas B.', 'Anna M.']
  const all = [
    { heading: t('results.place'), values: [1, 2], isThere: true },
    // Without names the start number is all that tells people apart.
    { heading: t('excel.columns.number'), values: [5, 17], isThere: !hasNames.value || isThere('Number') },
    { heading: t('results.column.Name'), values: names, isThere: hasNames.value },
    { heading: t('excel.columns.year'), values: [1995, 1987], isThere: hasNames.value && isThere('Year') },
    {
      heading: t(choice.town ? 'results.column.ClubOrTown' : 'results.column.Club'),
      values: ['SV Musterdorf', 'SV Musterdorf'],
      isThere: hasNames.value && isThere('Club'),
    },
    { heading: t('excel.columns.ageClass'), values: ['M30', 'W40'], isThere: isThere('AgeClass') },
    { heading: t('results.ageClassPlace'), values: [1, 1], isThere: isThere('AgeClassPlace') },
    { heading: t('results.genderPlace'), values: [1, 1], isThere: true },
    { heading: t('results.time'), values: ['0:38:02', '0:45:12'], isThere: true },
  ]
  return all.filter((column) => column.isThere)
})

/** Opens the dialog with the columns of the last list. */
async function open(): Promise<void> {
  // If the server cannot say, all columns are better than no file.
  hidden.value = (await loadHiddenColumns()) ?? []
  dialog.value?.open()
}
defineExpose({ open })
</script>

<template>
  <FileDialog ref="dialog" type="xlsx" :title="t('results.excel')" :file="file" :address="address">
    <label for="result-excel-race">{{ t('registrations.race') }}</label>
    <select id="result-excel-race" v-model="choice.onlyThis">
      <option :value="false">{{ t('results.eachRace') }}</option>
      <option :value="true">{{ t('results.onlyRace', { race: race?.name }) }}</option>
    </select>
    <label for="result-excel-names">{{ t('results.names') }}</label>
    <select id="result-excel-names" v-model="choice.names">
      <option v-for="names in nameDisplays" :key="names" :value="names">{{ t(`results.nameDisplays.${names}`) }}</option>
    </select>
    <!-- Without any names there is nothing left to hide and no town either. -->
    <template v-if="hasNames">
      <label class="check"><input v-model="choice.hideMinors" type="checkbox" />{{ t('results.hideMinors') }}</label>
      <p v-if="choice.hideMinors" role="status" class="hint">{{ t('results.withoutYear') }}</p>
      <label v-if="!hidden.includes('Club')" class="check"><input v-model="choice.town" type="checkbox" />{{ t('results.town') }}</label>
    </template>
    <ExcelPreview :caption="t('excel.preview')" :columns="columns" />
    <p class="hint">{{ t('results.excelColumns') }}</p>
    <p class="hint">{{ t('results.excelOpen') }}</p>
  </FileDialog>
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
