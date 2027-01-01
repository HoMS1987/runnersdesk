<script setup lang="ts">
/** Name, logo and main colour of the club (A-67). Every change is saved at once, and the preview shows what it does to a list. */
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { isColor, isReadableOnPaper, type LogoColor } from '../colors'
import FileButton from '../FileButton.vue'
import ListPreview from '../ListPreview.vue'
import { colorsOfLogo, logoAddress, preparePicture } from '../logo'
import { send, useSession } from '../session'
import StatusMessage from '../StatusMessage.vue'

/** Answer of GET /api/club. */
interface Club {
  name: string
  /** Null as long as the club uses the colour of RunnersDesk. */
  color: string | null
  productColor: string
  /** Id of the logo; null without one. */
  logo: string | null
}

const { t } = useI18n()
const { reload } = useSession()

/** What the server has stored; null until it has answered. */
const club = ref<Club | null>(null)
/** What the fields show. It differs from what is stored while somebody types or chooses. */
const name = ref('')
const color = ref('')
const typedColor = ref('')
/** Colours to choose from with one click. */
const logoColors = ref<LogoColor[]>([])
/** Key of the text for what went wrong. */
const problem = ref<'' | 'retention.loadFailed' | 'retention.saveFailed' | 'club.logoUnreadable'>('')
const message = ref('')
/** A logo is on its way. */
const busy = ref(false)
/** The last change. The next one waits for it, otherwise an older name could overwrite a newer one. */
let saving = Promise.resolve()

const logo = computed(() => (club.value?.logo ? logoAddress(club.value.logo) : null))
const isProductColor = computed(() => color.value === club.value?.productColor)

/** Shows a colour in all fields. */
function show(next: string): void {
  color.value = typedColor.value = next.toUpperCase()
}

/** Loads what is stored, and the colours of the logo if there is another one. */
async function load(): Promise<void> {
  const response = await fetch('/api/club')
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  const before = club.value?.logo
  club.value = (await response.json()) as Club
  name.value = club.value.name
  show(club.value.color ?? club.value.productColor)
  if (club.value.logo === before) return
  logoColors.value = []
  // Without them nothing is missing but a shortcut.
  if (club.value.logo) logoColors.value = await colorsOfLogo(club.value.logo).catch(() => [])
}

/** Loads for the first time, or again after a failure. */
async function start(): Promise<void> {
  problem.value = ''
  await load().catch(() => (problem.value = 'retention.loadFailed'))
}
onMounted(start)

/**
 * Makes a change after the ones before it.
 * @param change Sends it; false if the server has refused the picture.
 */
function save(change: () => Promise<Response>): Promise<void> {
  message.value = problem.value = ''
  saving = saving.then(async () => {
    try {
      const response = await change()
      if (response.status === 422) problem.value = 'club.logoUnreadable'
      else if (!response.ok) throw new Error(`HTTP ${response.status}`)
      else message.value = t('keeping.saved')
      await load()
      // The header shows name and logo as well.
      await reload()
    } catch {
      problem.value = 'retention.saveFailed'
      // The fields show again what really counts.
      if (club.value) name.value = club.value.name
      if (club.value) show(club.value.color ?? club.value.productColor)
    }
  })
  return saving
}

/** Saves the name once it is complete. */
function saveName(): void {
  const next = name.value.trim()
  if (next && next !== club.value!.name) void save(() => send('PUT', '/api/club', { name: next, color: club.value!.color }))
}

/** Shows and saves a colour. */
function saveColor(next: string): void {
  show(next)
  const chosen = isProductColor.value ? null : color.value
  void save(() => send('PUT', '/api/club', { name: club.value!.name, color: chosen }))
}

/** Follows the typing as soon as it is a colour. */
function typeColor(): void {
  if (isColor(typedColor.value)) color.value = typedColor.value.toUpperCase()
}

/** Makes the picture small enough and saves it. */
async function chooseLogo(event: Event): Promise<void> {
  const field = event.target as HTMLInputElement
  const file = field.files?.[0]
  // Otherwise nothing would happen when somebody chooses the same file again.
  field.value = ''
  if (!file) return
  busy.value = true
  message.value = problem.value = ''
  try {
    const picture = await preparePicture(file)
    await save(() => fetch('/api/club/logo', { method: 'PUT', headers: { 'Content-Type': 'image/png' }, body: picture }))
  } catch {
    problem.value = 'club.logoUnreadable'
  }
  busy.value = false
}

/** Goes back to lists without a logo. */
const removeLogo = () => save(() => fetch('/api/club/logo', { method: 'DELETE' }))
</script>

<template>
  <h1>{{ t('pages.club.title') }}</h1>
  <p class="muted lead">{{ t('club.lead') }}</p>
  <p v-if="problem" role="alert">{{ t(problem) }}</p>
  <button v-if="problem === 'retention.loadFailed'" type="button" @click="start">{{ t('retention.retry') }}</button>
  <div v-if="club" class="columns">
    <div class="fields">
      <div>
        <label for="club-name">{{ t('club.name') }}</label>
        <input
          id="club-name"
          v-model="name"
          maxlength="200"
          autocomplete="off"
          :aria-invalid="!name.trim()"
          aria-describedby="club-name-hint"
          @change="saveName"
        />
        <p id="club-name-hint" class="hint" :class="{ invalid: !name.trim() }">{{ name.trim() ? '' : t('club.nameMissing') }}</p>
      </div>

      <div role="group" aria-labelledby="club-logo">
        <strong id="club-logo">{{ t('club.logo') }}</strong>
        <div class="line">
          <span v-if="logo" class="logo"><img :src="logo" :alt="t('club.logoOf', { club: club.name })" /></span>
          <FileButton accept="image/*" :disabled="busy" @change="chooseLogo">{{ t(logo ? 'club.otherLogo' : 'club.chooseLogo') }}</FileButton>
          <button v-if="logo" type="button" :disabled="busy" @click="removeLogo">{{ t('club.removeLogo') }}</button>
        </div>
        <p class="hint">{{ t('club.logoHint') }}</p>
      </div>

      <div role="group" aria-labelledby="club-color">
        <strong id="club-color">{{ t('club.color') }}</strong>
        <div class="line">
          <!-- While somebody moves the pointer in the window of the browser, only the preview follows. -->
          <input
            type="color"
            :value="color.toLowerCase()"
            :aria-label="t('club.pickColor')"
            @input="show(($event.target as HTMLInputElement).value)"
            @change="saveColor(($event.target as HTMLInputElement).value)"
          />
          <input
            v-model="typedColor"
            class="value"
            maxlength="7"
            autocomplete="off"
            spellcheck="false"
            :aria-label="t('club.colorValue')"
            :aria-invalid="!isColor(typedColor)"
            aria-describedby="club-color-hint"
            @input="typeColor"
            @change="isColor(typedColor) && saveColor(typedColor)"
          />
        </div>
        <div v-if="logoColors.length" class="line">
          <span class="muted">{{ t('club.fromLogo') }}</span>
          <button v-for="one in logoColors" :key="one.name" type="button" class="swatch" @click="saveColor(one.color)">
            <span :style="{ background: one.color }"></span>{{ t(`club.colors.${one.name}`) }}
          </button>
        </div>
        <p id="club-color-hint" class="hint" :class="{ invalid: !isColor(typedColor) }">
          {{ t(isColor(typedColor) ? (isReadableOnPaper(color) ? 'club.readable' : 'club.tooLight') : 'club.colorWrong') }}
        </p>
        <button v-if="!isProductColor" type="button" class="quiet" @click="saveColor(club.productColor)">{{ t('club.productColor') }}</button>
      </div>
    </div>
    <ListPreview class="preview" :club="name" :color="color" :logo="logo" />
  </div>
  <StatusMessage v-model="message" />
</template>

<style scoped>
.columns {
  display: flex;
  flex-wrap: wrap;
  gap: 1.5rem 2rem;
}
.fields {
  display: grid;
  flex: 1 1 18rem;
  align-content: start;
  gap: 1.25rem;
  min-width: 0;
}
.preview {
  flex: 1 1 22rem;
  min-width: 0;
}
label:not(.button) {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
#club-name {
  width: 100%;
}
.line {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.625rem;
  margin: 0.375rem 0;
}
/* White like paper, so that a dark logo can be seen in the dark design as well. */
.logo {
  display: grid;
  padding: 0.375rem;
  border: 1px solid var(--line);
  border-radius: 8px;
  background: #fff;
}
.logo img {
  max-width: 10rem;
  height: 3.5rem;
  object-fit: contain;
}
input[type='color'] {
  width: 3.5rem;
  padding: 0.1875rem;
}
.value {
  width: 7rem;
}
.swatch {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
}
.swatch span {
  width: 1.125rem;
  height: 1.125rem;
  border: 1px solid var(--muted);
  border-radius: 4px;
}
.quiet {
  padding: 0;
  text-align: left;
}
</style>
