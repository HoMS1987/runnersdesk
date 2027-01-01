<script setup lang="ts">
/** Gives out the file of runners as an Excel file (A-08). Only for those who may give out data of people. */
import { computed, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import FileDialog from './FileDialog.vue'
import { useSession } from './session'

const { all, agreed } = defineProps<{
  /** How many people the club knows. */
  all: number
  /** How many of them agreed to being remembered. */
  agreed: number
}>()

const { t, n, locale } = useI18n()
const { session } = useSession()
const dialog = useTemplateRef('dialog')
const agreedOnly = ref(true)
const file = computed(() => [session.value?.club, t('pages.runners.title')].filter(Boolean).join(', '))

/** Opens the dialog. At first only those are chosen who agreed, unless that is nobody. */
function open(): void {
  agreedOnly.value = agreed > 0
  dialog.value?.open()
}
defineExpose({ open })
</script>

<template>
  <FileDialog
    ref="dialog"
    type="xlsx"
    :title="t('runners.excel.open')"
    :file="file"
    :address="`/api/runners/list.xlsx?agreedOnly=${agreedOnly}&language=${locale}`"
    nobody="runners.excel.nobody"
  >
    <label for="excel-who">{{ t('runners.excel.who') }}</label>
    <select id="excel-who" v-model="agreedOnly">
      <option v-if="agreed" :value="true">{{ t('runners.excel.agreed', { count: n(agreed) }) }}</option>
      <option :value="false">{{ t('runners.excel.all', { count: n(all) }) }}</option>
    </select>
    <p>{{ t('runners.excel.content') }}</p>
    <p class="note">{{ t('runners.excel.careful') }}</p>
  </FileDialog>
</template>
