<script setup lang="ts">
/** One person of the club: what is known about them, whether they agreed to that, and their races (A-03, A-34, A-88). */
import { computed, onMounted, onUnmounted, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import DataTable from '../DataTable.vue'
import DeleteRunnerDialog from '../DeleteRunnerDialog.vue'
import { dateOf } from '../events'
import FileDialog from '../FileDialog.vue'
import { genders } from '../registrations'
import { runnerInput, type Participation, type RunnerInput, type RunnerView } from '../runners'
import { send, useSession } from '../session'
import StatusMessage from '../StatusMessage.vue'
import { timeText } from '../timeFile'

/** The fields that are saved one by one. */
type Field = keyof RunnerInput
/** Those with text, in the order of the page. The gender stands after the birth, because both together give the age class. */
const textFields = [
  { key: 'firstName', type: 'text' },
  { key: 'lastName', type: 'text' },
  { key: 'birth', type: 'text' },
  { key: 'club', type: 'text' },
  { key: 'town', type: 'text' },
  { key: 'email', type: 'email' },
  { key: 'phone', type: 'tel' },
] as const

const { t, d, locale } = useI18n()
const { can, warning } = useSession()
const id = useRoute().params.runner as string
const address = `/api/runners/${id}`

/** The person as the server has them; null before the first answer. */
const runner = ref<RunnerView | null>(null)
const missing = ref(false)
const loadFailed = ref(false)
const input = reactive<RunnerInput>({
  firstName: '',
  lastName: '',
  birth: '',
  gender: '',
  club: '',
  town: '',
  email: '',
  phone: '',
  agreed: false,
  hideName: false,
})
/** The field whose text cannot be saved. */
const invalid = ref<Field | null>(null)
/** What went wrong with saving. */
const problem = ref('')
const message = ref('')
/** Somebody has left the page. */
let disposed = false
onUnmounted(() => (disposed = true))

const name = computed(() => (runner.value ? `${runner.value.firstName} ${runner.value.lastName}` : ''))

/** Loads the person. Fields somebody has changed in the meantime and that are not saved yet keep their text. */
async function load(): Promise<void> {
  const response = await fetch(address)
  if (response.status === 404) {
    missing.value = true
    runner.value = null
    return
  }
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  const now = (await response.json()) as RunnerView
  const before = runner.value && runnerInput(runner.value, locale.value)
  const values = runnerInput(now, locale.value)
  for (const field of Object.keys(values) as Field[]) {
    if (!before || input[field] === before[field]) Object.assign(input, { [field]: values[field] })
  }
  runner.value = now
}
/** Loads the person and says if that did not work. */
async function open(): Promise<void> {
  loadFailed.value = false
  try {
    await load()
  } catch {
    loadFailed.value = true
  }
}
onMounted(open)

/** One change after the other, because each one needs the version the one before has left. */
let queue = Promise.resolve()

/** Saves one field if it holds something new. */
function save(field: Field): void {
  const value = input[field]
  const text = typeof value === 'string' ? value.trim() : value
  Object.assign(input, { [field]: text })
  if (invalid.value === field) invalid.value = null
  if ((field === 'firstName' || field === 'lastName') && !text) {
    invalid.value = field
    return
  }
  queue = queue.then(() => store(field, text))
}

/** Says what went wrong, at the bottom of the window if somebody has left this page meanwhile. */
function report(text: string): void {
  if (disposed) warning.value = text
  else problem.value = text
}

/**
 * Stores one field on top of what the server has.
 * @param field The field.
 * @param value What somebody has typed or chosen.
 */
async function store(field: Field, value: string | boolean): Promise<void> {
  // Deleted at another computer.
  if (!runner.value) return
  const before = runnerInput(runner.value, locale.value)
  if (before[field] === value) return
  problem.value = message.value = ''
  const what = t(`runners.fields.${field}`)
  try {
    let response = await put(before, field, value)
    if (response.status === 409) {
      // Somebody has changed this person at another computer. That only matters if it was the same field.
      await load()
      if (!runner.value) return
      const now = runnerInput(runner.value, locale.value)
      if (now[field] !== before[field]) {
        Object.assign(input, { [field]: now[field] })
        return report(t('runners.changedMeanwhile', { what }))
      }
      response = await put(now, field, value)
    }
    if (response.status === 422) {
      invalid.value = 'birth'
      if (disposed) report(t('registrations.birthInvalid'))
      return
    }
    if (response.status !== 404 && !response.ok) throw new Error(`HTTP ${response.status}`)
    await load()
    // The server writes some values in its own way, for example 1987 for "87". A newer text that is not saved yet stays.
    if (runner.value && input[field] === value) Object.assign(input, { [field]: runnerInput(runner.value, locale.value)[field] })
    if (runner.value) message.value = t('prepare.saved', { what })
  } catch {
    report(t('prepare.saveFailed'))
    // A box or a list shows again what is stored: the consent must not look given if it is not. Typed text stays, so that nobody has to type it again.
    const isChoice = typeof value === 'boolean' || field === 'gender'
    if (isChoice && runner.value && input[field] === value) Object.assign(input, { [field]: runnerInput(runner.value, locale.value)[field] })
  }
}

/** Sends the person as known, with one new value. */
function put(known: RunnerInput, field: Field, value: string | boolean): Promise<Response> {
  const body = { ...known, [field]: value }
  return send('PUT', address, { ...body, gender: body.gender || null, version: runner.value!.version })
}

/** What the consent means for this person. */
const consentHint = computed(() => {
  const agreedOn = runner.value?.agreedOn
  if (!agreedOn) return t('runners.notAgreed', { name: name.value })
  const text = runner.value?.birthYear === null ? 'runners.agreedWithoutYear' : 'runners.agreedOn'
  return t(text, { day: d(dateOf(agreedOn), 'date'), name: name.value })
})

/** Place of a race as people say it: among all, and within the age class. */
function placeOf(race: Participation): string {
  if (race.status !== 'Regular') return t(`runners.status.${race.status}`)
  const overall = race.place === null ? '' : t('runners.place', { place: race.place })
  const inClass = race.ageClassPlace === null ? '' : t('runners.placeInClass', { place: race.ageClassPlace, ageClass: race.ageClass })
  return [overall, inClass].filter(Boolean).join(', ')
}

const deleteDialog = useTemplateRef('deleteDialog')
const dataDialog = useTemplateRef('dataDialog')
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ name || t('pages.runner.title') }}</h1>
      <p v-if="runner" class="muted lead">{{ t('prepare.lead') }}</p>
    </div>
    <div class="buttons">
      <RouterLink to="/runners" class="button">{{ t('runners.toList') }}</RouterLink>
      <button v-if="runner && can('ExportRunners')" type="button" aria-haspopup="dialog" @click="dataDialog?.open()">
        {{ t('runners.data.open') }}
      </button>
      <button v-if="runner && can('DeleteRunners')" type="button" aria-haspopup="dialog" @click="deleteDialog?.open()">
        {{ t('runners.delete.open') }}
      </button>
    </div>
  </div>
  <p v-if="missing" role="alert">{{ t('runners.missing') }}</p>
  <template v-else-if="loadFailed">
    <p role="alert">{{ t('runners.personFailed') }}</p>
    <button type="button" @click="open">{{ t('events.retry') }}</button>
  </template>
  <template v-if="runner">
    <p v-if="problem" role="alert">{{ problem }}</p>
    <!-- Not a form: nothing waits for a button. -->
    <div class="fields">
      <template v-for="field in textFields" :key="field.key">
        <div>
          <label :for="`runner-${field.key}`">{{ t(`runners.fields.${field.key}`) }}</label>
          <input
            :id="`runner-${field.key}`"
            v-model="input[field.key]"
            :type="field.type"
            autocomplete="off"
            :maxlength="field.key === 'birth' ? 40 : 200"
            :list="field.key === 'club' ? 'runner-clubs' : undefined"
            :aria-invalid="invalid === field.key"
            :aria-describedby="invalid === field.key ? `runner-${field.key}-hint` : undefined"
            @change="save(field.key)"
          />
          <p v-if="invalid === field.key" :id="`runner-${field.key}-hint`" class="hint invalid" role="alert">
            {{ t(`registrations.${field.key === 'birth' ? 'birthInvalid' : `${field.key}Missing`}`) }}
          </p>
        </div>
        <div v-if="field.key === 'birth'">
          <label for="runner-gender">{{ t('runners.fields.gender') }}</label>
          <select id="runner-gender" v-model="input.gender" @change="save('gender')">
            <option value="">{{ t('registrations.genders.none') }}</option>
            <option v-for="gender in genders" :key="gender" :value="gender">{{ t(`registrations.genders.${gender}`) }}</option>
          </select>
        </div>
      </template>
      <datalist id="runner-clubs"><option v-for="club in runner.clubs" :key="club" :value="club" /></datalist>
    </div>
    <p class="hint">{{ t('runners.reach') }}</p>

    <div class="tick">
      <input id="runner-agreed" v-model="input.agreed" type="checkbox" aria-describedby="runner-agreed-hint" @change="save('agreed')" />
      <div>
        <label for="runner-agreed">{{ t('runners.fields.agreed') }}</label>
        <p id="runner-agreed-hint" class="hint">
          {{ consentHint }}
        </p>
      </div>
    </div>
    <div class="tick">
      <input id="runner-hide" v-model="input.hideName" type="checkbox" @change="save('hideName')" />
      <label for="runner-hide">{{ t('runners.fields.hideName') }}</label>
    </div>

    <h2>{{ t('runners.races') }}</h2>
    <p v-if="!runner.participations.length" class="muted">{{ t('runners.noRaces') }}</p>
    <DataTable
      v-else
      :label="t('runners.races')"
      :rows="runner.participations"
      :columns="[
        { key: 'event', label: t('events.columns.name') },
        { key: 'day', label: t('prepare.day') },
        { key: 'race', label: t('registrations.race') },
        { key: 'time', label: t('results.time'), right: true },
        { key: 'place', label: t('results.place') },
      ]"
    >
      <template #event="{ row }">
        <RouterLink :to="`/events/${row.eventId}`" class="open">{{ row.eventName }}</RouterLink>
      </template>
      <template #day="{ row }">{{ d(dateOf(row.day), 'date') }}</template>
      <template #race="{ row }">{{ row.raceName }}</template>
      <template #time="{ row }">{{ row.timeMs === null ? '' : timeText(row.timeMs, locale) }}</template>
      <template #place="{ row }">{{ placeOf(row) }}</template>
    </DataTable>
    <p v-if="!can('DeleteRunners')" class="muted">{{ t('runners.delete.notMine') }}</p>
    <DeleteRunnerDialog v-else ref="deleteDialog" :runner="runner" />
    <FileDialog
      v-if="can('ExportRunners')"
      ref="dataDialog"
      :title="t('runners.data.title', { name })"
      :file="t('runners.data.file', { name })"
      :address="`${address}/data.pdf?language=${locale}`"
    >
      <p>{{ t('runners.data.content', { name }) }}</p>
      <p>{{ t('runners.data.several') }}</p>
    </FileDialog>
  </template>
  <StatusMessage v-model="message" />
</template>

<style scoped>
.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 1rem;
}
.fields {
  display: grid;
  /* As many in a row as there is room for, one in a narrow window. */
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 14rem), 1fr));
  gap: 0.875rem 1rem;
}
.fields > div {
  min-width: 0;
}
.fields label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
.fields :is(input, select) {
  width: 100%;
}
h2 {
  margin: 1.5rem 0 0.5rem;
}
.open {
  display: inline-flex;
  align-items: center;
  min-height: 44px;
  overflow-wrap: anywhere;
}
</style>
