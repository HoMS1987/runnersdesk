<script setup lang="ts">
/** A button that shows the rows of a file with registrations that were not taken over. */
import { useI18n } from 'vue-i18n'
import LeftOutDialog from './LeftOutDialog.vue'
import type { LeftOut } from './registrationFile'
import RowProblems from './RowProblems.vue'

defineProps<{
  leftOut: LeftOut
  /** A button without a border, for a line with several of them. */
  quiet?: boolean
}>()

const { t, n } = useI18n()
</script>

<template>
  <LeftOutDialog
    :action="t('import.showLeftOut', { count: n(leftOut.rows.length) })"
    :file-name="leftOut.fileName"
    :hint="t('import.leftOutHint')"
    :quiet="quiet"
  >
    <RowProblems :rows="leftOut.rows" :label="t('import.leftOut', { file: leftOut.fileName })" />
  </LeftOutDialog>
</template>
