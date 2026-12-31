<script setup lang="ts">
/** Gives start numbers to everybody without one, race by race in the order of the names (A-15). Numbers that are there never change. */
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import DataTable from '../DataTable.vue'
import { useEditable, useEvent } from '../events'
import { isNumberOrEmpty, listName, refusalOf, useRegistrations } from '../registrations'
import { send, useSession } from '../session'
import { fits, overlaps, planRace, suggestFirst, takenNumbers, waitingIn, type RacePlan } from '../startNumbers'

const { t, n, locale } = useI18n()
const router = useRouter()
const { can, notice } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const { registrations, failed, reload } = useRegistrations(() => event.value?.id)
const editable = useEditable(event, () => can('ManageRegistrations'))
/** Address of the list of registrations. */
const list = computed(() => `/events/${event.value?.id}/registrations`)

/**
 * Whether the runners have numbers elsewhere already; null until somebody has answered. Nothing is chosen for them, because new numbers beside
 * the known ones would lead the times to the wrong people.
 */
const known = ref<boolean | null>(null)
/** Who needs a number, race by race. */
const waiting = computed(() => {
  if (!event.value || !registrations.value) return []
  return waitingIn(event.value.races, registrations.value, locale.value)
})
/** How many need one. */
const missingCount = computed(() => waiting.value.reduce((sum, { entries }) => sum + entries.length, 0))
/** What the fields say, by the id of the race. An empty one means that this race gets no numbers. */
const firsts = ref<Record<string, string>>({})
watch(
  registrations,
  (loaded) => {
    if (!loaded) return
    for (const [id, first] of suggestFirst(waiting.value, loaded)) {
      // Only if there is nothing yet: what somebody has typed stays when the list is loaded again.
      firsts.value[id] ??= String(first)
    }
  },
  { immediate: true },
)

/** The table: one row for each race, with the numbers that follow from its field. */
const rows = computed(() => {
  const taken = takenNumbers(registrations.value ?? [])
  return waiting.value.map((one) => {
    const text = (firsts.value[one.race.id] ?? '').trim()
    const plan = text && isNumberOrEmpty(text) ? planRace(one, Number(text), taken) : null
    return {
      id: one.race.id,
      name: one.race.name,
      count: one.entries.length,
      /** Null without a usable first number. */
      plan,
      /** Something is typed, but it is no number, or the numbers from there on get too large. */
      invalid: text !== '' && !(plan && fits(plan)),
    }
  })
})
/** The numbers of a race as text, for example "101 bis 134"; a single one stands alone. */
function rangeOf({ numbers }: RacePlan): string {
  const from = numbers[0]!
  const to = numbers.at(-1)!
  return from === to ? String(from) : t('startNumbers.range', { from, to })
}
/** What is given out. Races with an empty or wrong field are missing. */
const plans = computed(() => rows.value.flatMap(({ plan, invalid }) => (plan && !invalid ? plan : [])))
/** The races that would share a number. */
const clashes = computed(() => overlaps(plans.value))
/** How many get a number. */
const count = computed(() => plans.value.reduce((sum, { numbers }) => sum + numbers.length, 0))
/** Whether the numbers can be given out as they are. */
const ready = computed(() => {
  const allValid = !rows.value.some((row) => row.invalid)
  return count.value > 0 && allValid && clashes.value.length === 0
})
/** The first and the last of each race, to compare with bibs that are printed. */
const examples = computed(() =>
  plans.value.flatMap(({ race, entries, numbers }) => {
    const ends = entries.length > 1 ? [0, entries.length - 1] : [0]
    return ends.map((index) => {
      const entry = entries[index]!
      return { id: entry.id, number: numbers[index]!, name: listName(entry), race: race.name }
    })
  }),
)

/** Key of the text for what went wrong. */
const problem = ref('')
const busy = ref(false)
/** Gives out the numbers that are shown and returns to the overview, which says what comes next. */
async function give(): Promise<void> {
  if (busy.value || !ready.value) return
  busy.value = true
  problem.value = ''
  try {
    const numbers = plans.value.flatMap((plan) =>
      plan.entries.map((entry, index) => ({ entryId: entry.id, number: plan.numbers[index]! })),
    )
    const response = await send('POST', `/api/events/${event.value!.id}/start-numbers`, numbers)
    const refusal = await refusalOf(response)
    if (!refusal) {
      notice.value = t('startNumbers.done', { count: n(numbers.length) }, numbers.length)
      await router.push(`/events/${event.value!.id}`)
      return
    }
    problem.value = refusal === 'Closed' || refusal === 'Unknown' ? 'startNumbers.closed' : 'startNumbers.changed'
    // The page shows the new state, and the next try works.
    await Promise.all([reload(), reloadEvent()])
  } catch {
    problem.value = 'startNumbers.failed'
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.startNumbers.title') }}</h1>
      <p v-if="editable && missingCount" class="muted lead">
        {{ t('startNumbers.missing', { count: n(missingCount) }, missingCount) }}
      </p>
    </div>
    <div v-if="event" class="buttons">
      <RouterLink :to="list" class="button">{{ t(editable && missingCount ? 'frame.cancel' : 'registrations.toList') }}</RouterLink>
      <button
        v-if="editable && known === false && missingCount"
        type="button"
        class="primary"
        :disabled="busy || !ready"
        @click="give"
      >
        {{ t('startNumbers.give', { count: n(count) }, count) }}
      </button>
    </div>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <p v-if="problem" role="alert">{{ t(problem) }}</p>
  <template v-if="failed">
    <p role="alert">{{ t('registrations.loadFailed') }}</p>
    <button type="button" @click="reload">{{ t('events.retry') }}</button>
  </template>
  <p v-if="event?.state === 'Closed'" class="note">{{ t('prepare.closed') }}</p>
  <template v-else-if="editable && registrations">
    <p v-if="!missingCount">{{ t(registrations.length ? 'startNumbers.none' : 'startNumbers.nobody') }}</p>
    <template v-else>
      <fieldset>
        <legend>{{ t('startNumbers.question') }}</legend>
        <label><input v-model="known" type="radio" name="known" :value="true" />{{ t('startNumbers.yes') }}</label>
        <label><input v-model="known" type="radio" name="known" :value="false" />{{ t('startNumbers.no') }}</label>
      </fieldset>
      <div v-if="known" class="note fixed">
        <p><strong>{{ t('startNumbers.keep') }}</strong> {{ t('startNumbers.keepHint') }}</p>
        <RouterLink :to="`${list}/file`" class="button primary">{{ t('startNumbers.toFile') }}</RouterLink>
      </div>
      <template v-else-if="known === false">
        <p>{{ t('startNumbers.how') }}</p>
        <DataTable
          :label="t('startNumbers.races')"
          :rows="rows"
          :columns="[
            { key: 'name', label: t('registrations.race') },
            { key: 'count', label: t('startNumbers.without'), right: true },
            { key: 'first', label: t('startNumbers.first') },
            { key: 'range', label: t('startNumbers.numbers') },
          ]"
        >
          <template #name="{ row }"><strong>{{ row.name }}</strong></template>
          <template #count="{ row }">{{ n(row.count) }}</template>
          <template #first="{ row }">
            <input
              v-model="firsts[row.id]"
              inputmode="numeric"
              autocomplete="off"
              :aria-label="t('startNumbers.firstOf', { race: row.name })"
              :aria-invalid="row.invalid"
              :aria-describedby="`range-${row.id}`"
            />
          </template>
          <template #range="{ row }">
            <span :id="`range-${row.id}`" :class="{ invalid: row.invalid }">
              <template v-if="row.invalid">{{ t('startNumbers.invalid') }}</template>
              <template v-else-if="!row.plan">{{ t('startNumbers.empty') }}</template>
              <template v-else>
                {{ rangeOf(row.plan) }}
                <span v-if="row.plan.skipped" class="muted">
                  {{ t('startNumbers.skipped', { count: n(row.plan.skipped) }, row.plan.skipped) }}
                </span>
              </template>
            </span>
          </template>
        </DataTable>
        <!-- Always there, so that a screen reader reads out what appears in it. -->
        <div role="status">
          <p v-for="[one, other] in clashes" :key="one.id + other.id" class="note">
            {{ t('startNumbers.clash', { one: one.name, other: other.name }) }}
          </p>
        </div>
        <template v-if="ready">
          <h2>{{ t('startNumbers.examples') }}</h2>
          <DataTable
            :label="t('startNumbers.examples')"
            :rows="examples"
            :columns="[
              { key: 'number', label: t('registrations.columns.number'), right: true },
              { key: 'name', label: t('prepare.name') },
              { key: 'race', label: t('registrations.race') },
            ]"
          >
            <template #number="{ row }"><strong>{{ row.number }}</strong></template>
            <template #name="{ row }">{{ row.name }}</template>
            <template #race="{ row }">{{ row.race }}</template>
          </DataTable>
        </template>
      </template>
    </template>
  </template>
</template>

<style scoped>
.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 1rem;
}
fieldset {
  min-width: 0;
  margin: 0 0 1rem;
  padding: 0;
  border: 0;
}
legend {
  padding: 0;
  font-weight: 650;
}
fieldset label {
  display: flex;
  gap: 0.625rem;
  align-items: center;
  min-height: 44px;
}
fieldset input {
  width: 1.25rem;
  min-height: 1.25rem;
  margin: 0;
}
.fixed p {
  margin-top: 0;
}
td input {
  width: 8rem;
  max-width: 100%;
  margin: 3px 0;
}
</style>
