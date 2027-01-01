<script setup lang="ts">
/** Asks what a start list looks like (A-16): one to hang up, or one to tick off at the desk. */
import { computed, reactive, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useEvent } from './events'
import FileDialog from './FileDialog.vue'
import type { Registration } from './registrations'

const { registrations } = defineProps<{
  /** Everybody who is registered. */
  registrations: readonly Registration[]
}>()

/** What a list is for, as the server names it (StartList.cs). */
const uses = ['Notice', 'Handout'] as const
/** How a list is sorted, as the server names it. */
const orders = ['Name', 'Number'] as const

const { t, n, locale } = useI18n()
const { event } = useEvent()
const dialog = useTemplateRef('dialog')
const choice = reactive({
  raceId: '',
  use: 'Notice' as (typeof uses)[number],
  order: 'Name' as (typeof orders)[number],
  shortNames: false,
  hideMinors: false,
})

/** Those on the list. */
const listed = computed(() => registrations.filter((one) => !choice.raceId || one.raceId === choice.raceId))
/** How many of them have no start number yet. Printed today, the list would have to be printed again. */
const numberless = computed(() => listed.value.filter((one) => one.number === null).length)
const hint = computed(() => (numberless.value ? t('startList.numberless', { count: n(numberless.value) }, numberless.value) : ''))
/** How many of them nobody can tell whether they are children. */
const unknownAge = computed(() => listed.value.filter((one) => one.lastName !== null && one.birthYear === null).length)

const address = computed(() => {
  const query = new URLSearchParams({
    use: choice.use,
    shortNames: String(choice.shortNames),
    hideMinors: String(choice.hideMinors),
    order: choice.order,
    language: locale.value,
  })
  if (choice.raceId) query.set('raceId', choice.raceId)
  return `/api/events/${event.value?.id}/start-list.pdf?${query}`
})
/** The file says what is in it, because both lists of the same race are often wanted. */
const file = computed(() => {
  const race = event.value?.races.find((one) => one.id === choice.raceId)
  return [event.value?.name, t(`startList.files.${choice.use}`), race?.name].filter(Boolean).join(', ')
})

/**
 * Opens the dialog.
 * @param raceId The race that is chosen at first; empty for all.
 */
function open(raceId: string): void {
  choice.raceId = raceId
  dialog.value?.open()
}
defineExpose({ open })
</script>

<template>
  <FileDialog ref="dialog" :title="t('startList.title')" :file="file" :address="address" :hint="hint" nobody="registrations.nobodyInRace">
    <label for="start-race">{{ t('registrations.race') }}</label>
    <select id="start-race" v-model="choice.raceId">
      <option value="">{{ t('startList.allRaces') }}</option>
      <option v-for="race in event?.races" :key="race.id" :value="race.id">{{ race.name }}</option>
    </select>
    <label for="start-use">{{ t('startList.use') }}</label>
    <select id="start-use" v-model="choice.use">
      <option v-for="use in uses" :key="use" :value="use">{{ t(`startList.uses.${use}`) }}</option>
    </select>
    <label for="start-order">{{ t('startList.order') }}</label>
    <select id="start-order" v-model="choice.order">
      <option v-for="order in orders" :key="order" :value="order">{{ t(`startList.orders.${order}`) }}</option>
    </select>
    <!-- The desk has to find everybody, so that list always has full names. -->
    <template v-if="choice.use === 'Notice'">
      <label class="check"><input v-model="choice.shortNames" type="checkbox" />{{ t('startList.shortNames') }}</label>
      <label class="check"><input v-model="choice.hideMinors" type="checkbox" />{{ t('results.hideMinors') }}</label>
      <p v-if="choice.hideMinors && unknownAge" role="status" class="hint">
        {{ t('results.unknownAge', { count: n(unknownAge) }, unknownAge) }}
      </p>
    </template>
    <p v-else class="hint">{{ t('startList.handoutHint') }}</p>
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
