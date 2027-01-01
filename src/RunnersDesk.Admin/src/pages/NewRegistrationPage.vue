<script setup lang="ts">
/** Types registrations one after the other, for example from paper or on race day (A-31). */
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import AppIcon from '../AppIcon.vue'
import { useEditable, useEvent } from '../events'
import RegistrationForm from '../RegistrationForm.vue'
import { birthOf, emptyInput, fullName, keepTyped, keptTyped, plain, useKnownPeople, useRegistrations, type KnownPerson, type Registration } from '../registrations'
import { useSession } from '../session'

/** More would push the next fields too far away. */
const mostSuggestions = 4

const { t, locale } = useI18n()
const router = useRouter()
const { can, notice, session } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const { registrations, reload } = useRegistrations(() => event.value?.id)
const { known, reload: reloadKnown } = useKnownPeople(() => event.value?.id)
const editable = useEditable(event, () => can('ManageRegistrations'))

const races = computed(() => event.value?.races ?? [])
const raceNames = computed(() => new Map(races.value.map((race) => [race.id, race.name])))
const list = computed(() => `/events/${event.value?.id}/registrations`)
const input = ref(emptyInput())
const message = ref('')
/** Who is typing. Kept, because after locking nobody is signed in any more. */
const user = session.value?.user ?? null
/** The event, also after locking has taken it away. */
let openId: string | undefined
// Back after the computer was locked, or from another page: go on with the registration that was not finished.
watch(
  () => event.value?.id,
  (id) => {
    if (!id) return
    openId = id
    const kept = keptTyped(id, user)
    if (kept) input.value = kept
  },
  { immediate: true },
)
onBeforeUnmount(() => {
  // The race alone was not typed. It only stays chosen from one registration to the next.
  const { raceId: _, ...fields } = input.value
  const begun = Object.values(fields).some((value) => (typeof value === 'string' ? value.trim() !== '' : value))
  if (openId) keepTyped(begun ? { eventId: openId, user, input: input.value } : null)
})
watch(
  races,
  (now) => {
    // With a single race there is nothing to choose.
    if (now.length === 1) input.value.raceId ||= now[0].id
  },
  { immediate: true },
)

const focus = (id: string) => document.getElementById(id)?.focus()
// As soon as the fields are there, the cursor stands in the first one that is still empty.
watch(
  editable,
  async (now) => {
    if (!now) return
    await nextTick()
    focus(input.value.raceId ? 'registration-first' : 'registration-race')
  },
  { immediate: true, flush: 'post' },
)

/** First and last name in the form in which names are compared here. */
const nameKey = (firstName: string, lastName: string) => `${plain(firstName)} ${plain(lastName)}`
/** The name whose suggestion was taken, as `nameKey` writes it. As long as it stands in the fields, nothing is suggested. */
const takenName = ref('')

/** Tells whose first and last name begin like the typed ones; null as long as nobody is suggested. */
const fits = computed(() => {
  const { firstName, lastName } = input.value
  const first = plain(firstName)
  const last = plain(lastName)
  // Before that, half the list would match.
  if (first.length < 2 || !last) return null
  if (takenName.value === nameKey(firstName, lastName)) return null
  return (person: KnownPerson) => plain(person.firstName ?? '').startsWith(first) && plain(person.lastName ?? '').startsWith(last)
})
/** People in this event who fit, each of them once with all their races. */
const matches = computed(() => {
  if (!fits.value) return []
  const people = new Map<string, { person: Registration; raceIds: string[] }>()
  for (const r of registrations.value ?? []) {
    // Deleted people have no name.
    if (!r.firstName || !r.lastName || !fits.value(r)) continue
    // The list has a row for each race. Rows with the same name and birth are the same person.
    const key = `${r.firstName}|${r.lastName}|${r.birthYear}|${r.birthDate}`
    const known = people.get(key)
    if (known) known.raceIds.push(r.raceId)
    else people.set(key, { person: r, raceIds: [r.raceId] })
  }
  return [...people.values()]
})
/** For example "Anna Muster, 1987, SV Musterdorf"; what is unknown is left out. */
const describe = (person: KnownPerson) =>
  [`${person.firstName} ${person.lastName}`, person.birthYear, person.club ?? person.town].filter(Boolean).join(', ')
/** What the page says about the first of them. */
const suggestions = computed(() =>
  matches.value.slice(0, mostSuggestions).map(({ person, raceIds }) => ({
    person,
    text: describe(person),
    races: raceIds.map((id) => raceNames.value.get(id)).join(', '),
    inRace: raceIds.includes(input.value.raceId),
  })),
)

/** People of earlier events who fit and agreed to being suggested (A-34), as many as there is room for below those of this event. */
const earlier = computed(() => {
  if (!fits.value) return []
  const room = mostSuggestions - suggestions.value.length
  return known.value.filter(fits.value).slice(0, room)
})

/**
 * Fills the fields with somebody who is known. Race and start number stay as they are.
 * @param person The person.
 * @param agreed Whether the person is known to have agreed to being remembered.
 */
async function take(person: KnownPerson, agreed: boolean): Promise<void> {
  Object.assign(input.value, {
    firstName: person.firstName,
    lastName: person.lastName,
    birth: birthOf(person, locale.value),
    gender: person.gender ?? '',
    club: person.club ?? '',
    town: person.town ?? '',
    agreed,
  })
  takenName.value = nameKey(person.firstName!, person.lastName!)
  // The button has gone, and only race and number are left to fill in.
  await nextTick()
  focus(input.value.raceId ? 'registration-number' : 'registration-race')
}

/** Whether birth or gender is missing, without which there is no age class. Said as soon as there is a name, because then somebody is about to save. */
const withoutClass = computed(() => {
  const { firstName, lastName, birth, gender } = input.value
  const named = firstName.trim() && lastName.trim()
  return named && (!birth.trim() || !gender)
})

/**
 * Says that the registration is stored, then empties the fields for the next one or returns to the list.
 * @param button `done` for the button that returns to the list.
 */
async function saved(button: string): Promise<void> {
  const race = raceNames.value.get(input.value.raceId) ?? ''
  const text = t('registrations.added', { name: fullName(input.value), race })
  if (button === 'done') {
    input.value = emptyInput()
    // The page for preparing the event says how many registrations there are.
    void reloadEvent()
    await router.push(list.value)
    notice.value = text
    return
  }
  // The race stays, so that nobody has to choose it again for every sheet of paper.
  input.value = emptyInput(input.value.raceId)
  takenName.value = ''
  message.value = text
  await nextTick()
  focus('registration-first')
  await Promise.all([reload(), reloadKnown(), reloadEvent()])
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
    <RegistrationForm
      v-else-if="editable"
      v-model="input"
      class="form"
      :races="races"
      :registrations="registrations ?? []"
      :address="`/api${list}`"
      @saved="saved"
      @refused="reload"
    >
      <template #hints>
        <!-- Always there, so that a screen reader reads out what appears in it. -->
        <div class="whole suggestions" :class="{ empty: !suggestions.length && !earlier.length }" role="status">
          <div v-if="suggestions.length" class="known">
            <strong>{{ t('registrations.known') }}</strong>
            <div v-for="s in suggestions" :key="s.person.id" class="person">
              <span>{{ s.text }} <span class="muted">{{ t('registrations.isIn', { races: s.races }) }}</span></span>
              <button v-if="!s.inRace" type="button" :aria-label="t('registrations.takeOne', { name: s.text })" @click="take(s.person, false)">
                {{ t('registrations.take') }}
              </button>
            </div>
          </div>
          <div v-if="earlier.length" class="known">
            <strong>{{ t('registrations.knownEarlier') }}</strong>
            <div v-for="person in earlier" :key="person.id" class="person">
              <span>{{ describe(person) }}</span>
              <button type="button" :aria-label="t('registrations.takeOne', { name: describe(person) })" @click="take(person, true)">
                {{ t('registrations.take') }}
              </button>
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
.suggestions {
  display: grid;
  gap: 0.5rem;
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
