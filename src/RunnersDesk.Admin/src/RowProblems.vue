<script setup lang="ts">
/** The rows of a file somebody should look at: what is wrong with them, and what becomes of them. */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import DataTable from './DataTable.vue'
import type { CheckedRow, Field, RowProblem } from './registrationFile'

const props = defineProps<{
  /** The rows, in the order to show them. */
  rows: readonly CheckedRow[]
  /** What the table lists, for screen readers. */
  label: string
  /** Shows what becomes of each row. Not needed where all have been left out. */
  outcomes?: boolean
}>()

const { t, locale } = useI18n()
/** The table needs an id for each row; the line is one. */
const listed = computed(() => props.rows.map((row) => ({ ...row, id: String(row.line) })))
const nameOf = ({ firstName, lastName }: CheckedRow) => [firstName, lastName].filter(Boolean).join(' ') || t('import.noName')

/** What is wrong, as a sentence. */
function sentence(problem: RowProblem, row: CheckedRow): string {
  // Both ways to have the name in one column have the same problems.
  const field = problem.field === 'FullNameLastFirst' ? 'FullName' : problem.field
  // A duplicate without a line is not in the file but among the registrations that are stored already. That has a text of its own.
  const stored = problem.kind === 'Duplicate' && problem.otherLine === null ? 'Stored' : ''
  return t(`import.problems.${field}.${problem.kind}${stored}`, {
    text: problem.text ?? '',
    line: problem.otherLine ?? '',
    first: row.firstName ?? '',
    last: row.lastName ?? '',
  })
}

/** What is missing in the registration because of a problem with the value. */
const missingWith: Partial<Record<Field, string>> = {
  Birth: 'ageClass',
  Gender: 'ageClass',
  Number: 'number',
  Club: 'club',
  Town: 'town',
  Agreed: 'consent',
}
/** What becomes of the row, for example "Wird ohne Altersklasse übernommen". */
function outcomeOf({ outcome, problems }: CheckedRow): string {
  if (outcome === 'Skipped') return t('import.outcome.skipped')
  if (outcome !== 'Added') return t('import.outcome.stays')

  // This kind only asks whether the person is known already. It costs no value.
  const withValue = problems.filter((p) => p.kind !== 'PossibleDuplicate')
  // A set, because birth and gender both cost the age class.
  const missing = new Set(withValue.flatMap((p) => missingWith[p.field] ?? []))
  if (missing.size > 0) {
    const names = [...missing].map((key) => t(`import.without.${key}`))
    return t('import.outcome.without', { what: new Intl.ListFormat(locale.value).format(names) })
  }
  const maybeKnown = withValue.length < problems.length
  return t(maybeKnown ? 'import.outcome.new' : 'import.outcome.asIs')
}
</script>

<template>
  <DataTable
    :label="label"
    :rows="listed"
    :columns="[
      { key: 'line', label: t('import.line'), right: true },
      { key: 'name', label: t('prepare.name') },
      { key: 'problem', label: t('import.problem') },
      ...(outcomes ? [{ key: 'outcome', label: t('import.result') }] : []),
    ]"
  >
    <template #line="{ row }">{{ row.line }}</template>
    <template #name="{ row }"><strong>{{ nameOf(row) }}</strong></template>
    <template #problem="{ row }">
      <span v-for="(problem, index) in row.problems" :key="index" class="sentence">{{ sentence(problem, row) }}</span>
    </template>
    <template #outcome="{ row }">{{ outcomeOf(row) }}</template>
  </DataTable>
</template>

<style scoped>
.sentence {
  display: block;
}
strong,
.sentence {
  overflow-wrap: anywhere;
}
</style>
