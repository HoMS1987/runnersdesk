<script setup lang="ts">
/** Adds one class: somebody types the age it starts at, gets suggested names and sees what happens to the class before. */
import { computed, nextTick, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { ageOf, genderKeys, highestAge, lastAge, maxClassName, namesOf, suggest, toEdited, type AgeClassRow, type EditedClass, type NameKey } from './ageClasses'
import { useAgeText } from './ageText'

const { classes, apart } = defineProps<{
  /** The classes there are. */
  classes: readonly EditedClass[]
  /** Each gender has its own classes. */
  apart: boolean
}>()
const emit = defineEmits<{
  /** All classes with the new one, and what it is called. */
  added: [classes: EditedClass[], name: string]
}>()
const { t } = useI18n()
const { span } = useAgeText()
const dialog = useTemplateRef('dialog')
const form = useTemplateRef('form')

const from = ref('')
/** Names somebody has typed. All others follow the age. */
const typed = reactive<Partial<Record<NameKey, string>>>({})
/** Shown after the first attempt, not while somebody is still typing. */
const checked = ref(false)

const keys = computed<readonly NameKey[]>(() => (apart ? genderKeys : ['everybody']))
const age = computed(() => ageOf(from.value))
const isTaken = computed(() => age.value !== null && classes.some((one) => ageOf(one.from) === age.value))
const addition = computed(() => (age.value === null || isTaken.value ? null : suggest(classes, age.value)))
/** The names as they are in the fields. */
const names = computed(() => {
  const all = {} as Record<NameKey, string>
  for (const key of ['female', 'male', 'nonBinary', 'everybody'] as const) all[key] = typed[key] ?? addition.value?.names[key] ?? ''
  return all
})

/** The classes there are, with the new name of the one that gets shorter. */
const others = computed(() => classes.map((one) => (one.id === addition.value?.before?.id ? addition.value.before : one)))
/** The names that exist already. */
const taken = computed(() => new Set(others.value.flatMap((one) => namesOf(one, apart)).map((name) => name.toLowerCase())))
/** Whether a field holds a name that exists, in another class or in another field. */
function isDouble(key: NameKey): boolean {
  const name = names.value[key].trim().toLowerCase()
  return name !== '' && (taken.value.has(name) || keys.value.some((other) => other !== key && names.value[other].trim().toLowerCase() === name))
}
/** The first name that exists already; undefined if all are new. */
const double = computed(() => keys.value.find(isDouble))
const isNameless = computed(() => !namesOf(names.value, apart).length)

/** Text for what is wrong with the age; empty if nothing is, or if nobody has tried to add the class yet. */
const ageProblem = computed(() => {
  if (isTaken.value) return t('ageClasses.add.ageTaken')
  return checked.value && age.value === null ? t('ageClasses.problems.age', { highest: highestAge }) : ''
})
/** The same for the names. */
const nameProblem = computed(() => {
  if (double.value) return t('ageClasses.add.nameTaken', { name: names.value[double.value].trim() })
  return checked.value && isNameless.value ? t('ageClasses.problems.noName') : ''
})

/** What happens to the class before; empty if there is none. */
const effect = computed(() => {
  const after = addition.value?.before
  if (!after) return ''
  const before = classes.find((one) => one.id === after.id)!
  const [was, is] = [before, after].map((one) => namesOf(one, apart).join(', '))
  const ages = span(ageOf(before.from)!, age.value! - 1)
  return was === is ? t('ageClasses.add.shorter', { names: was, ages }) : t('ageClasses.add.renamed', { names: was, ages, now: is })
})

/** Opens the dialog with empty fields. */
function open(): void {
  from.value = ''
  for (const key of ['female', 'male', 'nonBinary', 'everybody'] as const) delete typed[key]
  checked.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

/** Hands over the new class, or goes to the first field that is wrong. */
async function add(): Promise<void> {
  checked.value = true
  if (ageProblem.value || nameProblem.value) {
    // The marks follow `checked`.
    await nextTick()
    form.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
    return
  }
  const row: AgeClassRow = { minAge: age.value!, ...names.value }
  dialog.value?.close()
  emit('added', [...others.value, toEdited(row)], namesOf(names.value, apart).join(', '))
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="add-class-title">
    <h2 id="add-class-title">{{ t('ageClasses.add.title') }}</h2>
    <form ref="form" class="stacked" novalidate autocomplete="off" @submit.prevent="add">
      <label for="new-class-age">{{ t('ageClasses.add.age') }}</label>
      <input
        id="new-class-age"
        v-model="from"
        class="age"
        type="text"
        inputmode="numeric"
        maxlength="3"
        autofocus
        :aria-invalid="ageProblem !== ''"
        :aria-describedby="ageProblem ? 'new-class-age-hint' : undefined"
      />
      <p v-if="ageProblem" id="new-class-age-hint" class="hint invalid" role="alert">{{ ageProblem }}</p>

      <fieldset>
        <legend>{{ t('ageClasses.add.names') }}</legend>
        <div class="names">
          <div v-for="key in keys" :key="key">
            <label :for="`new-class-${key}`">{{ t(`ageClasses.${key}`) }}</label>
            <input
              :id="`new-class-${key}`"
              type="text"
              :maxlength="maxClassName"
              :value="names[key]"
              :aria-invalid="isDouble(key) || (checked && isNameless)"
              aria-describedby="new-class-names-hint"
              @input="typed[key] = ($event.target as HTMLInputElement).value"
            />
          </div>
        </div>
        <p id="new-class-names-hint" class="hint" :class="{ invalid: nameProblem }">{{ nameProblem || t('ageClasses.add.namesHint') }}</p>
      </fieldset>

      <!-- Always there, so that a screen reader reads out what the age does. -->
      <div role="status">
        <div v-if="addition" class="effect">
          <p><strong>{{ t('ageClasses.add.applies', { ages: span(age!, lastAge(classes, age!)) }) }}</strong></p>
          <p v-if="effect">{{ effect }}</p>
        </div>
      </div>
      <div class="form-actions">
        <button type="submit" class="primary">{{ t('prepare.add') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>

<style scoped>
.age {
  width: 7rem;
}
fieldset {
  min-width: 0;
  margin: 1rem 0 0;
  padding: 0;
  border: 0;
}
legend {
  padding: 0;
  font-size: 1.0625rem;
  font-weight: 700;
}
.names {
  display: flex;
  flex-wrap: wrap;
  gap: 0 0.75rem;
}
.names > div {
  flex: 1 1 7rem;
  min-width: 0;
}
.names input {
  width: 100%;
}
.effect {
  margin-top: 1rem;
  padding: 0.625rem 0.75rem;
  border-radius: 8px;
  background: var(--surface);
}
.effect p {
  margin: 0;
}
</style>
