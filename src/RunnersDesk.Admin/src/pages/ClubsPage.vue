<script setup lang="ts">
/** All clubs the runners start for. Here different spellings of the same one are joined (A-09). */
import { computed, nextTick, onMounted, onUnmounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { clubFits, loadClubs, type RunnersClub, type RunnersClubs } from '../clubs'
import DataTable from '../DataTable.vue'
import MergeClubsDialog from '../MergeClubsDialog.vue'
import RenameClubDialog from '../RenameClubDialog.vue'
import SearchField from '../SearchField.vue'
import { send } from '../session'
import StatusMessage from '../StatusMessage.vue'

/** How many suggestions are shown at first, so that the list stays in sight after reading a large file. */
const fewSuggestions = 3

const { t, n, locale } = useI18n()

/** Null until the server has answered. */
const all = ref<RunnersClubs | null>(null)
const loadFailed = ref(false)
/** Set on unmount so a late answer changes nothing. */
let disposed = false
onUnmounted(() => (disposed = true))

/** Loads the clubs. */
async function load(): Promise<void> {
  loadFailed.value = false
  try {
    const loaded = await loadClubs()
    if (disposed) return
    all.value = loaded
  } catch {
    if (!disposed) loadFailed.value = true
  }
}
onMounted(load)

const search = ref('')
const searchField = useTemplateRef('searchField')
const sorted = computed(() => {
  const collator = new Intl.Collator(locale.value, { numeric: true })
  return [...(all.value?.teams ?? [])].sort((a, b) => collator.compare(a.name, b.name))
})
const shown = computed(() => sorted.value.filter((club) => clubFits(club, search.value)))

/** The ids of the ticked clubs. They stay ticked while somebody searches for the next one. Ids of clubs that are gone do no harm. */
const chosen = ref(new Set<string>())
const chosenClubs = computed(() => sorted.value.filter((club) => chosen.value.has(club.id)))
/** Ticks a club or takes that back. */
function toggle(id: string): void {
  if (!chosen.value.delete(id)) chosen.value.add(id)
}

/** The suggestions with the clubs instead of their ids. */
const suggestions = computed(() => {
  const byId = new Map(all.value?.teams.map((club) => [club.id, club]))
  return (all.value?.similar ?? []).map((ids) => {
    const clubs = ids.map((id) => byId.get(id)!)
    return { key: ids.join(), clubs, names: clubs.map((club) => club.name).join(', ') }
  })
})
const showsAll = ref(false)
const shownSuggestions = computed(() => (showsAll.value ? suggestions.value : suggestions.value.slice(0, fewSuggestions)))

const heading = useTemplateRef('heading')
const mergeDialog = useTemplateRef('mergeDialog')
const renameDialog = useTemplateRef('renameDialog')
const message = ref('')
/** Key of the text for what went wrong. */
const problem = ref('')
const busy = ref(false)

/** Shows the new state after a change. */
async function refresh(): Promise<void> {
  await load()
  await nextTick()
  // The button that was pressed is often gone now. Without a new place, the keyboard would begin at the top of the window again.
  if (!document.activeElement || document.activeElement === document.body) heading.value?.focus()
}

/** Says that something has worked. */
async function done(text: string): Promise<void> {
  problem.value = ''
  message.value = text
  await refresh()
}

/** Somebody has changed the clubs on another computer. */
async function outdated(): Promise<void> {
  message.value = ''
  problem.value = 'clubs.outdated'
  await refresh()
}

/** Shows all suggestions. The button for that goes away, so the first new one gets the focus. */
async function showAllSuggestions(): Promise<void> {
  showsAll.value = true
  await nextTick()
  document.querySelectorAll<HTMLElement>('.suggestion button')[2 * fewSuggestions]?.focus()
}

/** Notes that the clubs of a suggestion are not the same. */
async function keepApart(clubs: readonly RunnersClub[]): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  try {
    const response = await send('POST', '/api/teams/different', { teams: clubs.map((club) => club.id) })
    if (response.ok) await done(t('clubs.apart.done'))
    else if (response.status === 404) await outdated()
    else throw new Error(`HTTP ${response.status}`)
  } catch {
    problem.value = 'clubs.failed'
  }
  busy.value = false
}
</script>

<template>
  <div class="heading">
    <div>
      <h1 ref="heading" tabindex="-1">{{ t('pages.clubs.title') }}</h1>
      <p class="muted lead">{{ t('clubs.lead') }}</p>
    </div>
    <RouterLink to="/runners" class="button back">{{ t('runners.toList') }}</RouterLink>
  </div>
  <p v-if="problem" role="alert">{{ t(problem) }}</p>
  <template v-if="loadFailed">
    <p role="alert">{{ t('clubs.loadFailed') }}</p>
    <button type="button" @click="load">{{ t('events.retry') }}</button>
  </template>
  <p v-else-if="all && !all.teams.length" class="muted">{{ t('clubs.none') }}</p>
  <template v-else-if="all">
    <div v-for="suggestion in shownSuggestions" :key="suggestion.key" class="note suggestion">
      <p>
        <strong>{{ t('clubs.similar') }}</strong>
        {{ suggestion.names }}
      </p>
      <!-- The visible text comes first in the label, so that it also works for people who speak to the computer. -->
      <button
        type="button"
        aria-haspopup="dialog"
        :aria-label="`${t('clubs.merge.confirm')}: ${suggestion.names}`"
        @click="mergeDialog?.open(suggestion.clubs)"
      >
        {{ t('clubs.merge.confirm') }}
      </button>
      <button type="button" :disabled="busy" :aria-label="`${t('clubs.apart.open')}: ${suggestion.names}`" @click="keepApart(suggestion.clubs)">
        {{ t('clubs.apart.open') }}
      </button>
    </div>
    <p v-if="shownSuggestions.length < suggestions.length">
      <button type="button" @click="showAllSuggestions">{{ t('clubs.allSimilar', { count: n(suggestions.length) }) }}</button>
    </p>

    <div class="filter">
      <div class="search">
        <label for="search">{{ t('registrations.search') }}</label>
        <SearchField id="search" ref="searchField" v-model="search" />
      </div>
      <button v-if="chosenClubs.length > 1" type="button" class="primary" aria-haspopup="dialog" @click="mergeDialog?.open(chosenClubs)">
        {{ t('clubs.merge.open', { count: n(chosenClubs.length) }) }}
      </button>
    </div>
    <!-- Always there, so that a screen reader reads out what the search has found and what is missing. -->
    <p class="muted found" role="status">
      <template v-if="search">{{ t('registrations.found', { count: n(shown.length), all: n(all.teams.length) }) }}</template>
      {{ chosenClubs.length === 1 ? t('clubs.another', { name: chosenClubs[0]!.name }) : '' }}
    </p>
    <template v-if="!shown.length">
      <p>{{ t('clubs.nothing') }}</p>
      <button type="button" @click="searchField?.clear()">{{ t('clubs.showAll') }}</button>
    </template>
    <DataTable
      v-else
      :label="t('pages.clubs.title')"
      :rows="shown"
      :columns="[
        { key: 'choice', label: t('clubs.columns.choice') },
        { key: 'name', label: t('registrations.columns.club') },
        { key: 'runners', label: t('clubs.columns.runners'), right: true },
        { key: 'spellings', label: t('clubs.columns.spellings') },
        { key: 'action', label: t('clubs.columns.action') },
      ]"
    >
      <template #choice="{ row }">
        <label class="choice">
          <input type="checkbox" :checked="chosen.has(row.id)" @change="toggle(row.id)" />
          <span class="hidden">{{ t('clubs.choose', { name: row.name }) }}</span>
        </label>
      </template>
      <template #name="{ row }"><strong>{{ row.name }}</strong></template>
      <template #runners="{ row }">{{ n(row.runners) }}</template>
      <template #spellings="{ row }">{{ row.spellings.join(', ') }}</template>
      <template #action="{ row }">
        <button type="button" aria-haspopup="dialog" :aria-label="`${t('clubs.rename.open')}: ${row.name}`" @click="renameDialog?.open(row)">
          {{ t('clubs.rename.open') }}
        </button>
      </template>
    </DataTable>
  </template>
  <MergeClubsDialog ref="mergeDialog" @merged="done(t('clubs.merge.done', { name: $event }))" @outdated="outdated" />
  <RenameClubDialog ref="renameDialog" @renamed="done(t('clubs.rename.done', { name: $event }))" @outdated="outdated" />
  <StatusMessage v-model="message" />
</template>

<style scoped>
.back {
  margin-bottom: 1rem;
}
.suggestion {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 1rem;
}
.suggestion p {
  flex: 1 1 18rem;
  min-width: 0;
  margin: 0;
  overflow-wrap: anywhere;
}
.filter {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  gap: 0.875rem 1rem;
}
.search {
  flex: 0 1 24rem;
  min-width: 0;
}
.search label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
.search input {
  width: 100%;
}
.found {
  min-height: 1.4em;
  margin: 0.5rem 0;
}
/* As large as a button, because a tick is easily missed on a tablet. */
.choice {
  position: relative;
  display: inline-flex;
  align-items: center;
  min-width: 44px;
  min-height: 44px;
}
.choice input {
  width: 1.375rem;
  min-height: 1.375rem;
  margin: 0;
}
</style>
