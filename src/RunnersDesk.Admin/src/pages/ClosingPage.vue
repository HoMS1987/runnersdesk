<script setup lang="ts">
/** Closes the event, so that its results stay as they are, and opens it again (docs/specs/2026-12-30-seiten-testlauf-design.md). */
import { computed, onUnmounted, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useWhen } from '../backups'
import { taskWith } from '../eventOverview'
import { refusedBecause, useEvent } from '../events'
import { runMark } from '../mark'
import type { Cases } from '../openCases'
import { lacksAgeClass, useRegistrations } from '../registrations'
import { send, useSession } from '../session'
import { timeText } from '../timeFile'

const { t, n, locale } = useI18n()
const { can, notice } = useSession()
const { when } = useWhen()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const { registrations } = useRegistrations(() => event.value?.id)
const heading = useTemplateRef('heading')
const closeDialog = useTemplateRef('closeDialog')
const reopenDialog = useTemplateRef('reopenDialog')

const isClosed = computed(() => event.value?.state === 'Closed')
/** What the club can decide; null before the first answer. Without it nobody could say what stays open. */
const cases = ref<Cases | null>(null)
const failed = ref(false)
/** Counts loads so a slow, older answer cannot overwrite a newer one. */
let generation = 0
/** Loads what there is to decide. */
async function load(): Promise<void> {
  const mine = ++generation
  const id = event.value?.id
  if (!id) return
  try {
    const response = await fetch(`/api/events/${id}/cases`)
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const body = (await response.json()) as Cases
    if (mine !== generation) return
    cases.value = body
    failed.value = false
  } catch {
    if (mine === generation) failed.value = true
  }
}
watch(
  () => event.value?.id,
  () => {
    cases.value = null
    void load()
  },
  { immediate: true },
)
onUnmounted(() => generation++)

/** How many cases are open, counted as the server does: several people with the same time are one. */
const openCount = computed(() => [...(cases.value?.cases ?? []), ...(cases.value?.sameTimes ?? [])].filter((one) => one.isOpen).length)
/** The open cases in a few lines, race by race. */
const lines = computed(() => {
  const found: string[] = []
  for (const { id, name } of event.value?.races ?? []) {
    const open = cases.value?.cases.filter((one) => one.raceId === id && one.isOpen) ?? []
    const withoutTime = open.filter((one) => one.timeMs === null).length
    // The others have a time although they did not start.
    const contradicting = open.length - withoutTime
    if (withoutTime > 0) found.push(t('closing.withoutTime', { race: name, count: n(withoutTime) }, withoutTime))
    if (contradicting > 0) found.push(t('closing.contradicting', { race: name, count: n(contradicting) }, contradicting))
    for (const group of cases.value?.sameTimes ?? []) {
      if (group.raceId !== id || !group.isOpen) continue
      found.push(t('closing.sameTime', { race: name, count: n(group.runners.length), time: timeText(group.timeMs, locale.value) }))
    }
  }
  return found
})
/** How many have a time but no age class, and so no place in some lists. After closing nobody can add what is missing. */
const withoutClass = computed(() => {
  const lacks = lacksAgeClass(event.value?.races ?? [])
  return registrations.value?.filter((r) => r.hasTime && r.status === 'Regular' && lacks(r)).length ?? 0
})
/** Nobody has a time yet, so there is hardly anything to close. */
const withoutTimes = computed(() => registrations.value !== null && !registrations.value.some((r) => r.hasTime))

/** Key of the text for what went wrong; shown in the open dialog. */
const problem = ref('')
const busy = ref(false)
/** Asks before anything happens. */
function ask(dialog: HTMLDialogElement | null): void {
  problem.value = ''
  dialog?.showModal()
}

/** Sends the answer to one of the questions. Closes its dialog if the event is as wanted now. */
async function change(action: 'close' | 'reopen', body: object): Promise<void> {
  if (!event.value) return
  const { id, name } = event.value
  busy.value = true
  problem.value = ''
  try {
    const response = await send('POST', `/api/events/${id}/${action}`, body)
    if (await refusedBecause(response)) {
      // The dialog then shows the new number, and somebody confirms that one.
      problem.value = 'closing.changedMeanwhile'
      await load()
    } else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      notice.value = t(action === 'close' ? 'closing.closed' : 'closing.reopened', { name })
      if (action === 'close') runMark()
      for (const dialog of [closeDialog.value, reopenDialog.value]) dialog?.close()
      // The button is gone after this, so the focus needs another place.
      heading.value?.focus()
      await Promise.all([reloadEvent(), load()])
    }
  } catch {
    problem.value = 'closing.failed'
  }
  busy.value = false
}
</script>

<template>
  <div class="heading">
    <div>
      <h1 ref="heading" tabindex="-1">{{ t('pages.closing.title') }}</h1>
      <p v-if="isClosed && event?.closedAt" class="muted lead">{{ t('closing.closedAt', { when: when(event.closedAt) }) }}</p>
      <p v-else-if="event && !isClosed" class="muted lead">{{ t('closing.lead') }}</p>
    </div>
    <button v-if="event && !isClosed && cases" type="button" class="primary" @click="ask(closeDialog)">{{ t('closing.close') }}</button>
    <RouterLink v-if="isClosed" :to="`/events/${event!.id}/results`" class="button primary">{{ t('eventOverview.next.results.action') }}</RouterLink>
  </div>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <template v-if="event && isClosed">
    <p>{{ t('closing.stillPossible') }}</p>
    <section class="reopen" aria-labelledby="reopen-title">
      <div>
        <h2 id="reopen-title">{{ t('closing.mistake') }}</h2>
        <p>{{ t('closing.mistakeHint') }}</p>
      </div>
      <button v-if="can('ManageEvents')" type="button" @click="ask(reopenDialog)">{{ t('closing.reopen') }}</button>
      <!-- Whoever may not do it learns who does. -->
      <strong v-else>{{ t('eventOverview.next.doneBy', { task: t(`tasks.${taskWith.ManageEvents}`) }) }}</strong>
    </section>
  </template>
  <template v-else-if="event">
    <p>{{ t('closing.effect') }}</p>
    <template v-if="failed">
      <p role="alert">{{ t('openCases.loadFailed') }}</p>
      <button type="button" @click="load">{{ t('events.retry') }}</button>
    </template>
    <p v-if="withoutTimes" class="note">{{ t('closing.withoutTimes') }}</p>
    <p v-if="withoutClass" class="note">
      {{ t('results.withoutClass', { count: n(withoutClass) }, withoutClass) }}
      <RouterLink :to="`/events/${event.id}/registrations?only=ageClass`">{{ t('results.showThem') }}</RouterLink>
    </p>
    <template v-if="lines.length">
      <h2>{{ t('eventOverview.open') }}</h2>
      <ul>
        <li v-for="line in lines" :key="line">{{ line }}</li>
      </ul>
      <RouterLink :to="`/events/${event.id}/times/open`" class="button">{{ t('pages.openCases.title') }}</RouterLink>
    </template>
    <p v-else-if="cases && !withoutTimes">{{ t('openCases.allDone') }}</p>
  </template>

  <dialog ref="closeDialog" aria-labelledby="close-title">
    <h2 id="close-title">{{ t('closing.question', { name: event?.name }) }}</h2>
    <p v-if="problem" role="alert">{{ t(problem) }}</p>
    <p v-if="openCount" class="note">{{ t('closing.stillOpen', { count: n(openCount) }, openCount) }}</p>
    <p v-if="withoutClass" class="note">{{ t('results.withoutClass', { count: n(withoutClass) }, withoutClass) }}</p>
    <p>{{ t('closing.fixed') }}</p>
    <ul>
      <li v-for="what in ['times', 'registrations', 'people', 'event']" :key="what">{{ t(`closing.fixedParts.${what}`) }}</li>
    </ul>
    <p>{{ t('closing.canReopen') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" :disabled="busy" @click="change('close', { openCases: openCount })">
        {{ t(openCount ? 'closing.confirmAnyway' : 'closing.confirm') }}
      </button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="closeDialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
  <dialog ref="reopenDialog" aria-labelledby="reopen-question">
    <h2 id="reopen-question">{{ t('closing.reopenQuestion', { name: event?.name }) }}</h2>
    <p v-if="problem" role="alert">{{ t(problem) }}</p>
    <p>{{ t('closing.reopenEffect') }}</p>
    <div class="form-actions">
      <button type="button" class="primary" :disabled="busy" @click="change('reopen', {})">{{ t('closing.reopen') }}</button>
      <button type="button" autofocus @click="reopenDialog?.close()">{{ t('frame.cancel') }}</button>
    </div>
  </dialog>
</template>

<style scoped>
/* Only the script gives it the focus. */
h1:focus {
  outline: none;
}
.reopen {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem 1.5rem;
  margin-top: 1.5rem;
  padding: 1rem;
  border-radius: 8px;
  background: var(--surface);
}
.reopen > div {
  flex: 1 1 18rem;
}
.reopen h2 {
  margin: 0;
  font-size: 1rem;
}
.reopen p {
  margin: 0.25rem 0 0;
}
li {
  margin: 0.25rem 0;
}
</style>
