<script setup lang="ts">
/** What the club wants for passwords, and whether a locked computer connects devices (A-112, A-113). */
import { computed, nextTick, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { characterKinds, send, useSession, type CharacterKind } from '../session'
import StatusMessage from '../StatusMessage.vue'

/** Answer of GET /api/sign-in-rules. */
interface Rules {
  minimumLength: number
  /** Limits of the server for {@link minimumLength}. */
  smallestMinimumLength: number
  largestMinimumLength: number
  requiredCharacters: CharacterKind[]
  /** Days after which people are asked for a new password; null for never. */
  maximumAgeDays: number | null
  /** Limits of the server for {@link maximumAgeDays}. */
  shortestMaximumAgeDays: number
  longestMaximumAgeDays: number
  /** A locked computer shows the code for connecting devices. */
  lockedMayConnect: boolean
}

/** What the field shows when the club switches the regular change on: rare enough to be bearable. */
const usualAgeDays = 365

const { t, n } = useI18n()
const { reload } = useSession()

const rules = ref<Rules | null>(null)
/** What the form holds; numbers as text, so that an empty field stays empty instead of becoming 0. */
const input = reactive({ length: '', characters: [] as CharacterKind[], changes: false, age: '', lockedMayConnect: true })
/** Key of the text for what went wrong. */
const problem = ref<'' | 'loadFailed' | 'saveFailed'>('')
/** Shown after the first attempt to save, not while somebody is still typing. */
const checked = ref(false)
const message = ref('')

/** Whether the text is a whole number within the limits. */
const isWithin = (text: string, smallest: number, largest: number) => /^\d+$/.test(text.trim()) && Number(text) >= smallest && Number(text) <= largest

const lengthValid = computed(() => !!rules.value && isWithin(input.length, rules.value.smallestMinimumLength, rules.value.largestMinimumLength))
/** Without the regular change the field is not there and its content does not matter. */
const ageValid = computed(
  () => !input.changes || (!!rules.value && isWithin(input.age, rules.value.shortestMaximumAgeDays, rules.value.longestMaximumAgeDays)),
)

async function load(): Promise<void> {
  problem.value = ''
  try {
    const response = await fetch('/api/sign-in-rules')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const loaded = (await response.json()) as Rules
    rules.value = loaded
    input.length = String(loaded.minimumLength)
    input.characters = loaded.requiredCharacters
    input.changes = loaded.maximumAgeDays !== null
    input.age = String(loaded.maximumAgeDays ?? usualAgeDays)
    input.lockedMayConnect = loaded.lockedMayConnect
  } catch {
    problem.value = 'loadFailed'
  }
}
onMounted(load)

const form = useTemplateRef('form')
/** Puts the cursor into the first wrong field; a screen reader then reads out what is wrong with it. */
async function goToMistake(): Promise<void> {
  // The marks follow `checked`.
  await nextTick()
  form.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
}

async function save(): Promise<void> {
  checked.value = true
  message.value = problem.value = ''
  if (!lengthValid.value || !ageValid.value) return goToMistake()
  try {
    const response = await send('PUT', '/api/sign-in-rules', {
      minimumLength: Number(input.length),
      requiredCharacters: input.characters,
      maximumAgeDays: input.changes ? Number(input.age) : null,
      lockedMayConnect: input.lockedMayConnect,
    })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    message.value = t('rules.saved')
    // The field for a new password in the menu follows the rules.
    void reload()
  } catch {
    problem.value = 'saveFailed'
  }
}
</script>

<template>
  <h1>{{ t('pages.rules.title') }}</h1>
  <p class="muted lead">{{ t('rules.lead') }}</p>
  <p v-if="problem" role="alert">{{ t(`rules.${problem}`) }}</p>
  <button v-if="problem === 'loadFailed'" type="button" @click="load">{{ t('rules.retry') }}</button>
  <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
  <form v-if="rules" ref="form" novalidate @submit.prevent="save">
    <h2>{{ t('rules.passwords') }}</h2>
    <div class="rows">
      <div>
        <label for="minimum-length"><strong>{{ t('rules.length') }}</strong></label>
        <span>
          <input id="minimum-length" v-model="input.length" type="text" inputmode="numeric" autocomplete="off" :aria-invalid="checked && !lengthValid" aria-describedby="length-hint" />
          {{ t('rules.characters') }}
        </span>
        <span id="length-hint" class="hint" :class="{ invalid: checked && !lengthValid }">{{
          t(checked && !lengthValid ? 'rules.range' : 'rules.lengthHint', { smallest: n(rules.smallestMinimumLength), largest: n(rules.largestMinimumLength) })
        }}</span>
      </div>
      <div role="group" aria-labelledby="kinds-label" aria-describedby="kinds-hint">
        <strong id="kinds-label">{{ t('rules.kinds') }}</strong>
        <div>
          <label v-for="kind in characterKinds" :key="kind" class="check"><input v-model="input.characters" type="checkbox" :value="kind" />{{ t(`rules.kind.${kind}`) }}</label>
          <p id="kinds-hint" class="hint">{{ t('rules.kindsHint') }}</p>
        </div>
      </div>
      <div>
        <strong id="change-label">{{ t('rules.change') }}</strong>
        <div>
          <label class="check"><input id="changes" v-model="input.changes" type="checkbox" aria-describedby="change-hint" />{{ t('rules.changeLabel') }}</label>
          <p v-if="input.changes" class="age">
            <label for="age">{{ t('rules.age') }}</label>
            <input id="age" v-model="input.age" type="text" inputmode="numeric" autocomplete="off" :aria-invalid="checked && !ageValid" aria-describedby="age-hint" />
            {{ t('rules.days') }}
          </p>
          <p v-if="input.changes && checked && !ageValid" id="age-hint" class="hint invalid">
            {{ t('rules.range', { smallest: n(rules.shortestMaximumAgeDays), largest: n(rules.longestMaximumAgeDays) }) }}
          </p>
          <p id="change-hint" class="hint">{{ t('rules.changeHint') }}</p>
        </div>
      </div>
    </div>
    <p class="muted">{{ t('rules.applies') }}</p>
    <h2>{{ t('rules.locked') }}</h2>
    <label class="check"><input id="locked-may-connect" v-model="input.lockedMayConnect" type="checkbox" aria-describedby="connect-hint" />{{ t('rules.connect') }}</label>
    <p id="connect-hint" class="hint">{{ t('rules.connectHint') }}</p>
    <p v-if="!input.lockedMayConnect" class="note">{{ t('rules.oldCode') }}</p>
    <div class="form-actions"><button type="submit" class="primary">{{ t('rules.save') }}</button></div>
  </form>
  <StatusMessage v-model="message" />
</template>

<style scoped>
input[type='text'] {
  width: 5rem;
  margin-right: 0.375rem;
  text-align: right;
}
input[aria-invalid='true'] {
  border: 2px solid var(--warning-text);
}
.check {
  display: flex;
  align-items: center;
  gap: 0.625rem;
  min-height: 36px;
}
.check input {
  flex: none;
  width: 20px;
  min-height: 20px;
  margin: 0;
}
.age {
  margin: 0.25rem 0;
}
.age label {
  margin-right: 0.375rem;
}
/* These two are taller than one line; their names stand next to the first one. */
.rows > [role='group'],
.rows > div:last-child {
  align-items: start;
}
.rows > div > strong {
  min-height: 36px;
  align-content: center;
}
/* The second column holds the explanations, so it needs the whole width. */
.rows > [role='group'] > div,
.rows > div:last-child > div {
  grid-column: 2 / -1;
}
.hint {
  max-width: 42rem;
}
.invalid {
  color: var(--warning-text);
  font-weight: 600;
}
@media (max-width: 720px) {
  .rows > [role='group'] > div,
  .rows > div:last-child > div {
    grid-column: auto;
  }
}
</style>
