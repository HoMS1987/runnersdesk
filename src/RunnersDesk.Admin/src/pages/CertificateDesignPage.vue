<script setup lang="ts">
/** The designer for a certificate (A-64): its parts can be dragged to their place, and every change is saved at once. */
import { computed, nextTick, onMounted, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import { storeBackground, useBackground } from '../background'
import CertificateSheet, { type Part } from '../CertificateSheet.vue'
import { loadFonts } from '../certificateFonts'
import {
  additions,
  alignments,
  certificateFonts,
  designsAddress,
  formatOf,
  maxFields,
  maxNameLength,
  maxTextLength,
  newField,
  newLogo,
  pageFormats,
  pageLimits,
  placeAt,
  placeholders,
  toShown,
  toStored,
  type Addition,
  type Area,
  type CertificateDesign,
  type CertificateField,
  type CertificateTemplate,
  type PageFormat,
  type Samples,
} from '../certificates'
import FileButton from '../FileButton.vue'
import { logoAddress } from '../logo'
import NumberField from '../NumberField.vue'
import { saveCreated } from '../results'
import { send, useSession } from '../session'
import StatusMessage from '../StatusMessage.vue'

const { t, n, locale } = useI18n()
const { session } = useSession()
const route = useRoute()
const address = `${designsAddress}/${String(route.params.design)}`
const sheet = useTemplateRef<HTMLElement>('sheet')

/** The design as the page shows it; null until the server has answered. */
const design = ref<CertificateDesign | null>(null)
const samples = ref<Samples | null>(null)
/** What went wrong. `saveFailed` stays until a later change is stored. */
const problem = ref<'' | 'loadFailed' | 'missing' | 'saveFailed' | 'pdfFailed'>('')
/** Text for what is wrong with a chosen file. */
const fileProblem = ref('')
const message = ref('')
/** The server changes something itself, so nothing else may change until it is loaded again. */
const busy = ref(false)
const selected = ref<Part | null>(null)
const isLong = ref(false)
/** What is dragged stands in the middle. */
const isCentered = ref(false)
const { picture, failed: pictureFailed } = useBackground(() => design.value, 1200)

/** The chosen field; null if nothing or the logo is chosen. */
const field = computed(() => (typeof selected.value === 'number' ? (design.value?.template.fields[selected.value] ?? null) : null))
const logo = computed(() => (session.value?.logo ? logoAddress(session.value.logo) : null))

/** Loads the design. */
async function load(): Promise<void> {
  const response = await fetch(address)
  if (response.status === 404) {
    design.value = null
    problem.value = 'missing'
    return
  }
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  design.value = (await response.json()) as CertificateDesign
  name.value = design.value.name
}

/** Loads everything for the first time, or again after a failure. */
async function start(): Promise<void> {
  problem.value = ''
  try {
    const [response] = await Promise.all([fetch(`${designsAddress}/samples?language=${locale.value}`), loadFonts()])
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    samples.value = (await response.json()) as Samples
    await load()
  } catch {
    problem.value = 'loadFailed'
  }
}
onMounted(start)

// --- Saving ---

/** Something has changed since the last request was sent. */
let isWaiting = false
/** The running requests; null if everything is stored. */
let saving: Promise<void> | null = null

/** Stores what the page shows. During a request only the latest state waits, so quick changes do not pile up. */
function save(): Promise<void> {
  isWaiting = true
  saving ??= (async () => {
    while (isWaiting) {
      isWaiting = false
      const { name: stored, template } = design.value!
      try {
        const response = await send('PUT', address, { name: stored, fields: template.fields, logo: template.logo })
        if (response.status === 404) problem.value = 'missing'
        else if (!response.ok) throw new Error(`HTTP ${response.status}`)
        else if (problem.value === 'saveFailed') problem.value = ''
      } catch {
        problem.value = 'saveFailed'
      }
    }
    saving = null
  })()
  return saving
}

// --- Changes and undoing them ---

const maxSteps = 30
/** Earlier states, the latest at the end. */
const past = ref<CertificateTemplate[]>([])
/** What the last step has changed. Typing a word or dragging a field is one step, not one per letter or millimetre. */
let lastStep = ''

/**
 * Changes the certificate.
 * @param step What is changed. The same one twice in a row is undone together.
 * @param change The new values.
 */
function edit(step: string, change: Partial<CertificateTemplate>): void {
  const template = design.value!.template
  if (step !== lastStep) past.value = [...past.value, template].slice(-maxSteps)
  lastStep = step
  design.value!.template = { ...template, ...change }
  void save()
}

/** Changes a field. */
function editField(index: number, step: string, change: Partial<CertificateField>): void {
  const fields = design.value!.template.fields.map((one, i) => (i === index ? { ...one, ...change } : one))
  edit(`${index} ${step}`, { fields })
}

/** Changes the chosen field. */
const editChosen = (step: string, change: Partial<CertificateField>) => editField(selected.value as number, step, change)
/** Changes the area of the logo. */
const editLogo = (step: string, change: Partial<Area>) => edit(`logo ${step}`, { logo: { ...design.value!.template.logo!, ...change } })

/** Goes back one step. */
function undo(): void {
  design.value!.template = past.value.at(-1)!
  past.value = past.value.slice(0, -1)
  lastStep = ''
  const { fields, logo: area } = design.value!.template
  if (selected.value === 'logo' ? !area : (selected.value ?? 0) >= fields.length) selected.value = null
  void save()
}

// Another part starts a new step, also when somebody comes back to the first one.
watch(selected, () => (lastStep = ''))

/** Width and place of a part. */
const areaOf = (part: Part) => (part === 'logo' ? design.value!.template.logo! : design.value!.template.fields[part]!)

/** Puts a part somewhere, by pointer or keyboard. */
function put(part: Part, left: number, top: number, snap: boolean): void {
  const area = areaOf(part)
  const place = placeAt(left, top, area.width, design.value!.template, snap)
  isCentered.value = place.centered
  // A click alone changes nothing.
  if (place.left === area.left && place.top === area.top) return
  const change = { left: place.left, top: place.top }
  if (part === 'logo') editLogo('place', change)
  else editField(part, 'place', change)
}

/** Ends a drag. */
function drop(): void {
  isCentered.value = false
  lastStep = ''
}

/** How far an arrow key moves a part, in millimetres. */
const steps: Record<string, readonly [number, number]> = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }

/** Moves or removes a part with the keyboard. */
function press(part: Part, event: KeyboardEvent): void {
  if (event.key === 'Delete') {
    event.preventDefault()
    void remove()
    return
  }
  const step = steps[event.key]
  if (!step) return
  // Otherwise the page would scroll.
  event.preventDefault()
  const area = areaOf(part)
  put(part, area.left + step[0], area.top + step[1], false)
  isCentered.value = false
}

/** Takes the chosen part away. */
async function remove(): Promise<void> {
  const part = selected.value
  if (part === 'logo') edit('remove logo', { logo: null })
  else edit(`remove ${part}`, { fields: design.value!.template.fields.filter((_, i) => i !== part) })
  selected.value = null
  lastStep = ''
  // The button or field that had the focus is gone. A keyboard goes on from the certificate.
  await nextTick()
  sheet.value?.focus()
}

/** What can still be added. */
const possible = computed(() => {
  const { fields, logo: area } = design.value!.template
  return additions.filter((kind) => (kind === 'logo' ? !area : fields.length < maxFields))
})

/** Adds something and chooses it. */
function add(event: Event): void {
  const list = event.target as HTMLSelectElement
  const kind = list.value as Addition | ''
  list.value = ''
  if (!kind) return
  const template = design.value!.template
  if (kind === 'logo') edit('add logo', { logo: newLogo(template) })
  else edit('add field', { fields: [...template.fields, newField(kind, template)] })
  selected.value = kind === 'logo' ? 'logo' : template.fields.length
  lastStep = ''
}

// --- Text of the chosen field ---

/** The text as somebody types it. It may be unfinished, and then the certificate keeps the last one that makes sense. */
const typed = ref('')
const read = computed(() => toStored(typed.value))
watch(
  field,
  (one) => {
    // While somebody types, the field already says the same, and the cursor has to stay where it is.
    if (one && one.text !== read.value.text) typed.value = toShown(one.text)
  },
  { flush: 'sync' },
)

/** Follows the typing as soon as the text makes sense. */
function type(): void {
  if (read.value.unknown.length === 0) editChosen('text', { text: read.value.text })
}

/** Writes a placeholder behind the text. */
function insert(event: Event): void {
  const list = event.target as HTMLSelectElement
  const chosen = placeholders.find((one) => one === list.value)
  list.value = ''
  if (!chosen) return
  const gap = typed.value && !typed.value.endsWith(' ') ? ' ' : ''
  typed.value = `${typed.value}${gap}[${t(`certificates.values.${chosen}`)}]`.slice(0, maxTextLength)
  type()
}

// --- Name, page and background ---

const name = ref('')

/** Saves the name once it is complete. */
function saveName(): void {
  const next = name.value.trim()
  if (!next) name.value = design.value!.name
  else if (next !== design.value!.name) {
    design.value!.name = next
    void save()
  }
}

/**
 * Lets the server change the page or its background. It moves the fields along, so they are loaded again.
 * @param change Sends it; gives the key of a problem, or null.
 */
async function changePage(change: () => Promise<string | null>): Promise<void> {
  busy.value = true
  fileProblem.value = ''
  try {
    await saving
    const wrong = await change()
    if (wrong) {
      fileProblem.value = t(`certificates.problems.${wrong}`)
    } else {
      await load()
      // The earlier states belong to a page of another size.
      past.value = []
      lastStep = ''
    }
  } catch {
    fileProblem.value = t('certificates.problems.failed')
  }
  busy.value = false
}

/** What went wrong according to an answer; null if nothing did. */
const problemOf = (response: Response) => (response.ok ? null : 'failed')

/** Takes another background. */
function chooseFile(event: Event): void {
  const list = event.target as HTMLInputElement
  const file = list.files?.[0]
  // Otherwise nothing would happen when somebody chooses the same file again, for example after changing it.
  list.value = ''
  if (file) void changePage(() => storeBackground(String(route.params.design), file))
}

/** Goes back to white paper. */
const removeBackground = () => changePage(async () => problemOf(await fetch(`${address}/background`, { method: 'DELETE' })))
/** Changes the size of the page. */
const resize = (width: number, height: number) => changePage(async () => problemOf(await send('PUT', `${address}/page`, { width, height })))

const format = computed(() => formatOf(design.value!.template.pageWidth, design.value!.template.pageHeight))
/** The fields for an own size are open. */
const wantsOwnSize = ref(false)
const ownSize = ref({ width: 210, height: 297 })

/** Takes a usual size at once; an own one needs its two lengths first. */
function chooseFormat(event: Event): void {
  const chosen = (event.target as HTMLSelectElement).value as PageFormat | 'Own'
  wantsOwnSize.value = chosen === 'Own'
  const { pageWidth, pageHeight } = design.value!.template
  if (chosen === 'Own') ownSize.value = { width: pageWidth, height: pageHeight }
  else void resize(pageFormats[chosen][0], pageFormats[chosen][1])
}

// --- Sample ---

/** Saves a certificate for an invented person. */
async function savePreview(): Promise<void> {
  message.value = ''
  busy.value = true
  // Otherwise the last change would be missing in it.
  await saving
  const file = `${t('certificates.sampleOf', { name: design.value!.name })}.pdf`
  const wrong = await saveCreated(`${address}/sample.pdf?language=${locale.value}&long=${isLong.value}`, file)
  if (wrong) problem.value = 'pdfFailed'
  else {
    if (problem.value === 'pdfFailed') problem.value = ''
    message.value = t('results.saved', { file })
  }
  busy.value = false
}
</script>

<template>
  <div class="heading">
    <div class="title">
      <h1>{{ design ? t('certificates.designOf', { name: design.name }) : t('pages.certificateDesign.title') }}</h1>
      <p v-if="design" id="design-lead" class="muted lead">{{ t('certificates.designLead') }}</p>
    </div>
    <div class="line buttons">
      <RouterLink to="/settings/certificates" class="button">{{ t('certificates.back') }}</RouterLink>
      <button v-if="design" type="button" class="primary" :disabled="busy" @click="savePreview">{{ t('certificates.sample') }}</button>
    </div>
  </div>
  <p v-if="problem" role="alert">{{ t(`certificates.${problem}`) }}</p>
  <button v-if="problem === 'loadFailed'" type="button" @click="start">{{ t('retention.retry') }}</button>
  <button v-if="problem === 'saveFailed'" type="button" @click="save">{{ t('retention.retry') }}</button>

  <div v-if="design && samples" class="columns">
    <div class="stage">
      <!-- Can take the focus when the part that had it is removed. -->
      <div ref="sheet" class="sheet" tabindex="-1" :inert="busy">
        <CertificateSheet
          editable
          aria-describedby="design-lead"
          :template="design.template"
          :values="isLong ? samples.longest : samples.ordinary"
          :background="picture"
          :logo="logo"
          :selected="selected"
          :guide="isCentered"
          @select="(part) => (selected = part)"
          @drag="(part, left, top) => put(part, left, top, true)"
          @drop="drop"
          @press="press"
        />
      </div>
      <p v-if="pictureFailed" class="hint">{{ t('certificates.pictureFailed') }}</p>
      <label class="check"><input v-model="isLong" type="checkbox" />{{ t('certificates.long') }}</label>
    </div>

    <fieldset class="panel" :disabled="busy" :aria-label="t('certificates.panel')">
      <div class="row">
        <div class="wide">
          <label for="add-field">{{ t('certificates.add') }}</label>
          <select id="add-field" @change="add">
            <option value="">{{ t('results.choose') }}</option>
            <option v-for="kind in possible" :key="kind" :value="kind">{{ t(`certificates.additions.${kind}`) }}</option>
          </select>
        </div>
        <button type="button" :disabled="past.length === 0" @click="undo">{{ t('certificates.undo') }}</button>
      </div>

      <section v-if="field" :key="String(selected)" class="chosen" aria-labelledby="chosen-title">
        <div class="heading">
          <h2 id="chosen-title">{{ t('certificates.chosen') }}</h2>
          <button type="button" @click="remove">{{ t('certificates.remove') }}</button>
        </div>
        <div class="row">
          <div class="wide">
            <label for="field-text">{{ t('certificates.text') }}</label>
            <input
              id="field-text"
              v-model="typed"
              type="text"
              autocomplete="off"
              :maxlength="maxTextLength"
              :aria-invalid="read.unknown.length > 0"
              aria-describedby="field-text-hint"
              @input="type"
            />
          </div>
          <div>
            <label for="field-value">{{ t('certificates.insert') }}</label>
            <select id="field-value" @change="insert">
              <option value="">{{ t('results.choose') }}</option>
              <option v-for="one in placeholders" :key="one" :value="one">{{ t(`certificates.values.${one}`) }}</option>
            </select>
          </div>
        </div>
        <p id="field-text-hint" class="hint" :class="{ invalid: read.unknown.length }">
          {{ read.unknown.length ? t('certificates.unknown', { what: read.unknown.join(', ') }) : t('certificates.textHint') }}
        </p>
        <div class="row">
          <NumberField :label="t('certificates.letters')" :min="4" :max="300" :model-value="field.size" @update:model-value="(size) => editChosen('size', { size })" />
          <div>
            <label for="field-font">{{ t('certificates.font') }}</label>
            <select id="field-font" :value="field.font" @change="editChosen('font', { font: ($event.target as HTMLSelectElement).value as CertificateField['font'] })">
              <option v-for="font in certificateFonts" :key="font" :value="font">{{ t(`certificates.fonts.${font}`) }}</option>
            </select>
          </div>
          <div>
            <label for="field-alignment">{{ t('certificates.alignment') }}</label>
            <select
              id="field-alignment"
              :value="field.alignment"
              @change="editChosen('alignment', { alignment: ($event.target as HTMLSelectElement).value as CertificateField['alignment'] })"
            >
              <option v-for="one in alignments" :key="one" :value="one">{{ t(`certificates.alignments.${one}`) }}</option>
            </select>
          </div>
        </div>
        <div class="row">
          <div>
            <label for="field-color">{{ t('certificates.color') }}</label>
            <input
              id="field-color"
              type="color"
              :value="field.color.toLowerCase()"
              @input="editChosen('color', { color: ($event.target as HTMLInputElement).value.toUpperCase() })"
            />
          </div>
          <label class="check">
            <input type="checkbox" :checked="field.bold" @change="editChosen('bold', { bold: ($event.target as HTMLInputElement).checked })" />{{ t('certificates.bold') }}
          </label>
          <label class="check">
            <input type="checkbox" :checked="field.lineAbove" @change="editChosen('line', { lineAbove: ($event.target as HTMLInputElement).checked })" />{{ t('certificates.lineAbove') }}
          </label>
        </div>
        <div class="row">
          <NumberField :label="t('certificates.left')" :min="-1000" :max="1000" :model-value="field.left" @update:model-value="(left) => editChosen('left', { left })" />
          <NumberField :label="t('certificates.top')" :min="-1000" :max="1000" :model-value="field.top" @update:model-value="(top) => editChosen('top', { top })" />
          <NumberField :label="t('certificates.width')" :min="1" :max="1000" :model-value="field.width" @update:model-value="(width) => editChosen('width', { width })" />
        </div>
      </section>

      <section v-else-if="selected === 'logo' && design.template.logo" class="chosen" aria-labelledby="chosen-title">
        <div class="heading">
          <h2 id="chosen-title">{{ t('certificates.chosenLogo') }}</h2>
          <button type="button" @click="remove">{{ t('certificates.remove') }}</button>
        </div>
        <p v-if="!logo" class="hint">{{ t('certificates.noLogo') }}</p>
        <div class="row">
          <NumberField :label="t('certificates.left')" :min="-1000" :max="1000" :model-value="design.template.logo.left" @update:model-value="(left) => editLogo('left', { left })" />
          <NumberField :label="t('certificates.top')" :min="-1000" :max="1000" :model-value="design.template.logo.top" @update:model-value="(top) => editLogo('top', { top })" />
        </div>
        <div class="row">
          <NumberField :label="t('certificates.width')" :min="1" :max="1000" :model-value="design.template.logo.width" @update:model-value="(width) => editLogo('width', { width })" />
          <NumberField :label="t('certificates.height')" :min="1" :max="1000" :model-value="design.template.logo.height" @update:model-value="(height) => editLogo('height', { height })" />
        </div>
      </section>
      <p v-else class="muted chosen">{{ t('certificates.nothingChosen') }}</p>

      <div role="group" aria-labelledby="design-background">
        <strong id="design-background">{{ t('certificates.background') }}</strong>
        <div class="line">
          <span class="wide">{{ t(`certificates.backgrounds.${design.background}`) }}</span>
          <FileButton accept=".pdf,image/*" :disabled="busy" @change="chooseFile">{{ t(design.background === 'None' ? 'certificates.chooseFile' : 'certificates.otherFile') }}</FileButton>
          <button v-if="design.background !== 'None'" type="button" @click="removeBackground">{{ t('certificates.remove') }}</button>
        </div>
        <p v-if="fileProblem" class="hint invalid" role="alert">{{ fileProblem }}</p>
        <p v-if="design.background === 'Pdf'" class="hint">{{ t('certificates.pdfSize', { width: n(design.template.pageWidth), height: n(design.template.pageHeight) }) }}</p>
      </div>

      <template v-if="design.background !== 'Pdf'">
        <div>
          <label for="design-format">{{ t('certificates.format') }}</label>
          <select id="design-format" :value="wantsOwnSize || !format ? 'Own' : format" @change="chooseFormat">
            <option v-for="(_, one) in pageFormats" :key="one" :value="one">{{ t(`certificates.formats.${one}`) }}</option>
            <option value="Own">{{ format ? t('certificates.formats.Own') : t('certificates.size', { width: n(design.template.pageWidth), height: n(design.template.pageHeight) }) }}</option>
          </select>
        </div>
        <div v-if="wantsOwnSize" class="row">
          <NumberField v-model="ownSize.width" :label="t('certificates.width')" v-bind="pageLimits" />
          <NumberField v-model="ownSize.height" :label="t('certificates.height')" v-bind="pageLimits" />
          <button type="button" @click="resize(ownSize.width, ownSize.height)">{{ t('certificates.apply') }}</button>
        </div>
      </template>

      <div>
        <label for="design-name">{{ t('certificates.name') }}</label>
        <input id="design-name" v-model="name" type="text" autocomplete="off" :maxlength="maxNameLength" @change="saveName" />
      </div>
    </fieldset>
  </div>
  <StatusMessage v-model="message" />
</template>

<style scoped>
.title {
  flex: 1 1 18rem;
  min-width: 0;
  overflow-wrap: anywhere;
}
.buttons {
  margin-bottom: 1.125rem;
}
.columns {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  gap: 1.25rem 2rem;
}
/* Stays in view while somebody scrolls through the fields next to it. */
.stage {
  position: sticky;
  top: 0;
  flex: 1 1 20rem;
  box-sizing: border-box;
  max-width: 34rem;
  padding: 0.875rem;
  border-radius: 8px;
  background: var(--surface);
}
.sheet {
  box-shadow: 0 1px 8px rgb(18 21 28 / 30%);
}
.panel {
  display: grid;
  flex: 1 1 20rem;
  gap: 1rem;
  min-width: 0;
  margin: 0;
  padding: 0;
  border: 0;
}
.chosen {
  display: grid;
  gap: 0.75rem;
  margin: 0;
  padding: 0.875rem;
  border: 1px solid var(--line);
  border-radius: 8px;
}
.chosen h2,
.chosen .hint {
  margin: 0;
}
.row {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  gap: 0.75rem;
}
.row > * {
  flex: 1 1 6rem;
  min-width: 0;
}
.row > .wide {
  flex: 2 1 11rem;
}
.row > button {
  flex: none;
}
.line {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.625rem;
}
.line .wide {
  flex: 1 1 6rem;
}
label:not(.check, .button) {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
input[type='text'],
select {
  width: 100%;
}
input[type='color'] {
  width: 3.5rem;
  padding: 0.1875rem;
}
.check {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  min-height: 44px;
}
.check input {
  flex: none;
  width: 20px;
  min-height: 20px;
  margin: 0;
}
@media (max-width: 1000px) {
  .stage {
    position: static;
  }
}
</style>
