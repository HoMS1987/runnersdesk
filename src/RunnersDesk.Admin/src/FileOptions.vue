<script setup lang="ts" generic="Meaning extends string">
/** The chosen file with what may have to be said about it: another sheet, other letters, or whether the first row has headings. */
import { useI18n } from 'vue-i18n'
import FileButton from './FileButton.vue'
import { letterSets, type FileView } from './registrationFile'

type Letters = (typeof letterSets)[number]

defineProps<{
  /** Name of the file. */
  name: string
  /** What the server says about it. */
  view: FileView<Meaning>
  /** The chosen letters. */
  letters: Letters
  /** Something is running, so another file has to wait. */
  busy: boolean
}>()
defineEmits<{
  /** Somebody has chosen another file. */
  choose: [event: Event]
  /** Another sheet or other letters: everything about the columns is new. */
  reread: [change: { sheet?: number; letters?: Letters }]
  /** Whether the first row has headings. */
  headings: [first: boolean]
}>()

const { t, n } = useI18n()
</script>

<template>
  <div class="file">
    <span class="name">
      <strong>{{ name }}</strong> <span class="muted">{{ t('import.rows', { count: n(view.rows) }, view.rows) }}</span>
    </span>
    <FileButton :disabled="busy" @change="$emit('choose', $event)">{{ t('import.chooseOther') }}</FileButton>
  </div>
  <div class="options">
    <div v-if="view.sheets.length > 1">
      <label for="sheet">{{ t('import.sheet') }}</label>
      <select id="sheet" :value="view.sheet" @change="$emit('reread', { sheet: Number(($event.target as HTMLSelectElement).value) })">
        <option v-for="(sheet, index) in view.sheets" :key="index" :value="index">{{ sheet }}</option>
      </select>
    </div>
    <div v-if="view.letters">
      <label for="letters">{{ t('import.letters') }}</label>
      <select
        id="letters"
        :value="letters"
        aria-describedby="letters-hint"
        @change="$emit('reread', { letters: ($event.target as HTMLSelectElement).value as Letters })"
      >
        <option v-for="set in letterSets" :key="set" :value="set">{{ t(`import.letterSets.${set}`) }}</option>
      </select>
      <p id="letters-hint" class="hint">{{ t('import.lettersHint') }}</p>
    </div>
    <label v-if="!view.headingsKnown" class="check">
      <input type="checkbox" :checked="view.firstRow > 0" @change="$emit('headings', ($event.target as HTMLInputElement).checked)" />
      {{ t('import.hasHeadings') }}
    </label>
  </div>
</template>

<style scoped>
.file {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 1rem;
}
.name {
  min-width: 0;
  overflow-wrap: anywhere;
}
.options {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem 1.5rem;
}
.options > * {
  max-width: 100%;
  margin-top: 0.75rem;
}
/* The names of the letters are long, and a choice is as wide as its longest entry. */
select {
  max-width: 100%;
}
label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
.file label {
  display: inline-flex;
  margin: 0;
}
.check {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  min-height: 44px;
  margin-bottom: 0;
}
.check input {
  width: 1.25rem;
  min-height: 1.25rem;
  margin: 0;
}
</style>
