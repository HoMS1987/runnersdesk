<script setup lang="ts">
/** A button that shows the rows of a file that were not taken over. */
import { useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { LeftOut } from './registrationFile'
import RowProblems from './RowProblems.vue'

defineProps<{
  leftOut: LeftOut
  /** A button without a border, for a line with several of them. */
  quiet?: boolean
}>()

const { t, n } = useI18n()
const dialog = useTemplateRef('dialog')
</script>

<template>
  <button type="button" :class="{ quiet }" aria-haspopup="dialog" @click="dialog?.showModal()">
    {{ t('import.showLeftOut', { count: n(leftOut.rows.length) }) }}
  </button>
  <dialog ref="dialog" class="wide" aria-labelledby="left-out-title">
    <!-- Has the focus first, because the button is below the rows and would scroll them away. -->
    <h2 id="left-out-title" tabindex="-1" autofocus>{{ t('import.leftOut', { file: leftOut.fileName }) }}</h2>
    <RowProblems :rows="leftOut.rows" :label="t('import.leftOut', { file: leftOut.fileName })" />
    <p>{{ t('import.leftOutHint') }}</p>
    <div class="form-actions">
      <button type="button" @click="dialog?.close()">{{ t('frame.close') }}</button>
    </div>
  </dialog>
</template>

<style scoped>
h2:focus {
  outline: none;
}
.wide {
  width: min(760px, calc(100vw - 2rem));
}
</style>
