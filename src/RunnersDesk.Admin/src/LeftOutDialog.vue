<script setup lang="ts">
/** A button that shows what of a file was not taken over. The rows come from outside, because registrations and times have other ones. */
import { useId, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'

defineProps<{
  /** Text of the button. */
  action: string
  fileName: string
  /** What somebody can do about it. */
  hint: string
  /** A button without a border, for a line with several of them. */
  quiet?: boolean
}>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
// Two of these can be on one page.
const titleId = useId()
</script>

<template>
  <button type="button" :class="{ quiet }" aria-haspopup="dialog" @click="dialog?.showModal()">{{ action }}</button>
  <dialog ref="dialog" class="wide" :aria-labelledby="titleId">
    <!-- Has the focus first, because the button is below the rows and would scroll them away. -->
    <h2 :id="titleId" tabindex="-1" autofocus>{{ t('import.leftOut', { file: fileName }) }}</h2>
    <slot />
    <p>{{ hint }}</p>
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
  padding-top: 0;
}
/* Scrolls away, so that no rows are seen above the headings of the table. */
.wide::before {
  display: block;
  height: 1.5rem;
  content: '';
}
</style>
