<script setup lang="ts">
/** Everybody who is registered for the open event. From here somebody changes, removes or types a registration. */
import { computed, ref, useTemplateRef, type ComponentPublicInstance } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import AppIcon from '../AppIcon.vue'
import DataTable from '../DataTable.vue'
import { useEditable, useEvent } from '../events'
import LastImport from '../LastImport.vue'
import RegistrationDialog from '../RegistrationDialog.vue'
import { byName, lacksAgeClass, listName, needsNumber, plain, useRegistrations, type Registration } from '../registrations'
import SearchField from '../SearchField.vue'
import { useSession } from '../session'
import RegistrationExcelDialog from '../RegistrationExcelDialog.vue'
import StartListDialog from '../StartListDialog.vue'
import StatusMessage from '../StatusMessage.vue'

const { t, n, locale } = useI18n()
const route = useRoute()
const { can } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const { registrations, failed, reload } = useRegistrations(() => event.value?.id)
const editable = useEditable(event, () => can('ManageRegistrations'))

const races = computed(() => event.value?.races ?? [])
const raceNames = computed(() => new Map(races.value.map((race) => [race.id, race.name])))
const address = computed(() => `/api/events/${event.value?.id}/registrations`)

const search = ref('')
/** The race to show; empty for all. */
const raceId = ref('')
// The overview leads here with ?only=… and so shows at once whom it means. The choice can be seen and undone.
/** Show only those without a start number. */
const numberless = ref(route.query.only === 'number')
/** Show only those without an age class. */
const classless = ref(route.query.only === 'ageClass')

/** Everybody by last name, then first name; deleted people have no name and stand at the end, by start number. */
const sorted = computed(() => [...(registrations.value ?? [])].sort(byName(locale.value)))
/** How many still need a start number. */
const withoutNumber = computed(() => sorted.value.filter(needsNumber).length)
/** The ids of those whose age class is missing. */
const withoutClass = computed(() => new Set(sorted.value.filter(lacksAgeClass(races.value)).map((r) => r.id)))
/** Whether only those without a number are shown. Once everybody has one, the choice is gone and must not hide the list. */
const filtersNumbers = computed(() => numberless.value && withoutNumber.value > 0)
/** The same for those without an age class. */
const filtersClasses = computed(() => classless.value && withoutClass.value.size > 0)
/** Whether the list is not complete. */
const filtered = computed(() => search.value !== '' || raceId.value !== '' || filtersNumbers.value || filtersClasses.value)
/** What the search looks at in one registration. */
function searchTexts(r: Registration): string[] {
  const first = r.firstName ?? ''
  const last = r.lastName ?? ''
  // Both orders of the name, because people type either.
  return [first + last, last + first, r.club ?? '', r.town ?? '', String(r.number ?? '')].map(plain)
}
/** These texts for each registration, by its id. Kept, so that they are not made again for every letter somebody types. */
const texts = computed(() => new Map(sorted.value.map((r) => [r.id, searchTexts(r)])))
/** What is left after the choices and the search. */
const shown = computed(() => {
  const wanted = plain(search.value)
  return sorted.value.filter((r) => {
    const inRace = !raceId.value || r.raceId === raceId.value
    const numberFits = !filtersNumbers.value || needsNumber(r)
    const classFits = !filtersClasses.value || withoutClass.value.has(r.id)
    return inRace && numberFits && classFits && texts.value.get(r.id)!.some((text) => text.includes(wanted))
  })
})
/** Why the list is empty. Whoever only searches has perhaps typed another name; with more choices it can be any of them. */
const nobodyText = computed(() => {
  const onlySearch = raceId.value === '' && !filtersNumbers.value && !filtersClasses.value
  return t(onlySearch ? 'registrations.nobodyFound' : 'registrations.nobodyChosen')
})
const searchField = useTemplateRef('searchField')

/** Undoes the search and every other choice. */
function showAll(): void {
  raceId.value = ''
  numberless.value = false
  classless.value = false
  // Also takes the focus, which would go away with the button.
  searchField.value?.clear()
}
/** How many there are in each race, for example "10 km 34, 5 km 12". */
const counts = computed(() => {
  const inRace = (id: string) => sorted.value.filter((r) => r.raceId === id).length
  return races.value.map((race) => `${race.name} ${n(inRace(race.id))}`).join(', ')
})

const dialog = useTemplateRef('dialog')
const startListDialog = useTemplateRef('startListDialog')
const excelDialog = useTemplateRef('excelDialog')
const addLink = useTemplateRef<ComponentPublicInstance>('addLink')
const message = ref('')
/** The name for the label of the button, which a screen reader reads out without the rest of the row. */
const nameOf = (from: Registration) => (from.lastName === null ? t('registrations.deletedPerson') : listName(from))

/** Shows the list as it is after the dialog has changed or removed a registration. */
async function changed(text: string, removed: boolean): Promise<void> {
  // The event as well: the page for preparing it says how many registrations there are.
  await Promise.all([reload(), reloadEvent()])
  message.value = text
  // The button that opened the dialog has gone with its row, and the focus with it.
  if (removed) addLink.value?.$el.focus()
}
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.registrations.title') }}</h1>
      <p v-if="registrations?.length" class="muted lead">
        {{ t('registrations.count', { races: counts, count: n(registrations.length) }, registrations.length) }}
      </p>
    </div>
    <div v-if="races.length" class="buttons">
      <button v-if="registrations?.length" type="button" class="file" aria-haspopup="dialog" @click="startListDialog?.open(raceId)">
        <AppIcon name="download" :size="18" />{{ t('startList.open') }}
      </button>
      <button v-if="registrations?.length" type="button" class="file" aria-haspopup="dialog" @click="excelDialog?.open(raceId)">
        <AppIcon name="download" :size="18" />{{ t('registrations.excel') }}
      </button>
      <template v-if="editable">
        <!-- The file is the way to begin; after that most people are added one by one. -->
        <RouterLink :to="`/events/${event!.id}/registrations/file`" class="button" :class="{ primary: registrations?.length === 0 }">
          {{ t('import.open') }}
        </RouterLink>
        <RouterLink
          ref="addLink"
          :to="`/events/${event!.id}/registrations/new`"
          class="button"
          :class="{ primary: registrations?.length && !withoutNumber }"
        >
          {{ t('pages.newRegistration.title') }}
        </RouterLink>
        <!-- The next step, as long as somebody needs it. -->
        <RouterLink v-if="withoutNumber" :to="`/events/${event!.id}/registrations/numbers`" class="button primary">
          {{ t('pages.startNumbers.title') }}
        </RouterLink>
      </template>
    </div>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <template v-if="event">
    <p v-if="!editable" class="note">{{ t(event.state === 'Closed' ? 'prepare.closed' : 'registrations.reading') }}</p>
    <template v-if="failed">
      <p role="alert">{{ t('registrations.loadFailed') }}</p>
      <button type="button" class="retry" @click="reload">{{ t('events.retry') }}</button>
    </template>
    <!-- After the list, so that both say the same and it is asked once. -->
    <LastImport v-if="editable && registrations" :event-id="event.id" :version="registrations" @undone="changed($event, true)" />
    <template v-if="!races.length">
      <p class="muted">{{ t('registrations.noRaces') }}</p>
      <RouterLink :to="`/events/${event.id}/prepare`" class="button">{{ t('registrations.toPrepare') }}</RouterLink>
    </template>
    <p v-else-if="registrations && !registrations.length" class="muted">{{ t(editable ? 'registrations.none' : 'registrations.noneReading') }}</p>
    <template v-else-if="registrations">
      <div class="filter">
        <div class="wide">
          <label for="search">{{ t('registrations.search') }}</label>
          <SearchField id="search" ref="searchField" v-model="search" />
        </div>
        <div>
          <label for="race">{{ t('registrations.race') }}</label>
          <select id="race" v-model="raceId">
            <option value="">{{ t('registrations.allRaces') }}</option>
            <option v-for="race in races" :key="race.id" :value="race.id">{{ race.name }}</option>
          </select>
        </div>
        <label v-if="withoutNumber" class="check">
          <input v-model="numberless" type="checkbox" />
          {{ t('registrations.numberless', { count: n(withoutNumber) }) }}
        </label>
        <label v-if="withoutClass.size" class="check">
          <input v-model="classless" type="checkbox" />
          {{ t('registrations.classless', { count: n(withoutClass.size) }) }}
        </label>
      </div>
      <!-- Always there, so that a screen reader reads out what the search has found. -->
      <p class="muted found" role="status">
        {{ filtered ? t('registrations.found', { count: n(shown.length), all: n(registrations.length) }) : '' }}
      </p>
      <div v-if="!shown.length" class="nobody">
        <p>{{ nobodyText }}</p>
        <button type="button" @click="showAll">{{ t('registrations.showAll') }}</button>
      </div>
      <DataTable
        v-else
        :label="t('pages.registrations.title')"
        :rows="shown"
        :columns="[
          { key: 'number', label: t('registrations.columns.number'), right: true },
          { key: 'name', label: t('prepare.name') },
          { key: 'year', label: t('registrations.columns.year') },
          { key: 'club', label: t('registrations.columns.club') },
          { key: 'ageClass', label: t('registrations.columns.ageClass') },
          { key: 'race', label: t('registrations.race') },
          ...(editable ? [{ key: 'action', label: t('prepare.action') }] : []),
        ]"
      >
        <template #number="{ row }">{{ row.number }}</template>
        <template #name="{ row }">
          <strong v-if="row.lastName !== null">{{ listName(row) }}</strong>
          <span v-else class="muted">{{ t('registrations.deletedPerson') }}</span>
        </template>
        <template #year="{ row }">{{ row.birthYear }}</template>
        <template #club="{ row }">{{ row.club ?? row.town }}</template>
        <template #ageClass="{ row }">{{ row.ageClass }}</template>
        <template #race="{ row }">{{ raceNames.get(row.raceId) }}</template>
        <!-- Of a deleted person there is nothing to change, so the registration can only be removed. -->
        <template #action="{ row }">
          <button
            type="button"
            class="quiet"
            aria-haspopup="dialog"
            :aria-label="t(row.lastName === null ? 'registrations.removeOne' : 'prepare.changeOne', { name: nameOf(row) })"
            @click="dialog?.open(row)"
          >
            {{ t(row.lastName === null ? 'prepare.remove' : 'prepare.change') }}
          </button>
        </template>
      </DataTable>
    </template>
    <RegistrationDialog
      v-if="editable"
      ref="dialog"
      :races="races"
      :registrations="registrations ?? []"
      :address="address"
      @changed="changed"
      @outdated="reload"
    />
  </template>
  <StartListDialog ref="startListDialog" :registrations="registrations ?? []" />
  <RegistrationExcelDialog ref="excelDialog" />
  <StatusMessage v-model="message" />
</template>

<style scoped>
/* In a narrow window it stands right above the first field. */
.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 1rem;
}
.file {
  display: inline-flex;
  align-items: center;
  gap: 0.375rem;
}
.filter {
  display: flex;
  flex-wrap: wrap;
  gap: 0.875rem 1rem;
}
.filter > div {
  flex: 0 1 12rem;
  min-width: 0;
}
.filter > .wide {
  flex-basis: 18rem;
}
@media (max-width: 720px) {
  .filter > div {
    flex-grow: 1;
  }
}
label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
/* On the line of the fields beside it. */
.filter .check {
  display: flex;
  align-items: center;
  align-self: flex-end;
  gap: 0.625rem;
  min-height: 44px;
  margin: 0;
}
.filter .check input {
  width: 1.25rem;
  min-height: 1.25rem;
  margin: 0;
}
.filter > div > :is(input, select) {
  width: 100%;
}
.found {
  min-height: 1.4em;
  margin: 0.5rem 0;
}
.retry {
  margin-bottom: 1rem;
}
.quiet {
  margin-left: -0.75rem;
}
</style>
