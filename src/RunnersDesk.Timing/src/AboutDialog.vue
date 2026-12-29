<script setup lang="ts">
/**
 * The dialog "Über RunnersDesk": version, licence and the way to the source code, which the AGPL (section 13) wants every
 * user to find. It opens only when somebody asks for it. The licence and the libraries come with the program, so
 * they can also be read without internet (docs/oberflaeche.md, "Hilfe").
 * Timing goes on behind it: it neither stops the sender nor waits for the server.
 */
import { nextTick, onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import BrandMark from './BrandMark.vue'
import { apiUrl, isNativeApp } from './timing/serverAddress'

/** Content of libraries.json; build/web/about.mts writes it. Libraries share texts, so they name positions in the list of texts. */
interface LibraryList {
  /** Copyright notices, licences and notices of third parties. */
  texts: string[]
  /** The delivered libraries by name; `license` is an SPDX identifier. */
  libraries: { name: string; version: string; license: string; texts: number[] }[]
}

const props = defineProps<{
  /** Address of the server: empty in the browser, null in the Android app as long as it has none. */
  serverBase: string | null
}>()

const { t } = useI18n()
const version = __APP_VERSION__
const sourceUrl = __SOURCE_URL__

const dialog = useTemplateRef('dialog')
const heading = useTemplateRef('heading')
/** What the dialog shows. */
const view = ref<'about' | 'license' | 'libraries'>('about')
/** The licence, or null while it is loading. */
const license = ref<string | null>(null)
/** The libraries, or null while they are loading. */
const list = ref<LibraryList | null>(null)
/** True if a file could not be loaded. */
const failed = ref(false)
/** Positions of the libraries that were opened. Their texts are long, so the page gets them only then. */
const opened = ref(new Set<number>())
/** Version of the server; null if it is unknown, which is normal without a connection and no error. */
const serverVersion = ref<string | null>(null)

/** Asks the server for its version. */
async function loadServerVersion(): Promise<void> {
  serverVersion.value = null
  if (props.serverBase === null) return
  try {
    const response = await fetch(apiUrl(props.serverBase, '/api/status'))
    if (response.ok) serverVersion.value = ((await response.json()) as { version: string }).version
  } catch {
    // Out of reach: the line stays away.
  }
}

/** Opens the dialog with its first view. The browser gives the focus back to the button when it closes. */
function open(): void {
  // Not when it closes: the browser tells that only some time later, when the dialog may be open again.
  view.value = 'about'
  opened.value.clear()
  dialog.value?.showModal()
  void loadServerVersion()
}
defineExpose({ open })

/**
 * Closes the dialog after a click next to it, for browsers that do not know `closedby` (Safari before 27.3).
 * @param event The click. One on the backdrop has the dialog as its target, one on the edge of the dialog as well.
 */
function onClick(event: MouseEvent): void {
  const element = dialog.value
  if (!element || event.target !== element || 'closedBy' in (element as object)) return
  const { left, right, top, bottom } = element.getBoundingClientRect()
  if (event.clientX < left || event.clientX > right || event.clientY < top || event.clientY > bottom) element.close()
}

/**
 * Loads a file that was built with the app.
 * @param name Name of the file.
 */
async function load(name: string): Promise<Response> {
  const response = await fetch(import.meta.env.BASE_URL + name)
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  return response
}

/** Loads the licence unless it is there already. */
async function loadLicense(): Promise<void> {
  license.value ??= await (await load('license.txt')).text()
}

/** Loads the list of libraries unless it is there already. */
async function loadLibraries(): Promise<void> {
  list.value ??= (await (await load('libraries.json')).json()) as LibraryList
}

// Both files are fetched at once, while the server is certainly in reach. The service worker keeps them only for the next
// start: it does not serve the page that installed it, and over plain HTTP in the local network there is none at all.
onMounted(() => {
  // The Android app carries them in its package.
  if (isNativeApp()) return
  // A failure does not matter here; opening the text tries again.
  loadLicense().catch(() => {})
  loadLibraries().catch(() => {})
})

/**
 * Shows the licence or the libraries, and loads them if that has not worked before.
 * @param next What to show.
 */
async function show(next: 'license' | 'libraries'): Promise<void> {
  view.value = next
  failed.value = false
  // The button that was pressed is gone, so the focus moves to the new content.
  await nextTick()
  heading.value?.focus()
  try {
    await (next === 'license' ? loadLicense() : loadLibraries())
  } catch {
    failed.value = true
  }
}

/** Goes back to the first view, with the focus on the button that led away from it. */
async function back(): Promise<void> {
  const from = view.value
  view.value = 'about'
  await nextTick()
  dialog.value?.querySelector<HTMLElement>(`[data-view="${from}"]`)?.focus()
}

/** Splits a text at its empty lines, so that narrow windows can wrap each paragraph anew. */
const paragraphs = (text: string): string[] => text.split(/\n\s*\n/).filter((part) => part.trim())
</script>

<template>
  <!-- closedby: one tap next to the dialog closes it as well; onClick does it where the browser does not know that. -->
  <dialog ref="dialog" class="about" :class="{ reading: view !== 'about' }" closedby="any" :aria-label="t('about.title')" @click="onClick">
    <template v-if="view === 'about'">
      <div class="name">
        <BrandMark class="mark" />
        <div>
          <h2>RunnersDesk</h2>
          <p class="muted">{{ t('about.version', { version }) }}</p>
          <p v-if="serverVersion" class="muted server-version">{{ t('about.server', { version: serverVersion }) }}</p>
        </div>
      </div>
      <div class="terms">
        <p>{{ t('about.copyright') }}</p>
        <p>{{ t('about.licence') }}</p>
        <p class="muted">{{ t('about.brand') }}</p>
      </div>
      <div class="links">
        <a :href="sourceUrl" target="_blank" rel="noopener"><AppIcon name="external" :size="18" />{{ t('about.source') }}</a>
        <button type="button" data-view="license" @click="show('license')"><AppIcon name="document" :size="18" />{{ t('about.license') }}</button>
        <button type="button" data-view="libraries" @click="show('libraries')"><AppIcon name="list" :size="18" />{{ t('about.libraries') }}</button>
      </div>
    </template>
    <template v-else>
      <h2 ref="heading" tabindex="-1">{{ t(`about.${view}`) }}</h2>
      <!-- Reachable with the Tab key, because without a mouse that is the only way to scroll. -->
      <div class="text" tabindex="0" role="region" :aria-label="t(`about.${view}`)">
        <p v-if="failed" role="alert">{{ t('about.failed') }}</p>
        <template v-else-if="view === 'license'">
          <p v-for="(part, i) in paragraphs(license ?? '')" :key="i">{{ part }}</p>
        </template>
        <template v-else>
          <details v-for="(library, i) in list?.libraries" :key="i" @toggle="opened.add(i)">
            <summary>
              <strong>{{ library.name }}</strong> {{ library.version }} <span class="muted">{{ library.license }}</span>
            </summary>
            <template v-if="opened.has(i)">
              <template v-for="position in library.texts" :key="position">
                <p v-for="(part, j) in paragraphs(list!.texts[position]!)" :key="j">{{ part }}</p>
              </template>
            </template>
          </details>
        </template>
      </div>
    </template>
    <div class="actions">
      <button v-if="view !== 'about'" type="button" @click="back">{{ t('about.back') }}</button>
      <button type="button" class="primary" autofocus @click="dialog?.close()">{{ t('about.close') }}</button>
    </div>
  </dialog>
</template>

<style scoped>
dialog {
  box-sizing: border-box;
  width: min(480px, calc(100vw - 2rem));
  max-height: calc(100dvh - 2rem);
  padding: 1.5rem;
  border: 1px solid var(--line);
  border-radius: 14px;
  background: var(--raised);
  color: var(--text);
  box-shadow: var(--shadow);
  font-size: 0.9375rem;
}
/* Only while it is open; otherwise the closed dialog would be visible. */
dialog[open] {
  display: flex;
  flex-direction: column;
  gap: 1.125rem;
}
dialog::backdrop {
  background: rgb(8 10 16 / 50%);
}
/* Room for the lines of a licence, which are about 80 characters long. */
.reading {
  width: min(640px, calc(100vw - 2rem));
}
h2,
p {
  margin: 0;
}
h2 {
  font-size: 1.375rem;
  font-weight: 750;
  line-height: 1.2;
}
/* It gets the focus only from the script. */
h2:focus {
  outline: none;
}
.muted {
  color: var(--muted);
}
:focus-visible {
  outline: 3px solid var(--accent);
  outline-offset: 2px;
}
.actions button {
  min-height: 44px;
  padding: 0 1.125rem;
  border: 1px solid var(--muted);
  border-radius: 8px;
  background: none;
  color: var(--text);
  font: inherit;
  font-weight: 600;
}
.actions .primary {
  border-color: var(--primary);
  background: var(--primary);
  color: var(--on-primary);
}
[role='alert'] {
  padding: 0.625rem 0.75rem;
  border-radius: 8px;
  background: var(--warning-surface);
  color: var(--warning-text);
}
.name {
  display: flex;
  align-items: center;
  gap: 0.875rem;
}
.mark {
  flex: none;
  width: 56px;
  height: 56px;
}
.terms,
.links {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
}
.links a,
.links button {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  box-sizing: border-box;
  min-height: 44px;
  padding: 0 0.875rem;
  border: 0;
  border-radius: 8px;
  background: var(--raised-button);
  color: var(--text);
  font: inherit;
  font-weight: 600;
  text-align: left;
  text-decoration: none;
  cursor: pointer;
}
.links a:hover,
.links button:hover {
  filter: brightness(0.95);
}
/* Only the text scrolls, so that the buttons below stay in reach. */
.text {
  overflow: auto;
  overflow-wrap: anywhere;
  overscroll-behavior: contain;
}
.text p {
  margin: 0 0 0.75rem;
  white-space: pre-line;
}
summary {
  padding: 0.75rem 0;
  cursor: pointer;
}
details {
  border-bottom: 1px solid var(--line);
}
.actions {
  display: flex;
  justify-content: flex-end;
  gap: 0.625rem;
}
.primary {
  min-width: 120px;
}
/* The lines of the licences are too long here; wrapping them as they are would leave every second one half empty. */
@media (max-width: 680px) {
  dialog {
    padding: 1.125rem;
  }
  .text p {
    white-space: normal;
  }
}
</style>
