<script setup lang="ts">
/** Shows a new key for the emergency. It counts only after its last characters were typed, so that it is really on paper. */
import { computed, onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from './AppIcon.vue'
import { copyText } from './clipboard'
import { send, useSession } from './session'

const { replacing = false } = defineProps<{
  /** The club has a confirmed key already, which counts until this one is confirmed. */
  replacing?: boolean
}>()
const emit = defineEmits<{
  /** The key counts now, and the session was asked for again. */
  confirmed: []
  /** The key was replaced elsewhere, and the session was asked for again. Load another one with {@link load} if it is needed. */
  outdated: []
}>()

const { t, d } = useI18n()
const { session, reload, warning } = useSession()

/** The key with hyphens as the server writes it; null while it is loading. */
const key = ref<string | null>(null)
const typed = ref('')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref<'' | 'wrong' | 'failed' | 'loadFailed'>('')

/** Two lines of groups are easier to compare with the paper than one long one. */
const lines = computed(() => {
  const groups = key.value?.split('-') ?? []
  return [groups.slice(0, 4), groups.slice(4)].map((line) => line.join(' '))
})
const today = d(Date.now(), 'date')

const shown = useTemplateRef('shown')
/** What became of copying. */
const copied = ref<'' | 'copied' | 'copyFailed'>('')
/** Copies the key, for people who keep it in a password manager. */
async function copy(): Promise<void> {
  const worked = await copyText(key.value ?? '', () => getSelection()?.selectAllChildren(shown.value!))
  copied.value = worked ? 'copied' : 'copyFailed'
}

/** Asks for the key. The server gives the same one to everybody in the club until somebody confirms it. */
async function load(): Promise<void> {
  problem.value = copied.value = ''
  try {
    const response = await send('POST', '/api/recovery-key')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    key.value = ((await response.json()) as { key: string }).key
  } catch {
    problem.value = 'loadFailed'
    // Somebody may have locked or signed out in another window.
    void reload()
  }
}
onMounted(load)
defineExpose({ load })

const print = () => window.print()

/** Saves the sheet as a text file, for people without a printer. */
function save(): void {
  const text = [t('recovery.sheetTitle', { club: session.value?.club }), d(Date.now(), 'date'), '', ...lines.value, '', t('recovery.sheetUse'), t('recovery.sheetKeep'), ''].join('\r\n')
  // The mark at the start tells older editors that it is UTF-8.
  const address = URL.createObjectURL(new Blob(['\uFEFF', text], { type: 'text/plain' }))
  const link = document.createElement('a')
  link.href = address
  link.download = t('recovery.fileName')
  link.click()
  URL.revokeObjectURL(address)
}

async function confirm(): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  // It is about an older sheet and must not stay when the current one is confirmed.
  warning.value = ''
  try {
    const response = await send('PUT', '/api/recovery-key', { key: key.value, lastCharacters: typed.value })
    if (response.status === 422) problem.value = 'wrong'
    else if (response.status === 409) {
      // The program was restarted since, somebody who has seen it was removed, or another one was confirmed. The message outlives
      // this page.
      warning.value = t(replacing ? 'recovery.unusable' : 'recovery.outdated')
      typed.value = ''
      await reload()
      emit('outdated')
    } else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      await reload()
      emit('confirmed')
    }
  } catch {
    problem.value = 'failed'
    void reload()
  }
  busy.value = false
}
</script>

<template>
  <p v-if="problem" role="alert">{{ t(`recovery.${problem}`) }}</p>
  <button v-if="problem === 'loadFailed'" type="button" @click="load">{{ t('recovery.retry') }}</button>
  <template v-if="key">
    <p ref="shown" class="key">{{ lines[0] }}<br />{{ lines[1] }}</p>
    <div class="form-actions">
      <button type="button" class="primary icon" @click="print"><AppIcon name="print" :size="18" />{{ t('recovery.print') }}</button>
      <button type="button" @click="save">{{ t('recovery.save') }}</button>
      <button type="button" class="copy" :aria-label="t('recovery.copy')" :title="t('recovery.copy')" @click="copy"><AppIcon name="copy" /></button>
    </div>
    <!-- Always there, so that a screen reader reads out what became of it. -->
    <p role="status" class="hint copied">{{ copied && t(`recovery.${copied}`) }}</p>
    <form class="stacked" @submit.prevent="confirm">
      <label for="last">{{ t('recovery.last') }}</label>
      <div class="check">
        <input id="last" v-model="typed" type="text" autocomplete="off" autocapitalize="characters" spellcheck="false" maxlength="12" aria-describedby="last-hint" required />
        <button type="submit" :disabled="busy">{{ t('recovery.done') }}</button>
      </div>
      <p id="last-hint" class="hint">{{ t('recovery.lastHint') }}</p>
    </form>
    <!-- Only on paper, and then nothing else. -->
    <section class="sheet">
      <h1>{{ t('recovery.sheetTitle', { club: session?.club }) }}</h1>
      <p>{{ today }}</p>
      <p class="key">{{ lines[0] }}<br />{{ lines[1] }}</p>
      <p>{{ t('recovery.sheetUse') }}</p>
      <p>{{ t('recovery.sheetKeep') }}</p>
    </section>
  </template>
</template>

<style scoped>
.key {
  margin: 0;
  padding: 0.75rem 1rem;
  border: 1px solid var(--line);
  border-radius: 10px;
  background: var(--surface);
  font: 600 1.375rem/1.7 ui-monospace, Consolas, monospace;
  letter-spacing: 0.04em;
  text-align: center;
}
.icon {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
}
.copy {
  display: grid;
  place-items: center;
  width: 44px;
  padding: 0;
}
.copied {
  margin: 0.5rem 0 0;
}
.check {
  display: flex;
  gap: 0.75rem;
}
.check input {
  width: 9rem;
  font-family: ui-monospace, Consolas, monospace;
  text-transform: uppercase;
}
.sheet {
  display: none;
}
@media print {
  .sheet {
    display: block;
  }
}
</style>

<style>
/* The sheet is deep inside the page; everything around it stays there but shows nothing. */
@media print {
  body:has(.sheet) * {
    visibility: hidden;
  }
  body .sheet,
  body .sheet * {
    visibility: visible;
  }
  body .sheet {
    position: absolute;
    inset: 0 0 auto;
    background: #fff;
    color: #000;
  }
  /* Also for people who use the dark design. */
  :root:has(.sheet) body {
    background: #fff;
  }
  body .sheet .key {
    border-color: #000;
    background: #fff;
  }
}
</style>
