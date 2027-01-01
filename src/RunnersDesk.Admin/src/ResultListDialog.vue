<script setup lang="ts">
/** Asks what a result list looks like (A-61 to A-63, A-69). The club remembers the columns for its next list. */
import { computed, reactive, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useEvent } from './events'
import PdfDialog from './PdfDialog.vue'
import { isWithoutTime, listKinds, nameDisplays, optionalColumns, type OptionalColumn, type Result } from './results'
import { send } from './session'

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
  /** The columns to show, in any order. */
  columns: [...optionalColumns] as OptionalColumn[],
})
/** The columns the server remembers to leave out; null if it could not say. */
let remembered: string | null = null

/** What is left out. */
const hidden = computed(() => optionalColumns.filter((column) => !choice.columns.includes(column)))
/** The columns to choose from. A list without names shows nothing that could tell who somebody is. */
const offered = computed(() => optionalColumns.filter((column) => choice.names !== 'None' || (column !== 'Year' && column !== 'Club')))
/** Without names the start number is all that tells people apart. */
const needsNumber = computed(() => choice.names === 'None')
/** The line of an invented runner, as the list will show it. */
const preview = computed(() => {
  const isThere = (column: OptionalColumn) => offered.value.includes(column) && choice.columns.includes(column)
  const line = [
    { column: 'Place', value: '2.', isThere: true },
    { column: 'Number', value: '17', isThere: needsNumber.value || isThere('Number') },
    { column: 'Name', value: choice.names === 'Full' ? 'Anna Muster' : 'Anna M.', isThere: choice.names !== 'None' },
    { column: 'Year', value: '1987', isThere: isThere('Year') },
    { column: choice.town ? 'ClubOrTown' : 'Club', value: 'SV Musterdorf', isThere: isThere('Club') },
    { column: 'AgeClass', value: 'W40', isThere: isThere('AgeClass') },
    { column: 'AgeClassPlace', value: '1.', isThere: isThere('AgeClassPlace') },
    { column: 'Time', value: '45:12', isThere: true },
  ]
  return line.filter((one) => one.isThere)
})

const address = computed(() => {
  const query = new URLSearchParams({
    kind: choice.kind,
    names: choice.names,
    hideMinors: String(choice.hideMinors),
    town: String(choice.town),
    language: locale.value,
  })
  if (hidden.value.length) query.set('hide', hidden.value.join())
  return `${props.base}/results.pdf?${query}`
})
/** How many are on the list of whom nobody can tell whether they are children. Those without a place stand there as well. */
const unknownAge = computed(() =>
  props.results.filter((r) => !isWithoutTime(r) && r.lastName !== null && r.birthYear === null).length,
)

/** Opens the dialog with the columns of the last list. Somebody else may have created that. */
async function open(): Promise<void> {
  try {
    const response = await fetch('/api/club/list-columns')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const answer = (await response.json()) as { hidden: string[] }
    choice.columns = optionalColumns.filter((column) => !answer.hidden.includes(column))
    remembered = hidden.value.join()
  } catch {
    // A list with the columns from before is better than none.
    remembered = null
  }
  dialog.value?.open()
}

/** Remembers the columns. If that fails, the list is there all the same, and the next one begins with the old columns. */
function remember(): void {
  if (hidden.value.join() === remembered) return
  void send('PUT', '/api/club/list-columns', { hidden: hidden.value }).catch(() => undefined)
}
defineExpose({ open })
</script>

<template>
  <PdfDialog ref="dialog" :title="title" :file="`${event?.name}, ${title}`" :address="address" :hint="hint" @created="remember">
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
      <label v-if="choice.columns.includes('Club')" class="check"><input v-model="choice.town" type="checkbox" />{{ t('results.town') }}</label>
    </template>
    <fieldset>
      <legend>{{ t('results.columns') }}</legend>
      <p class="hint">{{ t(needsNumber ? 'results.alwaysWithoutNames' : 'results.always') }}</p>
      <label v-for="column in offered" :key="column" class="check">
        <input v-if="column === 'Number' && needsNumber" type="checkbox" checked disabled />
        <input v-else v-model="choice.columns" type="checkbox" :value="column" />{{ t(`results.columnNames.${column}`) }}
      </label>
    </fieldset>
    <div class="preview" role="group" :aria-label="t('results.columnPreview')">
      <div v-for="one in preview" :key="one.column">
        <strong>{{ t(`results.column.${one.column}`) }}</strong>
        <span>{{ one.value }}</span>
      </div>
    </div>
    <p class="hint">{{ t('results.remembered') }}</p>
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
fieldset {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr));
  margin: 0.9rem 0 0.75rem;
  padding: 0;
  border: 0;
}
legend {
  padding: 0;
  font-weight: 650;
}
fieldset .hint {
  grid-column: 1 / -1;
}
/* One line of the list. On a phone it goes on in a second one. */
.preview {
  display: flex;
  flex-wrap: wrap;
  border: 1px solid var(--line);
  border-radius: 8px;
  overflow: hidden;
  font-size: 0.8125rem;
}
.preview div {
  display: grid;
  flex: 1 1 auto;
}
.preview :is(strong, span) {
  padding: 0.3125rem 0.4375rem;
  white-space: nowrap;
}
.preview strong {
  background: var(--selected);
}
</style>
