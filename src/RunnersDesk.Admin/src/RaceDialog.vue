<script setup lang="ts">
/** Adds, changes or removes one race of an event (A-11, A-12, A-18). */
import { computed, nextTick, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AgeClassOptions from './AgeClassOptions.vue'
import { refusedBecause, type EventView, type Race } from './events'
import { send } from './session'

/** Component props. */
const props = defineProps<{
  /** The event of the race. */
  event: EventView
}>()
const emit = defineEmits<{
  /** The server has changed something. */
  changed: [message: string, removed: boolean]
  /** Somebody else has changed the race since the page was loaded. */
  outdated: []
}>()

/** The longest distance the server takes, in metres. */
const longestDistance = 1_000_000
/** Below this, a number without a unit is more likely meant in kilometres. */
const shortestWithoutUnit = 100

const { t, n } = useI18n()
const dialog = useTemplateRef('dialog')
const form = useTemplateRef('form')
const startField = useTemplateRef('startField')
/** The race that is changed; null for a new one. */
const race = ref<Race | null>(null)
const input = reactive({ name: '', distance: '', start: '', withoutScoring: false, ageClasses: '' })
/** Shown after the first attempt, not while somebody is still typing. */
const checked = ref(false)
/** The field for the time holds only a part of one. It gives an empty text then, which would silently mean "none". */
const startIncomplete = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')
const busy = ref(false)

/** The distance in metres, from texts such as "10000", "10.000 m" or "21,1 km"; null without any, NaN if it cannot be read. */
const distance = computed(() => {
  const text = input.distance.trim().toLowerCase()
  if (!text) return null
  const kilometres = /^(\d+(?:[.,]\d+)?)\s*km$/.exec(text)
  if (kilometres) return Math.round(Number(kilometres[1]!.replace(',', '.')) * 1000)
  // Whole metres, also with a separator between the thousands.
  const metres = /^(\d+|\d{1,3}(?:[.,'’\s]\d{3})+)\s*m?$/.exec(text)
  return metres ? Number(metres[1]!.replace(/\D/g, '')) : NaN
})
/** Key of the text for what is wrong with the distance; empty if nothing is. */
const distanceProblem = computed(() => {
  if (distance.value === null) return ''
  if (!(distance.value > 0 && distance.value <= longestDistance)) return 'prepare.distanceRange'
  const hasUnit = /m$/i.test(input.distance.trim())
  return distance.value < shortestWithoutUnit && !hasUnit ? 'prepare.distanceUnit' : ''
})

/**
 * Opens the dialog.
 * @param changed The race to change; without it, a new one is added.
 */
function open(changed?: Race): void {
  race.value = changed ?? null
  input.name = changed?.name ?? ''
  const metres = changed?.distanceMeters
  // With its unit if it would be asked for otherwise.
  if (metres) input.distance = metres < shortestWithoutUnit ? `${metres} m` : String(metres)
  else input.distance = ''
  // Without the seconds, which nobody plans.
  input.start = changed?.plannedStart?.slice(0, 5) ?? ''
  input.withoutScoring = changed?.withoutScoring ?? false
  // Empty for those of the event.
  input.ageClasses = changed?.ageClasses?.key ?? ''
  checked.value = startIncomplete.value = false
  problem.value = ''
  dialog.value?.showModal()
}
defineExpose({ open })

/** Sends a change and closes the dialog if it worked. */
async function run(request: () => Promise<Response>, message: string, removed: boolean): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  try {
    const response = await request()
    const reason = await refusedBecause(response)
    if (reason) {
      problem.value = `prepare.refused.${reason}`
      if (reason === 'AgeClassesGone') input.ageClasses = ''
      if (reason === 'ChangedMeanwhile' || reason === 'AgeClassesGone') emit('outdated')
    }
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      dialog.value?.close()
      emit('changed', message, removed)
    }
  } catch {
    problem.value = 'prepare.saveFailed'
  }
  busy.value = false
}

async function save(): Promise<void> {
  checked.value = true
  startIncomplete.value = startField.value?.validity?.badInput ?? false
  const name = input.name.trim()
  if (!name || distanceProblem.value || startIncomplete.value) {
    // The marks follow `checked`.
    await nextTick()
    form.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
    return
  }
  const body = {
    name,
    distanceMeters: distance.value,
    plannedStart: input.start ? `${input.start}:00` : null,
    withoutScoring: input.withoutScoring,
    ageClasses: input.ageClasses || null,
    // As this page has shown the race, so that a change at another computer is not lost.
    known: race.value && {
      name: race.value.name,
      distanceMeters: race.value.distanceMeters,
      plannedStart: race.value.plannedStart,
      withoutScoring: race.value.withoutScoring,
      ageClasses: race.value.ageClasses?.key ?? null,
    },
  }
  const path = `/api/events/${props.event.id}/races`
  await run(() => (race.value ? send('PUT', `${path}/${race.value.id}`, body) : send('POST', path, body)), t('prepare.saved', { what: name }), false)
}

function remove(): Promise<void> {
  const { id, name } = race.value!
  return run(() => fetch(`/api/events/${props.event.id}/races/${id}`, { method: 'DELETE' }), t('prepare.removed', { what: name }), true)
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="race-title">
    <h2 id="race-title">{{ race ? t('prepare.changeOne', { name: race.name }) : t('prepare.addRace') }}</h2>
    <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
    <form ref="form" class="stacked" novalidate @submit.prevent="save">
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <label for="race-name">{{ t('prepare.name') }}</label>
      <input id="race-name" v-model="input.name" type="text" autocomplete="off" maxlength="200" autofocus :aria-invalid="checked && !input.name.trim()" aria-describedby="race-name-hint" />
      <p id="race-name-hint" class="hint" :class="{ invalid: checked && !input.name.trim() }">{{ t(checked && !input.name.trim() ? 'prepare.nameMissing' : 'prepare.raceNameHint') }}</p>
      <label for="race-distance">{{ t('prepare.distanceMeters') }}</label>
      <input
        id="race-distance"
        v-model="input.distance"
        type="text"
        autocomplete="off"
        :aria-invalid="checked && distanceProblem !== ''"
        aria-describedby="race-distance-hint"
      />
      <p id="race-distance-hint" class="hint" :class="{ invalid: checked && distanceProblem }">
        {{ checked && distanceProblem ? t(distanceProblem, { largest: n(longestDistance), number: distance }) : t('prepare.distanceHint') }}
      </p>
      <label for="race-start">{{ t('prepare.startOptional') }}</label>
      <input id="race-start" ref="startField" v-model="input.start" type="time" :aria-invalid="checked && startIncomplete" aria-describedby="race-start-hint" />
      <p id="race-start-hint" class="hint" :class="{ invalid: checked && startIncomplete }">{{ t(checked && startIncomplete ? 'prepare.startIncomplete' : 'prepare.startHint') }}</p>
      <label class="check"><input id="race-unscored" v-model="input.withoutScoring" type="checkbox" aria-describedby="race-unscored-hint" />{{ t('prepare.unscored') }}</label>
      <p id="race-unscored-hint" class="hint">{{ t('prepare.unscoredHint') }}</p>
      <template v-if="!input.withoutScoring">
        <label for="race-classes">{{ t('prepare.ageClasses') }}</label>
        <select id="race-classes" v-model="input.ageClasses" aria-describedby="race-classes-hint">
          <option value="">{{ t('prepare.classesOfEvent', { name: event.ageClasses.name }) }}</option>
          <AgeClassOptions :choices="event.ageClassChoices" :current="race?.ageClasses ?? null" />
        </select>
        <p id="race-classes-hint" class="hint">{{ t('prepare.classesHint') }}</p>
      </template>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t(race ? 'prepare.save' : 'prepare.add') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
        <button v-if="race && !race.entries" type="button" class="quiet remove" :disabled="busy" @click="remove">{{ t('prepare.remove') }}</button>
      </div>
      <p v-if="race?.entries" class="hint">{{ t('prepare.notRemovable', race.entries) }}</p>
    </form>
  </dialog>
</template>

<style scoped>
.check {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  min-height: 44px;
}
.check input {
  flex: none;
  width: 20px;
  min-height: 20px;
  margin: 0;
}
.remove {
  margin-left: auto;
}
</style>
