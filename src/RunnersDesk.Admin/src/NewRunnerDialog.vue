<script setup lang="ts">
/** Asks for the name of a new person. Everything else follows on the page of that person. */
import { computed, nextTick, reactive, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { possibleDuplicates, type RunnerSummary } from './runners'
import { send } from './session'

/** Component props. */
const props = defineProps<{
  /** Everybody the club has, to notice that somebody is there already. */
  known: readonly RunnerSummary[]
}>()
/** Sent with the id of the new person. */
const emit = defineEmits<{ created: [id: string] }>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const form = useTemplateRef('form')
const input = reactive({ firstName: '', lastName: '', birth: '' })
/** Shown after the first attempt, not while somebody is still typing. */
const checked = ref(false)
/** The text the server could not read as year or date of birth. */
const unreadBirth = ref<string | null>(null)
const failed = ref(false)
const busy = ref(false)

const invalid = computed(() => ({
  firstName: checked.value && !input.firstName.trim(),
  lastName: checked.value && !input.lastName.trim(),
  birth: unreadBirth.value !== null && unreadBirth.value === input.birth,
}))
/** People who could be the one that is being typed. */
const duplicates = computed(() => {
  // Four digits in a row are the year, in a date as well. A short year such as "87" is only understood by the server, so nobody is ruled out by it.
  const year = /\d{4}/.exec(input.birth)?.[0]
  return possibleDuplicates(props.known, input.firstName, input.lastName, year ? Number(year) : null).map((runner) => ({
    id: runner.id,
    // For example "Anna Muster, 1987, SV Musterdorf"; what is unknown is left out.
    text: [`${runner.firstName} ${runner.lastName}`, runner.birthYear, runner.club ?? runner.town].filter(Boolean).join(', '),
  }))
})

/** Opens the dialog with empty fields. */
function open(): void {
  Object.assign(input, { firstName: '', lastName: '', birth: '' })
  checked.value = failed.value = false
  unreadBirth.value = null
  dialog.value?.showModal()
}
defineExpose({ open })

/** Puts the cursor into the first field that is marked as wrong. */
async function focusInvalid(): Promise<void> {
  // The marks appear in the page only after Vue has drawn it again.
  await nextTick()
  form.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
}

/** Checks the fields and sends them. */
async function create(): Promise<void> {
  if (busy.value) return
  checked.value = true
  failed.value = false
  if (!input.firstName.trim() || !input.lastName.trim()) return focusInvalid()

  busy.value = true
  const typed = { ...input }
  try {
    const response = await send('POST', '/api/runners', typed)
    if (response.status === 422) {
      unreadBirth.value = typed.birth
      await focusInvalid()
    } else if (response.ok) {
      const { id } = (await response.json()) as { id: string }
      dialog.value?.close()
      emit('created', id)
    } else throw new Error(`HTTP ${response.status}`)
  } catch {
    failed.value = true
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="new-runner-title">
    <h2 id="new-runner-title">{{ t('runners.new') }}</h2>
    <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
    <form ref="form" class="stacked" novalidate autocomplete="off" @submit.prevent="create">
      <p v-if="failed" role="alert">{{ t('prepare.saveFailed') }}</p>
      <label for="new-first">{{ t('registrations.firstName') }}</label>
      <input
        id="new-first"
        v-model="input.firstName"
        type="text"
        autocomplete="off"
        maxlength="200"
        autofocus
        :aria-invalid="invalid.firstName"
        :aria-describedby="invalid.firstName ? 'new-first-hint' : undefined"
      />
      <p v-if="invalid.firstName" id="new-first-hint" class="hint invalid">{{ t('registrations.firstNameMissing') }}</p>
      <label for="new-last">{{ t('registrations.lastName') }}</label>
      <input
        id="new-last"
        v-model="input.lastName"
        type="text"
        autocomplete="off"
        maxlength="200"
        :aria-invalid="invalid.lastName"
        :aria-describedby="invalid.lastName ? 'new-last-hint' : undefined"
      />
      <p v-if="invalid.lastName" id="new-last-hint" class="hint invalid">{{ t('registrations.lastNameMissing') }}</p>
      <label for="new-birth">{{ t('registrations.birth') }}</label>
      <input
        id="new-birth"
        v-model="input.birth"
        type="text"
        autocomplete="off"
        maxlength="40"
        :aria-invalid="invalid.birth"
        aria-describedby="new-birth-hint"
      />
      <p id="new-birth-hint" class="hint" :class="{ invalid: invalid.birth }">
        {{ t(invalid.birth ? 'registrations.birthInvalid' : 'registrations.birthHint') }}
      </p>
      <!-- Always there, so that a screen reader reads out what appears in it. -->
      <div role="status">
        <div v-if="duplicates.length" class="note">
          <strong>{{ t('runners.alreadyThere') }}</strong>
          <p v-for="runner in duplicates" :key="runner.id">
            <RouterLink :to="`/runners/${runner.id}`">{{ runner.text }}</RouterLink>
          </p>
        </div>
      </div>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t('runners.create') }}</button>
        <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>

<style scoped>
.note {
  margin-top: 0.875rem;
}
.note p {
  margin: 0.25rem 0 0;
  overflow-wrap: anywhere;
}
</style>
