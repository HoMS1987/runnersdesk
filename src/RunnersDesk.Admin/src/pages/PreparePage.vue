<script setup lang="ts">
/** What has to be known about an event before registrations come in: name, day, place, age classes and its races. */
import { computed, reactive, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import AgeClassOptions from '../AgeClassOptions.vue'
import DataTable from '../DataTable.vue'
import DeleteEventDialog from '../DeleteEventDialog.vue'
import { isPlausibleDay, refusedBecause, useEditable, useEvent, type EventView } from '../events'
import RaceDialog from '../RaceDialog.vue'
import { send, useSession } from '../session'
import StatusMessage from '../StatusMessage.vue'

/** The fields that are saved one by one. */
type Field = 'name' | 'day' | 'location' | 'ageClasses'
const fields: readonly Field[] = ['name', 'day', 'location', 'ageClasses']

const { t, n } = useI18n()
const { can, warning } = useSession()
const { event, problem: missing, reload } = useEvent()
const editable = useEditable(event, () => can('ManageEvents'))

const input = reactive<Record<Field, string>>({ name: '', day: '', location: '', ageClasses: '' })
/** The field whose text cannot be saved. */
const invalid = ref<Field | null>(null)
/** Key of the text for what went wrong with saving. */
const problem = ref('')
const message = ref('')

/** What a field shows for an event. */
const textOf = (from: EventView, field: Field) => (field === 'ageClasses' ? from.ageClasses.key : (from[field] ?? ''))
watch(
  event,
  (now, before) => {
    if (!now) return
    for (const field of fields) {
      // After saving one field, another one may already hold something new that is not saved yet.
      if (now.id !== before?.id || input[field] === textOf(before, field)) input[field] = textOf(now, field)
    }
  },
  { immediate: true },
)

/** One change after the other, so that the last one typed is also the last one stored. */
let queue = Promise.resolve()
/** The text that waits to be stored for each field of an event. Leaving a field reports it twice, as changed and as left. */
const waiting = new Map<string, string>()

/**
 * Saves one field if it holds something new.
 * @param field The field.
 * @param typing The person is still in the field, so an incomplete day is no mistake yet.
 */
function save(field: Field, typing = false): void {
  const { id } = event.value!
  const text = (input[field] = input[field].trim())
  const valid = field === 'day' ? isPlausibleDay(text) : field !== 'name' || text !== ''
  if (!valid && typing) return
  if (invalid.value === field) invalid.value = null
  if (!valid) {
    invalid.value = field
    return
  }
  const key = `${id}/${field}`
  if (waiting.get(key) === text) return
  waiting.set(key, text)
  queue = queue.then(async () => {
    await store(id, field, text)
    // Something newer for this field still waits.
    if (waiting.get(key) === text) waiting.delete(key)
  })
}

async function store(id: string, field: Field, text: string): Promise<void> {
  // Somebody may have left while an earlier change was on its way. This one still has to be stored.
  const isOpen = () => event.value?.id === id
  // The change before has already brought this value.
  if (isOpen() && text === textOf(event.value!, field)) return
  problem.value = message.value = ''
  try {
    const response = await send('PATCH', `/api/events/${id}`, { [field]: text })
    const reason = await refusedBecause(response)
    if (!reason && !response.ok) throw new Error(`HTTP ${response.status}`)
    if (!isOpen()) {
      if (reason) warning.value = t(`prepare.refused.${reason}`)
      return
    }
    await reload()
    // What was chosen is not in the list any more, so the list would show nothing.
    if (reason === 'AgeClassesGone' && event.value) input.ageClasses = event.value.ageClasses.key
    if (reason) problem.value = `prepare.refused.${reason}`
    else message.value = t('prepare.saved', { what: t(`prepare.${field}`) })
  } catch {
    // Without the page only the frame can still say it.
    if (isOpen()) problem.value = 'prepare.saveFailed'
    else warning.value = t('prepare.saveFailed')
  }
}

const races = computed(() => event.value?.races ?? [])
/** All registrations; with one, the event cannot be deleted. */
const entries = computed(() => races.value.reduce((sum, race) => sum + race.entries, 0))
const raceDialog = useTemplateRef('raceDialog')
const deleteDialog = useTemplateRef('deleteDialog')
const addButton = useTemplateRef('addButton')
async function raceChanged(text: string, removed: boolean): Promise<void> {
  problem.value = ''
  await reload()
  message.value = text
  // The button that opened the dialog has gone with its row, and the focus with it.
  if (removed) addButton.value?.focus()
}
</script>

<template>
  <div class="top">
    <h1>{{ t('pages.prepare.title') }}</h1>
    <RouterLink v-if="races.length && can('SeeRegistrations')" :to="`/events/${event!.id}/registrations`" class="button primary">{{ t('prepare.next') }}</RouterLink>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reload">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <template v-if="event">
    <p v-if="editable" class="muted lead">{{ t('prepare.lead') }}</p>
    <p v-else class="note">{{ t(event.state === 'Closed' ? 'prepare.closed' : 'prepare.reading') }}</p>
    <p v-if="problem" role="alert">{{ t(problem) }}</p>
    <!-- Not a form: nothing waits for a button. The browser switches off everything in it at once. -->
    <fieldset :disabled="!editable">
      <legend class="hidden">{{ t('prepare.event') }}</legend>
      <div class="wide">
        <label for="event-name">{{ t('prepare.name') }}</label>
        <input id="event-name" v-model="input.name" type="text" autocomplete="off" maxlength="200" :aria-invalid="invalid === 'name'" :aria-describedby="invalid === 'name' ? 'event-name-hint' : undefined" @change="save('name')" />
        <p v-if="invalid === 'name'" id="event-name-hint" class="hint invalid">{{ t('prepare.nameMissing') }}</p>
      </div>
      <div>
        <label for="event-day">{{ t('prepare.day') }}</label>
        <input id="event-day" v-model="input.day" type="date" :aria-invalid="invalid === 'day'" :aria-describedby="invalid === 'day' ? 'event-day-hint' : undefined" @change="save('day', true)" @blur="save('day')" />
        <p v-if="invalid === 'day'" id="event-day-hint" class="hint invalid">{{ t('prepare.dayMissing') }}</p>
      </div>
      <div>
        <label for="event-location">{{ t('prepare.locationOptional') }}</label>
        <input id="event-location" v-model="input.location" type="text" autocomplete="off" maxlength="200" @change="save('location')" />
      </div>
      <div>
        <label for="event-classes">{{ t('prepare.ageClasses') }}</label>
        <select id="event-classes" v-model="input.ageClasses" @change="save('ageClasses')">
          <AgeClassOptions :choices="event.ageClassChoices" :current="event.ageClasses" />
        </select>
      </div>
    </fieldset>

    <div class="heading">
      <h2>{{ t('prepare.races') }}</h2>
      <button v-if="editable" ref="addButton" type="button" aria-haspopup="dialog" @click="raceDialog?.open()">{{ t('prepare.addRace') }}</button>
    </div>
    <p v-if="!races.length" class="muted">{{ t(editable ? 'prepare.noRaces' : 'prepare.noRacesReading') }}</p>
    <DataTable
      v-else
      :label="t('prepare.races')"
      :rows="races"
      :columns="[
        { key: 'name', label: t('prepare.name') },
        { key: 'distance', label: t('prepare.distance'), right: true },
        { key: 'start', label: t('prepare.start') },
        { key: 'scoring', label: t('prepare.scoring') },
        ...(editable ? [{ key: 'action', label: t('prepare.action') }] : []),
      ]"
    >
      <template #name="{ row }"><strong>{{ row.name }}</strong></template>
      <template #distance="{ row }">{{ row.distanceMeters === null ? '' : t('prepare.meters', { count: n(row.distanceMeters) }) }}</template>
      <template #start="{ row }">{{ row.plannedStart?.slice(0, 5) }}</template>
      <template #scoring="{ row }">
        {{ t(row.withoutScoring ? 'prepare.unscored' : 'prepare.scored') }}
        <span v-if="row.ageClasses && !row.withoutScoring" class="muted own">{{ t('prepare.ownClasses', { name: row.ageClasses.name }) }}</span>
      </template>
      <template #action="{ row }">
        <button type="button" class="quiet" aria-haspopup="dialog" :aria-label="t('prepare.changeOne', { name: row.name })" @click="raceDialog?.open(row)">{{ t('prepare.change') }}</button>
      </template>
    </DataTable>
    <RaceDialog v-if="editable" ref="raceDialog" :event="event" @changed="raceChanged" @outdated="reload" />

    <div v-if="editable" class="delete">
      <p v-if="entries" class="hint">{{ t('prepare.delete.notPossible', entries) }}</p>
      <template v-else>
        <button type="button" class="quiet" aria-haspopup="dialog" @click="deleteDialog?.open()">{{ t('prepare.delete.open') }}</button>
        <DeleteEventDialog ref="deleteDialog" :event="event" />
      </template>
    </div>
  </template>
  <StatusMessage v-model="message" />
</template>

<style scoped>
.top {
  display: flex;
  flex-wrap: wrap;
  align-items: start;
  justify-content: space-between;
  gap: 0 1rem;
}
.top .button {
  margin-bottom: 1rem;
}
.heading {
  margin: 1.25rem 0 0.5rem;
}
.heading h2 {
  margin: 0;
}
fieldset {
  display: flex;
  flex-wrap: wrap;
  gap: 0.875rem 1rem;
  margin: 0;
  padding: 0;
  border: 0;
}
fieldset > div {
  flex: 1 1 11rem;
  min-width: 0;
}
fieldset > .wide {
  flex-basis: 16rem;
}
label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
fieldset :is(input, select) {
  width: 100%;
}
/* Whoever may only read has to read it. */
fieldset :disabled {
  border-color: var(--line);
  background: var(--surface);
  color: var(--text);
  opacity: 1;
}
.own {
  display: block;
}
.delete {
  margin-top: 1.5rem;
}
.quiet {
  margin-left: -0.75rem;
}
</style>
