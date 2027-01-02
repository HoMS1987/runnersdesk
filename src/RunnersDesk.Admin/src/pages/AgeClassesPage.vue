<script setup lang="ts">
/** The age classes of the club (A-23), and the delivered ones to start from. */
import { onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { genderKeys, loadAgeClasses, namesOf, type AgeClassOverview, type AgeClassSet, type AgeClassUse } from '../ageClasses'
import DeleteAgeClassesDialog from '../DeleteAgeClassesDialog.vue'
import NewAgeClassesDialog from '../NewAgeClassesDialog.vue'
import StatusMessage from '../StatusMessage.vue'

const { t } = useI18n()
const router = useRouter()
const newDialog = useTemplateRef('newDialog')
const deleteDialog = useTemplateRef('deleteDialog')

/** Null until the server has answered. */
const overview = ref<AgeClassOverview | null>(null)
const failed = ref(false)
const message = ref('')

/** Loads the lists. */
async function load(): Promise<void> {
  failed.value = false
  try {
    overview.value = await loadAgeClasses()
  } catch {
    failed.value = true
  }
}
onMounted(load)

/** The classes in words. */
function describe(set: AgeClassSet): string {
  const last = set.rows.at(-1)!
  const apart = genderKeys.some((key) => last[key] !== null)
  const text = t('ageClasses.about', { first: set.rows[0]!.minAge, last: namesOf(last, apart).join(', ') }, set.rows.length)
  return set.reference === 'EventDate' ? `${text} ${t('ageClasses.aboutEventDate')}` : text
}

/** An event that uses them, with its races if only they do. */
const nameOf = (use: AgeClassUse) => (use.races.length ? t('ageClasses.usedByRaces', { event: use.name, races: use.races.join(', ') }) : use.name)

/** Shows the list without the deleted ones. */
async function deleted(name: string): Promise<void> {
  message.value = t('certificates.delete.done', { name })
  await load()
}
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.ageClasses.title') }}</h1>
      <p class="muted lead">{{ t('ageClasses.lead') }}</p>
    </div>
    <button v-if="overview" type="button" class="primary" aria-haspopup="dialog" @click="newDialog?.open()">{{ t('ageClasses.new') }}</button>
  </div>
  <template v-if="failed">
    <p role="alert">{{ t('ageClasses.loadFailed') }}</p>
    <button type="button" @click="load">{{ t('retention.retry') }}</button>
  </template>
  <template v-if="overview">
    <template v-if="overview.own.length">
      <h2 id="own-classes">{{ t('ageClasses.sources.Own') }}</h2>
      <ul aria-labelledby="own-classes">
        <li v-for="set in overview.own" :key="set.id!">
          <div class="about">
            <strong>{{ set.name }}</strong>
            <p class="muted">{{ describe(set) }}</p>
            <p v-if="set.usedBy.length" class="muted">{{ t('ageClasses.usedBy', { events: set.usedBy.map(nameOf).join('; ') }) }}</p>
          </div>
          <div class="actions">
            <RouterLink :to="`/settings/age-classes/${set.id}`" class="button" :aria-label="t('ageClasses.editOne', { name: set.name })">{{ t('ageClasses.edit') }}</RouterLink>
            <button type="button" aria-haspopup="dialog" :aria-label="t('certificates.copyOne', { name: set.name })" @click="newDialog?.open(set)">{{ t('certificates.copy') }}</button>
            <button type="button" aria-haspopup="dialog" :aria-label="t('certificates.deleteOne', { name: set.name })" @click="deleteDialog?.open(set)">{{ t('certificates.delete.confirm') }}</button>
          </div>
        </li>
      </ul>
    </template>
    <h2 id="delivered-classes">{{ t('ageClasses.sources.Delivered') }}</h2>
    <p class="muted">{{ t('ageClasses.deliveredHint') }}</p>
    <ul aria-labelledby="delivered-classes">
      <li v-for="set in overview.delivered" :key="set.name">
        <div class="about">
          <strong>{{ set.name }}</strong>
          <p class="muted">{{ describe(set) }}</p>
        </div>
        <div class="actions">
          <button type="button" aria-haspopup="dialog" :aria-label="t('certificates.copyOne', { name: set.name })" @click="newDialog?.open(set)">{{ t('certificates.copy') }}</button>
        </div>
      </li>
    </ul>
    <NewAgeClassesDialog ref="newDialog" :overview="overview" @created="(id) => router.push(`/settings/age-classes/${id}`)" />
  </template>
  <DeleteAgeClassesDialog ref="deleteDialog" @deleted="deleted" />
  <StatusMessage v-model="message" />
</template>

<style scoped>
ul {
  margin: 0 0 1.25rem;
  padding: 0;
  border-top: 1px solid var(--line);
  list-style: none;
}
li {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem 1.125rem;
  padding: 0.75rem 0;
  border-bottom: 1px solid var(--line);
}
.about {
  flex: 1 1 14rem;
  min-width: 0;
  overflow-wrap: anywhere;
}
.about strong {
  font-size: 1.125rem;
}
.about p {
  margin: 0.125rem 0 0;
}
.actions {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}
</style>
