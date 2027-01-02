<script setup lang="ts">
/** Creates age classes of the club, as a copy of others or from a small start. */
import { nextTick, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { ageClassesAddress, maxSetName, type AgeClassOverview, type AgeClassRow, type AgeClassSet } from './ageClasses'
import { send } from './session'

const { overview } = defineProps<{
  /** What can be copied. */
  overview: AgeClassOverview
}>()
const emit = defineEmits<{ /** The age classes are there. */ created: [id: string] }>()
const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const nameField = useTemplateRef('nameField')

const name = ref('')
/** Name of the copied ones, or one of the two small starts. */
const start = ref('')
/** Key of the text for what is wrong with the name. */
const nameProblem = ref<'' | 'ageClasses.nameMissing' | 'ageClasses.nameTaken'>('')
const failed = ref(false)
const busy = ref(false)

/**
 * Opens the dialog.
 * @param from The age classes to copy; without them the first delivered ones are chosen.
 */
function open(from?: AgeClassSet): void {
  name.value = from ? t('ageClasses.copyOf', { name: from.name }).slice(0, maxSetName) : ''
  start.value = from?.name ?? overview.delivered[0]!.name
  nameProblem.value = ''
  failed.value = false
  dialog.value?.showModal()
}
defineExpose({ open })

/** The classes to start with. */
function firstRows(): AgeClassRow[] {
  const empty = { female: null, male: null, nonBinary: null, everybody: null }
  if (start.value === 'walking') {
    return [
      { ...empty, minAge: 0, everybody: t('ageClasses.starts.until64') },
      { ...empty, minAge: 65, everybody: t('ageClasses.starts.from65') },
    ]
  }
  return [{ ...empty, minAge: 0, female: t('ageClasses.female'), male: t('ageClasses.male'), nonBinary: t('ageClasses.nonBinary') }]
}

/** Shows what is wrong with the name and goes there. */
async function complain(problem: typeof nameProblem.value): Promise<void> {
  nameProblem.value = problem
  // The hint appears in the page only after Vue has drawn it again, and a screen reader reads it out together with the field.
  await nextTick()
  nameField.value?.focus()
}

/** Creates the age classes. */
async function create(): Promise<void> {
  if (busy.value) return
  failed.value = false
  nameProblem.value = ''
  if (!name.value.trim()) return complain('ageClasses.nameMissing')

  busy.value = true
  try {
    const copied = [...overview.own, ...overview.delivered].find((set) => set.name === start.value)
    const response = await send('POST', ageClassesAddress, {
      name: name.value.trim(),
      reference: copied?.reference ?? 'CalendarYear',
      rows: copied?.rows ?? firstRows(),
    })
    if (response.status === 409) await complain('ageClasses.nameTaken')
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      const { id } = (await response.json()) as { id: string }
      dialog.value?.close()
      emit('created', id)
    }
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="new-classes-title">
    <h2 id="new-classes-title">{{ t('ageClasses.newTitle') }}</h2>
    <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
    <form class="stacked" novalidate autocomplete="off" @submit.prevent="create">
      <p v-if="failed" role="alert">{{ t('certificates.failed') }}</p>
      <label for="classes-name">{{ t('prepare.name') }}</label>
      <input
        id="classes-name"
        ref="nameField"
        v-model="name"
        type="text"
        autofocus
        :maxlength="maxSetName"
        :aria-invalid="nameProblem !== ''"
        aria-describedby="classes-name-hint"
      />
      <p id="classes-name-hint" class="hint" :class="{ invalid: nameProblem }">{{ t(nameProblem || 'ageClasses.nameHint') }}</p>

      <label for="classes-start">{{ t('ageClasses.startWith') }}</label>
      <select id="classes-start" v-model="start" aria-describedby="classes-start-hint">
        <optgroup v-if="overview.own.length" :label="t('ageClasses.sources.Own')">
          <option v-for="set in overview.own" :key="set.name">{{ set.name }}</option>
        </optgroup>
        <optgroup :label="t('ageClasses.sources.Delivered')">
          <option v-for="set in overview.delivered" :key="set.name">{{ set.name }}</option>
        </optgroup>
        <optgroup :label="t('ageClasses.starts.small')">
          <option value="walking">{{ t('ageClasses.starts.walking') }}</option>
          <option value="genders">{{ t('ageClasses.starts.genders') }}</option>
        </optgroup>
      </select>
      <p id="classes-start-hint" class="hint">{{ t('ageClasses.startHint') }}</p>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t(busy ? 'certificates.creating' : 'certificates.create') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>
