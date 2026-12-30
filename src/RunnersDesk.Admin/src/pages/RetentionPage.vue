<script setup lang="ts">
/** How long backups are kept and how much space they may take. */
import { computed, nextTick, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { useBackups } from '../backups'
import { megabytes } from '../i18n'
import StatusMessage from '../StatusMessage.vue'

/** Answer of GET /api/backups/limits. */
interface Limits {
  keepDays: number
  maxMegabytes: number
  /** Largest values the server takes. */
  keepDaysLimit: number
  maxMegabytesLimit: number
  /** Set by the operator outside the settings file, so nothing can be changed here. */
  fixed: boolean
}

const { t, n } = useI18n()
const { overview } = useBackups()

const limits = ref<Limits | null>(null)
/** What the fields hold; text, so that an empty field stays empty instead of becoming 0. */
const input = reactive({ keepDays: '', maxMegabytes: '' })
/** Key of the text for what went wrong. */
const problem = ref<'' | 'loadFailed' | 'saveFailed' | 'Fixed' | 'SettingsFile'>('')
/** Shown after the first attempt to save, not while somebody is still typing. */
const checked = ref(false)
const message = ref('')

const used = computed(() => overview.value?.backups.reduce((sum, backup) => sum + backup.size, 0) ?? 0)

/** The two fields with the largest value each of them takes. */
const fields = computed(() =>
  limits.value
    ? ([
        { key: 'keepDays', largest: limits.value.keepDaysLimit },
        { key: 'maxMegabytes', largest: limits.value.maxMegabytesLimit },
      ] as const).map((field) => ({ ...field, valid: isWithin(input[field.key], field.largest) }))
    : [],
)

/** Whether the text is a whole number from 1 to the largest value. */
function isWithin(text: string, largest: number): boolean {
  return /^\d+$/.test(text.trim()) && Number(text) >= 1 && Number(text) <= largest
}

async function load(): Promise<void> {
  problem.value = ''
  try {
    const response = await fetch('/api/backups/limits')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    limits.value = (await response.json()) as Limits
    input.keepDays = String(limits.value.keepDays)
    input.maxMegabytes = String(limits.value.maxMegabytes)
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
  if (fields.value.some((field) => !field.valid)) return goToMistake()
  try {
    const response = await fetch('/api/backups/limits', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ keepDays: Number(input.keepDays), maxMegabytes: Number(input.maxMegabytes) }),
    })
    if (response.status === 409) problem.value = ((await response.json()) as { reason: 'Fixed' | 'SettingsFile' }).reason
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else message.value = t('retention.saved')
  } catch {
    problem.value = 'saveFailed'
  }
}
</script>

<template>
  <h1>{{ t('pages.retention.title') }}</h1>
  <p v-if="overview && !overview.supported">{{ t('backups.byOperator') }}</p>
  <template v-else>
    <p class="muted lead">{{ t('retention.lead') }}</p>
    <p v-if="problem" role="alert">{{ t(`retention.${problem}`) }}</p>
    <button v-if="problem === 'loadFailed'" type="button" @click="load">{{ t('retention.retry') }}</button>
    <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
    <form v-if="limits" ref="form" novalidate @submit.prevent="save">
      <div class="rows">
        <div v-for="field in fields" :key="field.key">
          <label :for="field.key"><strong>{{ t(`retention.${field.key}.label`) }}</strong></label>
          <span v-if="limits.fixed">{{ t(`retention.${field.key}.value`, { value: n(limits[field.key]) }) }}</span>
          <span v-else>
            <input
              :id="field.key"
              v-model="input[field.key]"
              type="text"
              inputmode="numeric"
              autocomplete="off"
              :aria-invalid="checked && !field.valid"
              :aria-describedby="`${field.key}-hint`"
            />
            {{ t(`retention.${field.key}.unit`) }}
          </span>
          <span :id="`${field.key}-hint`" class="hint" :class="checked && !field.valid ? 'invalid' : 'muted'">
            {{ checked && !field.valid ? t('retention.range', { largest: n(field.largest) }) : t(`retention.${field.key}.hint`) }}
          </span>
        </div>
        <div>
          <strong>{{ t('retention.used') }}</strong>
          <span>{{ t('backups.megabytes', { size: n(megabytes(used), 'size') }) }}</span>
        </div>
      </div>
      <p v-if="limits.fixed" class="muted">{{ t('retention.Fixed') }}</p>
      <template v-else>
        <p class="muted">{{ t('retention.applies') }}</p>
        <button type="submit" class="primary">{{ t('retention.save') }}</button>
      </template>
    </form>
    <StatusMessage v-model="message" />
  </template>
</template>

<style scoped>
input {
  width: 6.5rem;
  margin-right: 0.375rem;
  text-align: right;
}
input[aria-invalid='true'] {
  border: 2px solid var(--warning-text);
}
.hint {
  font-size: 0.875rem;
}
.invalid {
  color: var(--warning-text);
  font-weight: 600;
}
</style>
