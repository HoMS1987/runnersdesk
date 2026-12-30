<script setup lang="ts">
/** Types registrations one after the other, for example from paper or on race day (A-31). */
import { computed, nextTick, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import AppIcon from '../AppIcon.vue'
import { useEditable, useEvent } from '../events'
import RegistrationForm from '../RegistrationForm.vue'
import { birthOf, emptyInput, fullName, plain, useRegistrations, type Registration } from '../registrations'
import { useSession } from '../session'

/** More would push the next fields too far away. */
const mostSuggestions = 4

const { t, locale } = useI18n()
const router = useRouter()
const { can, notice } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const { registrations, reload } = useRegistrations(() => event.value?.id)
const editable = useEditable(event, () => can('ManageRegistrations'))

const races = computed(() => event.value?.races ?? [])
const raceNames = computed(() => new Map(races.value.map((race) => [race.id, race.name])))
const list = computed(() => `/events/${event.value?.id}/registrations`)
const input = ref(emptyInput())
const message = ref('')
watch(
  races,
  // With a single race there is nothing to choose.
  (now) => {
    if (now.length === 1) input.value.raceId ||= now[0].id
  },
  { immediate: true },
)

const focus = (id: string) => document.getElementById(id)?.focus()
watch(
  editable,
  async (now) => {
    if (!now) return
    await nextTick()
    focus(input.value.raceId ? 'registration-first' : 'registration-race')
  },
  { immediate: true, flush: 'post' },
)

/** The first name whose suggestion was taken, together with the last one; none are shown for it any more. */
const taken = ref('')
/**
 * People in this event whose name begins like the typed one, each with their races. People of other events are not suggested, because that
 * needs their consent (A-34).
 */
const suggestions = computed(() => {
  const first = plain(input.value.firstName)
  const last = plain(input.value.lastName)
  if (first.length < 2 || !last || taken.value === `${first} ${last}`) return []
  const people = new Map<string, { person: Registration; races: string[] }>()
  for (const r of registrations.value ?? []) {
    if (!r.firstName || !r.lastName || !plain(r.firstName).startsWith(first) || !plain(r.lastName).startsWith(last)) continue
    const key = `${r.firstName}|${r.lastName}|${r.birthYear}|${r.birthDate}`
    if (!people.has(key)) people.set(key, { person: r, races: [] })
    people.get(key)!.races.push(r.raceId)
  }
  return [...people.values()].slice(0, mostSuggestions).map(({ person, races: entered }) => ({
    person,
    text: [fullName(person), person.birthYear, person.club ?? person.town].filter(Boolean).join(', '),
    races: entered.map((id) => raceNames.value.get(id)).join(', '),
    inRace: entered.includes(input.value.raceId),
  }))
})

async function take(person: Registration): Promise<void> {
  Object.assign(input.value, {
    firstName: person.firstName, lastName: person.lastName, birth: birthOf(person, locale.value), gender: person.gender ?? '', club: person.club ?? '', town: person.town ?? '',
  })
  taken.value = `${plain(person.firstName!)} ${plain(person.lastName!)}`
  // The button has gone, and only race and number are left to fill in.
  await nextTick()
  focus(input.value.raceId ? 'registration-number' : 'registration-race')
}

/** Without both there is no age class. Said as soon as there is a name, because then somebody is about to save. */
const withoutClass = computed(() => input.value.firstName.trim() && input.value.lastName.trim() && !(input.value.birth.trim() && input.value.gender))

async function saved(button: string): Promise<void> {
  const text = t('registrations.added', { name: fullName(input.value), race: raceNames.value.get(input.value.raceId) ?? '' })
  if (button === 'done') {
    notice.value = text
    // The page for preparing the event says how many registrations there are.
    void reloadEvent()
    await router.push(list.value)
    return
  }
  input.value = emptyInput(input.value.raceId)
  taken.value = ''
  message.value = text
  await nextTick()
  focus('registration-first')
  await Promise.all([reload(), reloadEvent()])
}
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.newRegistration.title') }}</h1>
      <p v-if="editable && races.length" class="muted lead">{{ t('registrations.lead') }}</p>
    </div>
    <RouterLink v-if="event" :to="list" class="button">{{ t('registrations.toList') }}</RouterLink>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <!-- Above the fields and not at the bottom of the window, where it would cover the buttons all the time. -->
  <div role="status"><p v-if="message" class="stored"><AppIcon name="done" :size="18" />{{ message }}</p></div>
  <template v-if="event">
    <p v-if="event.state === 'Closed'" class="note">{{ t('prepare.closed') }}</p>
    <template v-else-if="!races.length">
      <p class="muted">{{ t('registrations.noRaces') }}</p>
      <RouterLink :to="`/events/${event.id}/prepare`" class="button">{{ t('registrations.toPrepare') }}</RouterLink>
    </template>
    <RegistrationForm v-else-if="editable" v-model="input" class="form" :races="races" :registrations="registrations ?? []" :address="`/api${list}`" @saved="saved" @refused="reload">
      <template #hints>
        <!-- Always there, so that a screen reader reads out what appears in it. -->
        <div class="whole" :class="{ empty: !suggestions.length }" role="status">
          <div v-if="suggestions.length" class="known">
            <strong>{{ t('registrations.known') }}</strong>
            <div v-for="s in suggestions" :key="s.person.id" class="person">
              <span>{{ s.text }} <span class="muted">{{ t('registrations.isIn', { races: s.races }) }}</span></span>
              <button v-if="!s.inRace" type="button" :aria-label="t('registrations.takeOne', { name: s.text })" @click="take(s.person)">{{ t('registrations.take') }}</button>
            </div>
          </div>
        </div>
      </template>
      <template #actions="{ busy, save }">
        <button type="submit" class="primary" :disabled="busy">{{ t('registrations.saveNext') }}</button>
        <button type="button" :disabled="busy" @click="save('done')">{{ t('registrations.saveDone') }}</button>
        <span v-if="withoutClass" class="muted">{{ t('registrations.withoutClass') }}</span>
      </template>
    </RegistrationForm>
  </template>
</template>

<style scoped>
/* In a narrow window it stands right above the first field. */
.heading > .button {
  margin-bottom: 1rem;
}
.form {
  /* Room for two fields in a row but not for three; otherwise they would move when a suggestion appears. */
  max-width: 42rem;
}
.stored {
  display: flex;
  gap: 0.5rem;
  box-sizing: border-box;
  max-width: 42rem;
  margin: 0 0 1rem;
  padding: 0.625rem 0.875rem;
  border-radius: 8px;
  background: var(--surface);
  overflow-wrap: anywhere;
}
/* Takes no room between the fields as long as there is nothing in it. */
.empty {
  position: absolute;
}
.known {
  padding: 0.625rem 0.875rem;
  border-radius: 8px;
  background: var(--surface);
}
.person {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0.25rem 1rem;
  min-height: 44px;
  overflow-wrap: anywhere;
}
</style>
