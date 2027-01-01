<script setup lang="ts">
/** Gives out the registrations of an event as an Excel file (A-08). RunnersDesk can read that file again. */
import { computed, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useEvent } from './events'
import ExcelPreview from './ExcelPreview.vue'
import FileDialog from './FileDialog.vue'

const { t, locale } = useI18n()
const { event } = useEvent()
const dialog = useTemplateRef('dialog')
/** The race; empty for all. */
const raceId = ref('')

const address = computed(() => {
  const query = new URLSearchParams({ language: locale.value })
  if (raceId.value) query.set('raceId', raceId.value)
  return `/api/events/${event.value?.id}/registrations.xlsx?${query}`
})
const file = computed(() => {
  const race = event.value?.races.find((one) => one.id === raceId.value)
  return [event.value?.name, t('pages.registrations.title'), race?.name].filter(Boolean).join(', ')
})
/** The columns of the file (RegistrationSheet.cs). The names of invented people are the same in both languages. */
const columns = computed(() => [
  { heading: t('excel.columns.number'), values: [5, 17, 101] },
  { heading: t('excel.columns.lastName'), values: ['Beispiel', 'Muster', 'Probe'] },
  { heading: t('excel.columns.firstName'), values: ['Jonas', 'Anna', 'Ben'] },
  { heading: t('excel.columns.gender'), values: [t('excel.male'), t('excel.female'), t('excel.male')] },
  { heading: t('excel.columns.year'), values: [1995, 1987, 1990] },
  { heading: t('excel.columns.club'), values: ['SV Musterdorf', 'SV Musterdorf', ''] },
  { heading: t('excel.columns.town'), values: ['Musterdorf', 'Musterdorf', 'Musterstadt'] },
  { heading: t('excel.columns.race'), values: ['10 km', '10 km', '5 km'] },
  { heading: t('excel.columns.ageClass'), values: ['M30', 'W40', 'M35'] },
])

/**
 * Opens the dialog.
 * @param chosen The race that is chosen at first; empty for all.
 */
function open(chosen: string): void {
  raceId.value = chosen
  dialog.value?.open()
}
defineExpose({ open })
</script>

<template>
  <FileDialog ref="dialog" type="xlsx" :title="t('registrations.excel')" :file="file" :address="address" nobody="registrations.nobodyInRace">
    <label for="excel-race">{{ t('registrations.race') }}</label>
    <select id="excel-race" v-model="raceId">
      <option value="">{{ t('startList.allRaces') }}</option>
      <option v-for="race in event?.races" :key="race.id" :value="race.id">{{ race.name }}</option>
    </select>
    <ExcelPreview :caption="t('excel.preview')" :columns="columns" />
    <p class="hint">{{ t('registrations.excelAgain') }}</p>
    <p class="note">{{ t('registrations.excelNames') }}</p>
  </FileDialog>
</template>

<style scoped>
.note {
  margin-top: 0.75rem;
}
</style>
