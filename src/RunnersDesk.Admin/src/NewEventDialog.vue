<script setup lang="ts">
/** Asks for what every event has. An earlier event can be the template (A-10). Everything else follows on the page for preparing it. */
import { computed, nextTick, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { dateOf, isPlausibleDay, type EventSummary, type EventView, type Race } from './events'
import { nextAfter } from './eventTemplate'
import { send } from './session'

const { templates } = defineProps<{
  /** The events a new one can be based on, in the order of the list. */
  templates: EventSummary[]
}>()
/** Sent with the id of the new event and the name of the event whose races it has got; the name is empty if there are none. */
const emit = defineEmits<{ created: [id: string, template: string] }>()

/** The fields a template fills in. */
interface Input {
  name: string
  day: string
  location: string
}
const empty: Readonly<Input> = { name: '', day: '', location: '' }

const { t, d, locale } = useI18n()
const dialog = useTemplateRef('dialog')
const form = useTemplateRef('form')
const input = reactive<Input>({ ...empty })
/** What the template has filled in, to tell it from what somebody has typed. */
const suggested = ref<Readonly<Input>>(empty)
const templateId = ref('')
const template = computed(() => templates.find((one) => one.id === templateId.value))
/** The races of the template; null until the server has answered. */
const races = ref<Race[] | null>(null)
const racesFailed = ref(false)
/** Shown after the first attempt, not while somebody is still typing. */
const checked = ref(false)
/** Key of the text for why the event was not created. */
const problem = ref<'' | 'events.createFailed' | 'events.template.gone'>('')
const busy = ref(false)

/** Opens the dialog with empty fields and without a template, so that nobody takes over the wrong event by accident. */
function open(): void {
  Object.assign(input, empty)
  suggested.value = empty
  templateId.value = ''
  races.value = null
  checked.value = false
  problem.value = ''
  dialog.value?.showModal()
}
defineExpose({ open })

/** Fills in what the chosen template suggests and shows what will be copied from it. */
function choose(): void {
  const from = template.value
  const next: Input = from ? { ...nextAfter(from), location: from.location ?? '' } : empty
  for (const field of ['name', 'day', 'location'] as const) {
    // What somebody has typed stays.
    if (input[field] === suggested.value[field]) input[field] = next[field]
  }
  suggested.value = next
  problem.value = ''
  void loadRaces()
}

/** Loads the races of the chosen template. They are only shown here; the server copies them by itself. */
async function loadRaces(): Promise<void> {
  const id = templateId.value
  races.value = null
  racesFailed.value = false
  if (!id) return
  try {
    const response = await fetch(`/api/events/${id}`)
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const loaded = (await response.json()) as EventView
    // Somebody may have chosen another one meanwhile.
    if (templateId.value === id) races.value = loaded.races
  } catch {
    if (templateId.value === id) racesFailed.value = true
  }
}

/** The races in one line, those with a planned start with its time. */
const raceList = computed(() => {
  const names = (races.value ?? []).map((race) =>
    race.plannedStart ? t('events.template.raceWithStart', { name: race.name, time: race.plannedStart.slice(0, 5) }) : race.name,
  )
  return new Intl.ListFormat(locale.value).format(names)
})

/** Name of a template in the list, with its day if another one has the same name. */
function labelOf(one: EventSummary): string {
  const isUnique = templates.filter((other) => other.name === one.name).length === 1
  return isUnique ? one.name : t('events.template.withDay', { name: one.name, day: d(dateOf(one.day), 'date') })
}

const dayMissing = computed(() => checked.value && !isPlausibleDay(input.day))
/** The day is still the suggested one, which somebody should check. */
const isDaySuggested = computed(() => template.value !== undefined && input.day === suggested.value.day)

async function create(): Promise<void> {
  if (busy.value) return
  checked.value = true
  problem.value = ''
  if (!input.name.trim() || !isPlausibleDay(input.day)) {
    // The marks follow `checked`.
    await nextTick()
    form.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
    return
  }
  busy.value = true
  // Nothing to check afterwards if the template is known to have no race.
  const copiedFrom = races.value?.length === 0 ? '' : (template.value?.name ?? '')
  try {
    const response = await send('POST', '/api/events', { ...input, templateId: templateId.value || null })
    if (response.status === 404) {
      problem.value = 'events.template.gone'
    } else {
      if (!response.ok) throw new Error(`HTTP ${response.status}`)
      const { id } = (await response.json()) as { id: string }
      dialog.value?.close()
      emit('created', id, copiedFrom)
    }
  } catch {
    problem.value = 'events.createFailed'
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="new-event-title">
    <h2 id="new-event-title">{{ t('events.new') }}</h2>
    <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
    <form ref="form" class="stacked" novalidate @submit.prevent="create">
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <template v-if="templates.length">
        <label for="new-template">{{ t('events.template.label') }}</label>
        <select id="new-template" v-model="templateId" autofocus @change="choose">
          <option value="">{{ t('events.template.none') }}</option>
          <option v-for="one in templates" :key="one.id" :value="one.id">{{ labelOf(one) }}</option>
        </select>
        <!-- Always there, so that a screen reader reads out what comes into it. -->
        <div role="status">
          <div v-if="template && (races || racesFailed)" class="effect">
            <p v-if="racesFailed">{{ t('events.template.unknown') }}</p>
            <p v-else>
              <strong>{{ t('events.template.takenOver') }}</strong>
              {{ races?.length ? t('events.template.races', { races: raceList }) : t('events.template.noRaces') }}
            </p>
            <p class="muted">{{ t('events.template.stays', { name: template.name }) }}</p>
          </div>
        </div>
      </template>
      <label for="new-name">{{ t('prepare.name') }}</label>
      <input
        id="new-name"
        v-model="input.name"
        type="text"
        autocomplete="off"
        maxlength="200"
        autofocus
        :aria-invalid="checked && !input.name.trim()"
        aria-describedby="new-name-hint"
      />
      <p id="new-name-hint" class="hint" :class="{ invalid: checked && !input.name.trim() }">{{ t(checked && !input.name.trim() ? 'prepare.nameMissing' : 'events.nameHint') }}</p>
      <label for="new-day">{{ t('prepare.day') }}</label>
      <input
        id="new-day"
        v-model="input.day"
        type="date"
        :aria-invalid="dayMissing"
        :aria-describedby="dayMissing || isDaySuggested ? 'new-day-hint' : undefined"
      />
      <p v-if="dayMissing" id="new-day-hint" class="hint invalid">{{ t('prepare.dayMissing') }}</p>
      <p v-else-if="isDaySuggested" id="new-day-hint" class="hint">
        {{ t('events.template.dayHint', { weekday: d(dateOf(input.day), 'weekday'), name: template!.name }) }}
      </p>
      <label for="new-location">{{ t('prepare.locationOptional') }}</label>
      <input id="new-location" v-model="input.location" type="text" autocomplete="off" maxlength="200" />
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t('events.create') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>

<style scoped>
.effect {
  margin-top: 0.75rem;
  padding: 0.625rem 0.75rem;
  border-radius: 8px;
  background: var(--surface);
}
.effect p {
  margin: 0;
}
</style>
