<script setup lang="ts">
/** The certificates the club has designed itself (A-64), and the one of RunnersDesk to start from. */
import { onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { loadFonts } from '../certificateFonts'
import { designsAddress, formatOf, maxNameLength, type DesignSummary, type Samples } from '../certificates'
import DeleteDesignDialog from '../DeleteDesignDialog.vue'
import DesignPicture from '../DesignPicture.vue'
import NewDesignDialog from '../NewDesignDialog.vue'
import { send } from '../session'
import StatusMessage from '../StatusMessage.vue'

const { t, n, locale } = useI18n()
const router = useRouter()
const newDialog = useTemplateRef('newDialog')
const deleteDialog = useTemplateRef('deleteDialog')

/** The designs of the club; null until the server has answered. */
const designs = ref<DesignSummary[] | null>(null)
/** Invented people for the small pictures; null as long as there are none. */
const samples = ref<Samples | null>(null)
/** Key of the text for what went wrong. */
const problem = ref<'' | 'certificates.loadFailed' | 'certificates.failed'>('')
const message = ref('')
const busy = ref(false)

/** Loads the list. */
async function load(): Promise<void> {
  const response = await fetch(designsAddress)
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  designs.value = (await response.json()) as DesignSummary[]
}

/** Loads for the first time, or again after a failure. */
async function start(): Promise<void> {
  problem.value = ''
  await load().catch(() => (problem.value = 'certificates.loadFailed'))
}

/** Loads what only the small pictures need. */
async function loadPictures(): Promise<void> {
  // The widths of a text depend on the letters, so they come first.
  const [response] = await Promise.all([fetch(`${designsAddress}/samples?language=${locale.value}`), loadFonts()])
  if (response.ok) samples.value = (await response.json()) as Samples
}
onMounted(() => {
  void start()
  loadPictures().catch(() => undefined)
})

/** What the design looks like, in words. */
function describe(design: DesignSummary): string {
  const format = formatOf(design.pageWidth, design.pageHeight)
  const size = format ? t(`certificates.formats.${format}`) : t('certificates.size', { width: n(design.pageWidth), height: n(design.pageHeight) })
  const paper = t(design.background === 'None' ? 'certificates.onWhite' : 'certificates.onOwn')
  return `${size}, ${paper}. ${t(design.namesPlace ? 'certificates.withPlace' : 'certificates.withoutPlace')}`
}

/** Creates a design from another one. Null stands for the one of RunnersDesk. */
async function copy(design: DesignSummary | null): Promise<void> {
  message.value = problem.value = ''
  const name = t('certificates.copyOf', { name: design?.name ?? t('certificates.builtIn') }).slice(0, maxNameLength)
  busy.value = true
  try {
    const response = design
      ? await send('POST', `${designsAddress}/${design.id}/copy`, { name })
      : await send('POST', designsAddress, { name, start: 'Results', pageWidth: 210, pageHeight: 297, language: locale.value })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    await load()
    message.value = t('certificates.copied', { name })
  } catch {
    problem.value = 'certificates.failed'
  }
  busy.value = false
}

/** Shows the list without a design. */
async function deleted(name: string): Promise<void> {
  message.value = t('certificates.delete.done', { name })
  await start()
}
</script>

<template>
  <div class="heading">
    <div>
      <h1>{{ t('pages.certificates.title') }}</h1>
      <p class="muted lead">{{ t('certificates.lead') }}</p>
    </div>
    <button type="button" class="primary" @click="newDialog?.open()">{{ t('certificates.new') }}</button>
  </div>
  <p v-if="problem" role="alert">{{ t(problem) }}</p>
  <button v-if="problem === 'certificates.loadFailed'" type="button" @click="start">{{ t('retention.retry') }}</button>
  <ul v-if="designs">
    <li v-for="design in designs" :key="design.id">
      <DesignPicture v-if="samples" :id="design.id" :values="samples.ordinary" />
      <div class="about">
        <strong>{{ design.name }}</strong>
        <p class="muted">{{ describe(design) }}</p>
      </div>
      <div class="actions">
        <RouterLink :to="`/settings/certificates/${design.id}`" class="button" :aria-label="t('certificates.editOne', { name: design.name })">{{ t('certificates.edit') }}</RouterLink>
        <button type="button" :disabled="busy" :aria-label="t('certificates.copyOne', { name: design.name })" @click="copy(design)">{{ t('certificates.copy') }}</button>
        <button type="button" :disabled="busy" :aria-label="t('certificates.deleteOne', { name: design.name })" @click="deleteDialog?.open(design)">
          {{ t('certificates.delete.confirm') }}
        </button>
      </div>
    </li>
    <li>
      <div class="about">
        <strong>{{ t('certificates.builtIn') }}</strong>
        <p class="muted">{{ t('certificates.builtInHint') }}</p>
      </div>
      <div class="actions">
        <button type="button" :disabled="busy" :aria-label="t('certificates.copyOne', { name: t('certificates.builtIn') })" @click="copy(null)">{{ t('certificates.copy') }}</button>
      </div>
    </li>
  </ul>
  <NewDesignDialog ref="newDialog" @created="(id) => router.push(`/settings/certificates/${id}`)" />
  <DeleteDesignDialog ref="deleteDialog" @deleted="deleted" />
  <StatusMessage v-model="message" />
</template>

<style scoped>
ul {
  margin: 0;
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
