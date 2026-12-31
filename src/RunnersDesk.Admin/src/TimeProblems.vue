<script setup lang="ts">
/** The rows of a file with times that are not taken over, and why. */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import DataTable from './DataTable.vue'
import { nameOfRunner, timeText, type CheckedTime, type SeveralTimes, type TimeKind } from './timeFile'

const props = defineProps<{
  rows: readonly CheckedTime[]
  /** How many rows are not in {@link rows}, because there are very many. */
  moreRows: number
  /** Start numbers with several times to list as well. Left out where somebody can still pick one. */
  several?: readonly SeveralTimes[]
  /** What the times mean. */
  kind: TimeKind | null
  /** What the table lists, for screen readers. */
  label: string
}>()

const { t, n, locale } = useI18n()
const time = (ms: number) => timeText(ms, locale.value)
const nameOf = (runner: Parameters<typeof nameOfRunner>[0]) => nameOfRunner(runner) || t('registrations.deletedPerson')

/** What is wrong with a row, as a sentence. */
function sentence(row: CheckedTime, { field, kind, text }: CheckedTime['problems'][number]): string {
  // "10:48" is a running time, but no time of day that could be used, so the text has to say what is missing.
  const clock = field === 'Time' && kind === 'Invalid' && props.kind === 'TimeOfDay' ? 'Clock' : ''
  return t(`times.problems.${field}.${kind}${clock}`, {
    text: text ?? '',
    name: nameOf(row),
    stored: row.storedMs === null ? '' : time(row.storedMs),
  })
}
/** The sentence for a start number with several times. */
function severalSentence(one: SeveralTimes): string {
  const times = new Intl.ListFormat(locale.value).format(one.times.map((possible) => time(possible.timeMs)))
  return t('times.severalOpen', { name: nameOf(one), times })
}

/** Everything as the table shows it, in the order of the file. */
const listed = computed(() => {
  const single = props.rows.map((row) => ({
    line: row.line,
    number: row.number,
    timeMs: row.timeMs,
    sentences: row.problems.map((problem) => sentence(row, problem)),
  }))
  // One entry for all lines of a start number; it stands at the first of them.
  const several = (props.several ?? []).map((one) => ({
    line: one.times[0]!.line,
    number: one.number,
    timeMs: null,
    sentences: [severalSentence(one)],
  }))
  return [...single, ...several].sort((a, b) => a.line - b.line).map((row) => ({ ...row, id: String(row.line) }))
})
</script>

<template>
  <p v-if="moreRows" class="muted">{{ t('import.firstOnly', { count: n(listed.length) }) }}</p>
  <DataTable
    :label="label"
    :rows="listed"
    :columns="[
      { key: 'line', label: t('import.line'), right: true },
      { key: 'number', label: t('registrations.columns.number'), right: true },
      { key: 'time', label: t('times.time') },
      { key: 'problem', label: t('import.problem') },
    ]"
  >
    <template #line="{ row }">{{ row.line }}</template>
    <template #number="{ row }">{{ row.number }}</template>
    <template #time="{ row }">{{ row.timeMs === null ? '' : time(row.timeMs) }}</template>
    <template #problem="{ row }">
      <span v-for="(text, index) in row.sentences" :key="index" class="sentence">{{ text }}</span>
    </template>
  </DataTable>
</template>

<style scoped>
.sentence {
  display: block;
  overflow-wrap: anywhere;
}
</style>
