<script setup lang="ts">
/** Edits age classes of the club (A-23). Nothing is stored before "Save", because a half-finished set would already change races. */
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { onBeforeRouteLeave, useRoute, type RouteLocationNormalized, useRouter } from 'vue-router'
import {
  ageClassesAddress,
  ageOf,
  byAge,
  classAt,
  fillNames,
  findProblems,
  genderKeys,
  highestAge,
  lastAge,
  loadAgeClasses,
  maxClassName,
  maxSetName,
  namesOf,
  toEdited,
  toRow,
  type AgeClassUse,
  type AgeReference,
  type EditedClass,
  type NameKey,
} from '../ageClasses'
import { useAgeText } from '../ageText'
import AddAgeClassDialog from '../AddAgeClassDialog.vue'
import DataTable from '../DataTable.vue'
import { send } from '../session'
import StatusMessage from '../StatusMessage.vue'

const { t, n } = useI18n()
const { span } = useAgeText()
const router = useRouter()
const id = useRoute().params.set as string

const addDialog = useTemplateRef('addDialog')
const saveDialog = useTemplateRef('saveDialog')
const leaveDialog = useTemplateRef('leaveDialog')
const form = useTemplateRef('form')
const addButton = useTemplateRef('addButton')

/** The name the server has; empty until it has answered. */
const storedName = ref('')
const name = ref('')
const reference = ref<AgeReference>('CalendarYear')
/** Each gender has its own classes. */
const apart = ref(true)
const classes = ref<EditedClass[]>([])
/** What the server has, to see whether something is not saved yet. */
const saved = ref('')
/** Shown after the first attempt, not while somebody is still typing. */
const checked = ref(false)
/** Events that change with the next saving; asked about before. */
const uses = ref<AgeClassUse[]>([])
/** Key of the text for what went wrong. */
const problem = ref<'' | 'loadFailed' | 'missing' | 'saveFailed' | 'nameTaken'>('')
const message = ref('')
const busy = ref(false)

/** What is sent to the server. */
const body = computed(() => ({
  name: name.value.trim(),
  reference: reference.value,
  rows: byAge(classes.value).map((one) => toRow(one, apart.value)),
}))
const isChanged = computed(() => storedName.value !== '' && JSON.stringify(body.value) !== saved.value)
const nameKeys = computed<readonly NameKey[]>(() => (apart.value ? genderKeys : ['everybody']))
const problems = computed(() => (checked.value ? findProblems(classes.value, apart.value) : new Map()))
const isNameless = computed(() => checked.value && !body.value.name)
/** The youngest age with a class; null without any class. */
const youngest = computed(() => {
  const ages = classes.value.map((one) => ageOf(one.from)).filter((age) => age !== null)
  return ages.length ? Math.min(...ages) : null
})

/** Loads the age classes. */
async function load(): Promise<void> {
  problem.value = ''
  try {
    const set = (await loadAgeClasses()).own.find((one) => one.id === id)
    if (!set) {
      problem.value = 'missing'
      return
    }
    name.value = set.name
    reference.value = set.reference
    apart.value = set.rows.every((row) => row.everybody === null)
    classes.value = set.rows.map(toEdited)
    storedName.value = set.name
    saved.value = JSON.stringify(body.value)
  } catch {
    problem.value = 'loadFailed'
  }
}
onMounted(load)

/** Ages a class applies to; empty as long as its first age makes no sense. */
function agesOf(one: EditedClass): string {
  const from = ageOf(one.from)
  return from === null ? '' : span(from, lastAge(classes.value, from))
}
/** What a class is called for a screen reader and in messages. */
const titleOf = (one: EditedClass) => namesOf(one, apart.value).join(', ') || t('ageClasses.unnamed', { from: one.from })

/** Switches between one scoring for everybody and one for each gender. */
function setApart(on: boolean): void {
  apart.value = on
  classes.value = fillNames(classes.value, on)
}

/** Takes over the classes with the new one. */
function added(all: EditedClass[], what: string): void {
  classes.value = byAge(all)
  message.value = t('ageClasses.add.done', { name: what })
}

/** Removes a class. The one before it then reaches further. */
function remove(one: EditedClass): void {
  message.value = t('ageClasses.removed', { name: titleOf(one) })
  classes.value = classes.value.filter((other) => other.id !== one.id)
  // The button has gone with its row, and the focus with it.
  addButton.value?.focus()
}

/** Checks everything, then saves, or asks first if that changes events. */
async function save(): Promise<void> {
  if (busy.value) return
  checked.value = true
  problem.value = message.value = ''
  classes.value = byAge(classes.value)
  // The marks follow `checked`.
  await nextTick()
  if (isNameless.value || problems.value.size || !classes.value.length) {
    form.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
    return
  }
  if (!isChanged.value) {
    message.value = t('prepare.saved', { what: name.value.trim() })
    return
  }

  busy.value = true
  try {
    // Asked again, because registrations may have come in while this page was open.
    const set = (await loadAgeClasses()).own.find((one) => one.id === id)
    if (!set) problem.value = 'missing'
    else if (set.usedBy.length) {
      uses.value = set.usedBy
      saveDialog.value?.showModal()
    } else await store()
  } catch {
    problem.value = 'saveFailed'
  }
  busy.value = false
}

/** Saves after the question. */
async function confirmed(): Promise<void> {
  saveDialog.value?.close()
  busy.value = true
  await store().catch(() => (problem.value = 'saveFailed'))
  busy.value = false
}

/** Sends the age classes. */
async function store(): Promise<void> {
  const sent = body.value
  const response = await send('PUT', `${ageClassesAddress}/${id}`, sent)
  if (response.status === 409) problem.value = 'nameTaken'
  else if (response.status === 404) problem.value = 'missing'
  else if (!response.ok) throw new Error(`HTTP ${response.status}`)
  else {
    storedName.value = sent.name
    saved.value = JSON.stringify(sent)
    checked.value = false
    message.value = t('prepare.saved', { what: sent.name })
  }
}

/** Where somebody wants to go; null if they are not leaving, or have already said that the changes can go. */
let target: RouteLocationNormalized | null = null
let mayLeave = false
onBeforeRouteLeave((to) => {
  if (mayLeave || !isChanged.value) return true
  target = to
  leaveDialog.value?.showModal()
  return false
})
/** Leaves without saving. */
function leave(): void {
  mayLeave = true
  leaveDialog.value?.close()
  void router.push(target!.fullPath)
}
/** The browser asks by itself when somebody closes the window or reloads the page. */
function warnBeforeUnload(event: BeforeUnloadEvent): void {
  if (isChanged.value) event.preventDefault()
}
onMounted(() => window.addEventListener('beforeunload', warnBeforeUnload))
onBeforeUnmount(() => window.removeEventListener('beforeunload', warnBeforeUnload))

const thisYear = new Date().getFullYear()
const birthYear = ref('')
/** In which class somebody of this year of birth runs this year; empty without a usable year. */
const tried = computed(() => {
  const year = Number(birthYear.value)
  if (!/^\d{4}$/.test(birthYear.value.trim()) || year > thisYear || thisYear - year > highestAge) return ''
  const classOf = (age: number) => {
    const found = classAt(classes.value, age)
    return found ? titleOf(found) : t('ageClasses.try.none')
  }
  const age = thisYear - year
  const after = classOf(age)
  const before = classOf(age - 1)
  // By the day of the race it depends on whether the birthday has already been.
  return reference.value === 'EventDate' && before !== after
    ? t('ageClasses.try.both', { before, after })
    : t('ageClasses.try.result', { year: String(thisYear), names: after })
})
</script>

<template>
  <h1>{{ storedName ? t('ageClasses.titleOf', { name: storedName }) : t('pages.ageClass.title') }}</h1>
  <p v-if="problem" role="alert">{{ t(`ageClasses.${problem}`) }}</p>
  <button v-if="problem === 'loadFailed'" type="button" @click="load">{{ t('retention.retry') }}</button>
  <p><RouterLink to="/settings/age-classes">{{ t('ageClasses.back') }}</RouterLink></p>

  <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
  <form v-if="storedName && problem !== 'missing'" ref="form" class="stacked" novalidate autocomplete="off" @submit.prevent="save">
    <label for="set-name">{{ t('prepare.name') }}</label>
    <input
      id="set-name"
      v-model="name"
      class="short"
      type="text"
      :maxlength="maxSetName"
      :aria-invalid="isNameless || problem === 'nameTaken'"
      :aria-describedby="isNameless ? 'set-name-hint' : undefined"
    />
    <p v-if="isNameless" id="set-name-hint" class="hint invalid">{{ t('ageClasses.nameMissing') }}</p>

    <label for="set-reference">{{ t('ageClasses.reference') }}</label>
    <select id="set-reference" v-model="reference" class="short">
      <option value="CalendarYear">{{ t('ageClasses.references.CalendarYear') }}</option>
      <option value="EventDate">{{ t('ageClasses.references.EventDate') }}</option>
    </select>

    <label class="check">
      <input
        id="set-apart"
        type="checkbox"
        :checked="apart"
        aria-describedby="set-apart-hint"
        @change="setApart(($event.target as HTMLInputElement).checked)"
      />{{ t('ageClasses.apart') }}
    </label>
    <p id="set-apart-hint" class="hint">{{ t('ageClasses.apartHint') }}</p>

    <div class="heading">
      <h2>{{ t('ageClasses.classes') }}</h2>
      <button ref="addButton" type="button" aria-haspopup="dialog" @click="addDialog?.open()">{{ t('ageClasses.add.title') }}</button>
    </div>
    <p v-if="!classes.length" :class="{ invalid: checked }">{{ t('ageClasses.noClasses') }}</p>
    <DataTable
      v-else
      :label="t('ageClasses.classes')"
      :rows="classes"
      :columns="[
        { key: 'from', label: t('ageClasses.from') },
        { key: 'ages', label: t('ageClasses.ages') },
        ...nameKeys.map((key) => ({ key, label: t(`ageClasses.${key}`) })),
        { key: 'action', label: t('prepare.action') },
      ]"
    >
      <template #from="{ row }">
        <input
          v-model="row.from"
          class="age"
          type="text"
          inputmode="numeric"
          maxlength="3"
          :aria-label="t('ageClasses.fromOf', { name: titleOf(row) })"
          :aria-invalid="['age', 'ageTwice'].includes(problems.get(row.id) ?? '')"
        />
      </template>
      <template #ages="{ row }">{{ agesOf(row) }}</template>
      <template v-for="key in nameKeys" :key="key" #[key]="{ row }">
        <input
          v-model="row[key]"
          class="name"
          type="text"
          :maxlength="maxClassName"
          :aria-label="t('ageClasses.nameOf', { who: t(`ageClasses.${key}`), from: row.from })"
          :aria-invalid="['noName', 'nameTwice'].includes(problems.get(row.id) ?? '')"
        />
      </template>
      <template #action="{ row }">
        <button type="button" class="quiet" :aria-label="t('ageClasses.removeOne', { name: titleOf(row) })" @click="remove(row)">{{ t('prepare.remove') }}</button>
      </template>
    </DataTable>
    <!-- Every alert has a coloured box, which would be an empty bar without a problem. -->
    <div v-if="problems.size" role="alert">
      <ul>
        <li v-for="one in classes.filter((other) => problems.has(other.id))" :key="one.id">
          {{ t('ageClasses.problemOf', { name: titleOf(one), problem: t(`ageClasses.problems.${problems.get(one.id)}`, { highest: highestAge }) }) }}
        </li>
      </ul>
    </div>
    <p v-if="apart" class="hint">{{ t('ageClasses.emptyName') }}</p>
    <p v-if="youngest" class="hint">{{ t('ageClasses.younger', { age: youngest }) }}</p>

    <div class="try">
      <label for="try-year">{{ t('ageClasses.try.label') }}</label>
      <input id="try-year" v-model="birthYear" class="age" type="text" inputmode="numeric" maxlength="4" />
      <span role="status">{{ tried }}</span>
    </div>

    <div class="form-actions">
      <button type="submit" class="primary" :disabled="busy">{{ t('prepare.save') }}</button>
      <span v-if="isChanged" class="muted">{{ t('ageClasses.unsaved') }}</span>
    </div>
  </form>

  <AddAgeClassDialog ref="addDialog" :classes="classes" :apart="apart" @added="added" />

  <dialog ref="saveDialog" aria-labelledby="save-classes-title">
    <h2 id="save-classes-title">{{ t('ageClasses.confirm.title') }}</h2>
    <p>{{ t('ageClasses.confirm.lead') }}</p>
    <ul>
      <li v-for="use in uses" :key="use.eventId">
        <strong>{{ use.name }}</strong><template v-if="use.races.length">{{ ` (${use.races.join(', ')})` }}</template>{{ `: ${t('ageClasses.confirm.entries', { count: n(use.entries) }, use.entries)}` }}
      </li>
    </ul>
    <p class="note">{{ t('ageClasses.confirm.closed') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" @click="confirmed">{{ t('prepare.save') }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="saveDialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>

  <dialog ref="leaveDialog" aria-labelledby="leave-classes-title">
    <h2 id="leave-classes-title">{{ t('ageClasses.leave.title') }}</h2>
    <p>{{ t('ageClasses.leave.text') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" autofocus @click="leaveDialog?.close()">{{ t('ageClasses.leave.stay') }}</button>
      <button type="button" @click="leave">{{ t('ageClasses.leave.discard') }}</button>
    </div>
  </dialog>
  <StatusMessage v-model="message" />
</template>

<style scoped>
/* A message at the bottom of the window must not cover the button for saving. */
form {
  padding-bottom: 4.5rem;
}
.short {
  max-width: 26rem;
}
.check {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  min-height: 44px;
  margin-bottom: 0;
}
.check input {
  flex: none;
  width: 20px;
  min-height: 20px;
  margin: 0;
}
.heading {
  margin: 1.5rem 0 0.5rem;
}
.heading h2 {
  margin: 0;
}
.heading + table :deep(td) {
  /* Otherwise the frames of the fields touch each other. */
  height: 3.25rem;
}
.age {
  width: 5rem;
}
.name {
  width: 100%;
  max-width: 11rem;
}
.try {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 0.75rem;
  margin-top: 1rem;
  padding: 0.625rem 0.75rem;
  border-radius: 8px;
  background: var(--surface);
}
.try label {
  font-weight: 650;
}
</style>
