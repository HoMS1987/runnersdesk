<script setup lang="ts">
/** Where the open event stands: the next step with the way there, all steps in order, and what is still open. */
import { computed, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { nextStep, stages, taskWith, type Stage } from '../eventOverview'
import { dateOf, useEvent } from '../events'
import LastTimes from '../LastTimes.vue'
import LeftOutDialog from '../LeftOutDialog.vue'
import LeftOutRows from '../LeftOutRows.vue'
import PracticeTimes from '../PracticeTimes.vue'
import { keptLeftOut } from '../registrationFile'
import { isOpenCase, lacksAgeClass, lacksTime, needsNumber, useRegistrations } from '../registrations'
import { useSession } from '../session'
import { keepLeftOutTimes, keptLeftOutTimes } from '../timeFile'
import TimeProblems from '../TimeProblems.vue'

const { t, n, d } = useI18n()
const { can, notice, session } = useSession()
const { event, problem: missing, reload: reloadEvent } = useEvent()
const { registrations, failed, reload } = useRegistrations(() => event.value?.id)
/** What was left out of the last file. Only those who may take over files can do something about it. */
const leftOut = computed(() => {
  if (!event.value || event.value.state === 'Closed' || !can('ManageRegistrations')) return null
  return keptLeftOut(event.value.id, session.value?.user ?? null)
})
/** Id of the file with times that was undone here last. */
const undoneFile = ref('')
/** The same for the last file with times. */
const leftOutTimes = computed(() => {
  if (!event.value || event.value.state === 'Closed' || !can('ManageTimes')) return null
  const kept = keptLeftOutTimes(event.value.id, session.value?.user ?? null)
  return kept?.fileId === undoneFile.value ? null : kept
})
/** How many that are. A start number with several times counts once. */
const leftOutTimesCount = computed(() => {
  if (!leftOutTimes.value) return 0
  const { rows, moreRows, several } = leftOutTimes.value
  return rows.length + moreRows + several.length
})
const heading = useTemplateRef('heading')
/** Says that the times of a file are gone, and shows where the event stands now. */
async function undone(file: { id: string; fileName: string }): Promise<void> {
  if (leftOutTimes.value?.fileId === file.id) keepLeftOutTimes(null)
  undoneFile.value = file.id
  notice.value = t('import.undo.done', { file: file.fileName })
  // The button goes with the file, so the focus needs another place.
  heading.value?.focus()
  await reload()
}
/** Shows where the practice event stands with its invented times. */
async function filled(): Promise<void> {
  notice.value = t('practice.times.done')
  // The button goes with the step, so the focus needs another place.
  heading.value?.focus()
  await reload()
}
const base = computed(() => `/events/${event.value?.id}`)
/** Day and place, for example "Sa., 09.10.2027 in Musterdorf". */
const dayAndPlace = computed(() => {
  if (!event.value) return ''
  const day = d(dateOf(event.value.day), 'day')
  const { location } = event.value
  return location ? t('eventOverview.dayAndPlace', { day, location }) : day
})

/** Null until everything is loaded, and once the event is closed. */
const next = computed(() => (event.value && registrations.value ? nextStep(event.value, registrations.value) : null))
const current = computed<Stage>(() => next.value?.stage ?? 'closing')
/** Key of the text for how far the results are. */
const resultsFact = computed(() => {
  if (event.value?.state === 'Closed') return 'eventOverview.final'
  // Both steps only come once nothing is open any more.
  return next.value?.key === 'results' || next.value?.key === 'closing' ? 'eventOverview.nothingOpen' : 'eventOverview.afterTimes'
})
/** What is known about each step in a few words. */
const facts = computed<Record<Stage, string>>(() => {
  const races = event.value?.races.length ?? 0
  const entries = registrations.value?.length ?? 0
  const times = registrations.value?.filter((r) => r.hasTime).length ?? 0
  return {
    prepare: t('eventOverview.races', { count: n(races) }, races),
    registration: t('eventOverview.registrations', { count: n(entries) }, entries),
    raceDay: t('eventOverview.times', { count: n(times) }, times),
    results: t(resultsFact.value),
    closing: t(event.value?.state === 'Closed' ? 'eventOverview.closed' : 'eventOverview.atTheEnd'),
  }
})

/** What could be completed. Nothing of it holds up the next step. */
const open = computed(() => {
  const found: { key: string; title: string; hint: string; to: string }[] = []
  if (!event.value || !registrations.value || event.value.state === 'Closed') return found
  const list = `${base.value}/registrations`
  const numberless = registrations.value.filter(needsNumber).length
  // As the next step it is mentioned already.
  if (numberless > 0 && next.value?.key !== 'numbers') {
    found.push({
      key: 'number',
      title: t('eventOverview.number.title', { count: n(numberless) }, numberless),
      hint: t('eventOverview.number.hint'),
      to: `${list}?only=number`,
    })
  }
  const classless = registrations.value.filter(lacksAgeClass(event.value.races)).length
  if (classless > 0) {
    found.push({
      key: 'ageClass',
      title: t('eventOverview.ageClass.title', { count: n(classless) }, classless),
      hint: t('eventOverview.ageClass.hint'),
      to: `${list}?only=ageClass`,
    })
  }
  return found
})
/** The practice event has its own ways to get times, for those who may take over times at all. */
const fillsTimes = computed(() => event.value?.isPractice === true && next.value?.key === 'raceDay' && can('ManageTimes'))
/** How many need a number, for the text of that step. */
const withoutNumber = computed(() => registrations.value?.filter(needsNumber).length ?? 0)
/** How many have no time yet, for the text of that step. */
const withoutTime = computed(() => registrations.value?.filter(lacksTime(event.value?.races ?? [])).length ?? 0)
/** What only the club can decide, in one or two sentences. */
const openCases = computed(() => {
  const sentences: string[] = []
  const missing = withoutTime.value
  const others = (registrations.value?.filter(isOpenCase(event.value?.races ?? [])).length ?? 0) - missing
  if (missing > 0) sentences.push(t('eventOverview.withoutTime', { count: n(missing) }, missing))
  if (others > 0) sentences.push(t('eventOverview.otherCases', { count: n(others) }, others))
  return sentences.join(' ')
})
</script>

<template>
  <h1 ref="heading" tabindex="-1">{{ t('pages.eventOverview.title') }}</h1>
  <template v-if="missing">
    <p role="alert">{{ t(`prepare.${missing}`) }}</p>
    <button v-if="missing === 'loadFailed'" type="button" @click="reloadEvent">{{ t('events.retry') }}</button>
    <RouterLink v-else to="/events" class="button">{{ t('prepare.toEvents') }}</RouterLink>
  </template>
  <template v-if="event">
    <p class="muted lead">{{ dayAndPlace }}</p>
    <template v-if="failed">
      <p role="alert">{{ t('registrations.loadFailed') }}</p>
      <button type="button" @click="reload">{{ t('events.retry') }}</button>
    </template>
    <template v-if="registrations">
      <p v-if="event.state === 'Closed'" class="note">{{ t('prepare.closed') }}</p>
      <section v-else-if="next" class="next" aria-labelledby="next-title">
        <div class="text">
          <h2 id="next-title">{{ t('eventOverview.next.heading', { what: t(`eventOverview.next.${next.key}.title`) }) }}</h2>
          <p v-if="next.key === 'numbers'">{{ t('startNumbers.missing', { count: n(withoutNumber) }, withoutNumber) }}</p>
          <p v-else-if="next.key === 'cases'">{{ openCases }}</p>
          <p v-else-if="fillsTimes">{{ t('practice.times.hint') }}</p>
          <p v-else>{{ t(`eventOverview.next.${next.key}.hint`) }}</p>
        </div>
        <!-- Whoever may not do it learns who does, instead of looking for the button. -->
        <strong v-if="!can(next.right)">{{ t('eventOverview.next.doneBy', { task: t(`tasks.${taskWith[next.right]}`) }) }}</strong>
        <!-- Late registrations come on race day, and whoever takes them may not take over times. -->
        <RouterLink v-if="next.key === 'raceDay' && can('SeeRegistrations') && !fillsTimes" :to="`${base}/registrations`" class="button">
          {{ t('registrations.toList') }}
        </RouterLink>
        <!-- Somebody may still need a certificate. -->
        <RouterLink v-if="next.key === 'closing' && can('SeeRegistrations')" :to="`${base}/results`" class="button">
          {{ t('eventOverview.next.results.action') }}
        </RouterLink>
        <!-- A decision can be wrong, so there is a way back to it. -->
        <RouterLink v-if="next.key === 'results' && can('ManageTimes')" :to="`${base}/times/open`" class="button">
          {{ t('eventOverview.decisions') }}
        </RouterLink>
        <template v-if="can(next.right)">
          <RouterLink v-if="next.key === 'registrations'" :to="`${base}/registrations/new`" class="button">
            {{ t('pages.newRegistration.title') }}
          </RouterLink>
          <!-- The time may come from another file as well. -->
          <RouterLink v-if="next.key === 'cases'" :to="`${base}/times/file`" class="button">{{ t('pages.timeFile.title') }}</RouterLink>
          <RouterLink :to="`${base}/${next.page}`" class="button" :class="{ primary: !fillsTimes }">
            {{ t(`eventOverview.next.${next.key}.action`) }}
          </RouterLink>
          <PracticeTimes v-if="fillsTimes" @filled="filled" />
        </template>
      </section>
      <ol :aria-label="t('eventOverview.steps')">
        <li v-for="stage in stages" :key="stage" :aria-current="stage === current ? 'step' : undefined">
          <strong>{{ t(`eventOverview.stages.${stage}`) }}</strong>
          <span class="muted">{{ facts[stage] }}</span>
        </li>
      </ol>
      <LastTimes
        v-if="event.state !== 'Closed' && can('ManageTimes')"
        class="last-times"
        :event-id="event.id"
        :version="registrations"
        @undone="undone"
      />
      <template v-if="leftOut || leftOutTimes || open.length">
        <h2>{{ t('eventOverview.open') }}</h2>
        <ul>
          <li v-if="leftOut">
            <span class="text">
              <strong>{{ t('eventOverview.leftOut', { count: n(leftOut.rows.length) }, leftOut.rows.length) }}</strong>
              <span class="muted">{{ t('eventOverview.leftOutFrom', { file: leftOut.fileName }) }}</span>
            </span>
            <LeftOutRows :left-out="leftOut" />
          </li>
          <li v-if="leftOutTimes">
            <span class="text">
              <strong>{{ t('eventOverview.leftOutTimes', { count: n(leftOutTimesCount) }, leftOutTimesCount) }}</strong>
              <span class="muted">{{ t('eventOverview.leftOutFrom', { file: leftOutTimes.fileName }) }}</span>
            </span>
            <LeftOutDialog
              :action="t('times.showLeftOut', { count: n(leftOutTimesCount) })"
              :file-name="leftOutTimes.fileName"
              :hint="t('times.leftOutHint')"
            >
              <TimeProblems
                :rows="leftOutTimes.rows"
                :more-rows="leftOutTimes.moreRows"
                :several="leftOutTimes.several"
                :kind="leftOutTimes.kind"
                :label="t('import.leftOut', { file: leftOutTimes.fileName })"
              />
            </LeftOutDialog>
          </li>
          <li v-for="item in open" :key="item.key">
            <span class="text">
              <strong>{{ item.title }}</strong>
              <span class="muted">{{ item.hint }}</span>
            </span>
            <RouterLink :to="item.to" class="button" :aria-label="t('eventOverview.showOne', { what: item.title })">
              {{ t('eventOverview.show') }}
            </RouterLink>
          </li>
        </ul>
      </template>
    </template>
  </template>
</template>

<style scoped>
.next {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem 1rem;
  margin: 0 0 1rem;
  padding: 1.125rem 1.25rem;
  border-radius: 12px;
  background: var(--selected);
}
.next :is(h2, p) {
  margin: 0;
}
.next .text {
  flex: 1 1 20rem;
}
:is(ol, ul) {
  margin: 0;
  padding: 0;
  list-style: none;
}
ol {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}
ol li {
  display: flex;
  flex: 1 1 8rem;
  flex-direction: column;
  padding: 0.625rem 0.75rem;
  border-radius: 8px;
  background: var(--surface);
}
.last-times {
  margin-top: 1rem;
}
ol li[aria-current] {
  background: var(--selected);
}
ul li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.375rem 1rem;
  padding: 0.625rem 0;
  border-bottom: 1px solid var(--line);
}
ul .text {
  display: flex;
  flex: 1 1 18rem;
  flex-direction: column;
}
</style>
