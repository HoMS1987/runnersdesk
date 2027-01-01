<script setup lang="ts">
/** The fields of a registration, for typing a new one and for changing one. Only race and name are needed. */
import { computed, nextTick, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Race } from './events'
import { fullName, genders, isNumberOrEmpty, refusalOf, type Refusal, type Registration, type RegistrationInput } from './registrations'
import { send } from './session'

/** Component props. */
const props = defineProps<{
  /** The races of the event. */
  races: readonly Race[]
  /** All registrations of the event: for the owner of a start number and the names of the clubs. */
  registrations: readonly Registration[]
  /** Address for new registrations. */
  address: string
  /** The registration that is changed; without it, a new one is stored. */
  changed?: Registration
}>()
const input = defineModel<RegistrationInput>({ required: true })
const emit = defineEmits<{
  /** Stored. `button` is what the page passed to `save`. */
  saved: [button: string]
  /** The server knows more than this page. */
  refused: [reason: Refusal]
}>()
defineSlots<{
  /** Below the fields. */
  hints: () => unknown
  /** The buttons. One without `type="button"` is also pressed by Enter. */
  actions: (props: { busy: boolean; save: (button: string) => void }) => unknown
}>()

const { t } = useI18n()
const form = useTemplateRef('form')
/** Shown after the first attempt, not while somebody is still typing. */
const checked = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')
/** The text the server could not read as year or date of birth. */
const unreadBirth = ref<string | null>(null)
/** The start number when somebody last left its field, so that nothing flickers on the way from 4 to 48. */
const leftNumber = ref('')
const busy = ref(false)

const invalid = computed(() => ({
  race: checked.value && !input.value.raceId,
  firstName: checked.value && !input.value.firstName.trim(),
  lastName: checked.value && !input.value.lastName.trim(),
  birth: unreadBirth.value !== null && unreadBirth.value === input.value.birth,
  number: (checked.value || leftNumber.value === input.value.number) && !isNumberOrEmpty(input.value.number),
}))
/** The person has a time and is about to go to another race. */
const takesTimeAlong = computed(() => props.changed?.hasTime === true && input.value.raceId !== props.changed.raceId)
/** Id of the text that belongs to the race; undefined if there is none. */
const raceHintId = computed(() => {
  if (invalid.value.race) return 'registration-race-hint'
  return takesTimeAlong.value ? 'registration-race-time' : undefined
})
/** Who else has the typed start number. */
const owner = computed(() => {
  const text = input.value.number.trim()
  const stillTyping = leftNumber.value !== input.value.number
  if (!text || stillTyping || !isNumberOrEmpty(text)) return undefined
  return props.registrations.find((r) => r.number === Number(text) && r.id !== props.changed?.id)
})
/** What is wrong with the start number; empty if nothing is. */
const numberHint = computed(() => {
  if (invalid.value.number) return t('registrations.numberInvalid')
  if (!owner.value) return ''
  // A deleted person keeps the number but has no name to show.
  if (owner.value.firstName === null) return t('registrations.refused.NumberTaken')
  return t('registrations.numberTaken', { number: owner.value.number!, name: fullName(owner.value) })
})
/** The clubs of this event, so that the same one is not written in two ways. */
const clubs = computed(() => [...new Set(props.registrations.flatMap((r) => r.club ?? []))].sort((a, b) => a.localeCompare(b)))

// Only when the whole object is replaced, not on every letter: then it is another registration, and what was wrong with the last one does not matter
// any more.
watch(input, reset)
/** Forgets what was wrong with the last registration. */
function reset(): void {
  checked.value = false
  problem.value = ''
  unreadBirth.value = null
  leftNumber.value = ''
}
defineExpose({ reset })

/** Puts the cursor into the first field that is marked as wrong. */
async function focusInvalid(): Promise<void> {
  // The marks appear in the page only after Vue has drawn it again.
  await nextTick()
  form.value?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
}

/**
 * Checks the fields and sends them.
 * @param button Handed on to `saved`, to tell apart the ways to save.
 */
async function save(button = ''): Promise<void> {
  if (busy.value) return
  checked.value = true
  problem.value = ''
  leftNumber.value = input.value.number
  const { raceId, firstName, lastName, birth, gender, number, club, town, agreed } = input.value
  const complete = raceId && firstName.trim() && lastName.trim()
  if (!complete || !isNumberOrEmpty(number)) return focusInvalid()

  busy.value = true
  const body = {
    raceId,
    firstName,
    lastName,
    birth,
    gender: gender || null,
    number: number.trim() ? Number(number) : null,
    club,
    town,
    // The server ignores it for a new registration.
    version: props.changed?.version ?? 0,
    // Only a new registration has the box.
    ...(props.changed ? {} : { agreed }),
  }
  try {
    const response = props.changed
      ? await send('PUT', `${props.address}/${props.changed.id}`, body)
      : await send('POST', props.address, body)
    const refusal = await refusalOf(response)
    if (refusal === 'Birth') {
      unreadBirth.value = birth
      await focusInvalid()
    } else if (refusal) {
      problem.value = `registrations.refused.${refusal}`
      emit('refused', refusal)
    } else {
      emit('saved', button)
    }
  } catch {
    problem.value = 'prepare.saveFailed'
  }
  busy.value = false
}
</script>

<template>
  <!-- Checked here and not by the browser, whose messages come in its own language and wording. -->
  <form ref="form" novalidate autocomplete="off" @submit.prevent="save()">
    <p v-if="problem" role="alert">{{ t(problem) }}</p>
    <div class="fields">
      <div class="whole">
        <label for="registration-race">{{ t('registrations.race') }}</label>
        <select
          id="registration-race"
          v-model="input.raceId"
          :aria-invalid="invalid.race"
          :aria-describedby="raceHintId"
        >
          <option value="" disabled>{{ t('registrations.chooseRace') }}</option>
          <option v-for="race in races" :key="race.id" :value="race.id">{{ race.name }}</option>
        </select>
        <p v-if="invalid.race" id="registration-race-hint" class="hint invalid">{{ t('registrations.raceMissing') }}</p>
        <!-- Always there, because it has to be read out after another race was chosen. -->
        <p id="registration-race-time" class="hint" aria-live="polite">{{ takesTimeAlong ? t('registrations.timeStays') : '' }}</p>
      </div>
      <div>
        <label for="registration-first">{{ t('registrations.firstName') }}</label>
        <input
          id="registration-first"
          v-model="input.firstName"
          type="text"
          autocomplete="off"
          maxlength="200"
          :aria-invalid="invalid.firstName"
          :aria-describedby="invalid.firstName ? 'registration-first-hint' : undefined"
        />
        <p v-if="invalid.firstName" id="registration-first-hint" class="hint invalid">{{ t('registrations.firstNameMissing') }}</p>
      </div>
      <div>
        <label for="registration-last">{{ t('registrations.lastName') }}</label>
        <input
          id="registration-last"
          v-model="input.lastName"
          type="text"
          autocomplete="off"
          maxlength="200"
          :aria-invalid="invalid.lastName"
          :aria-describedby="invalid.lastName ? 'registration-last-hint' : undefined"
        />
        <p v-if="invalid.lastName" id="registration-last-hint" class="hint invalid">{{ t('registrations.lastNameMissing') }}</p>
      </div>
      <slot name="hints" />
      <div>
        <label for="registration-birth">{{ t('registrations.birth') }}</label>
        <input
          id="registration-birth"
          v-model="input.birth"
          type="text"
          autocomplete="off"
          maxlength="40"
          :aria-invalid="invalid.birth"
          aria-describedby="registration-birth-hint"
        />
        <p id="registration-birth-hint" class="hint" :class="{ invalid: invalid.birth }">
          {{ t(invalid.birth ? 'registrations.birthInvalid' : 'registrations.birthHint') }}
        </p>
      </div>
      <div>
        <label for="registration-gender">{{ t('registrations.gender') }}</label>
        <select id="registration-gender" v-model="input.gender">
          <option value="">{{ t('registrations.genders.none') }}</option>
          <option v-for="gender in genders" :key="gender" :value="gender">{{ t(`registrations.genders.${gender}`) }}</option>
        </select>
      </div>
      <div>
        <label for="registration-club">{{ t('registrations.club') }}</label>
        <input id="registration-club" v-model="input.club" type="text" autocomplete="off" maxlength="200" list="registration-clubs" />
        <datalist id="registration-clubs"><option v-for="club in clubs" :key="club" :value="club" /></datalist>
      </div>
      <div>
        <label for="registration-town">{{ t('registrations.town') }}</label>
        <input id="registration-town" v-model="input.town" type="text" autocomplete="off" maxlength="200" />
      </div>
      <div>
        <label for="registration-number">{{ t('registrations.number') }}</label>
        <input
          id="registration-number"
          v-model="input.number"
          type="text"
          inputmode="numeric"
          autocomplete="off"
          maxlength="9"
          :aria-invalid="numberHint !== ''"
          aria-describedby="registration-number-hint"
          @change="leftNumber = input.number"
        />
        <!-- Always there, because it has to be read out after the field was left. -->
        <p id="registration-number-hint" class="hint invalid" aria-live="polite">{{ numberHint }}</p>
      </div>
      <!-- For somebody who is registered already, the page of the person has it. -->
      <div v-if="!changed" class="whole tick">
        <input id="registration-agreed" v-model="input.agreed" type="checkbox" aria-describedby="registration-agreed-hint" />
        <div>
          <label for="registration-agreed">{{ t('runners.fields.agreed') }}</label>
          <p id="registration-agreed-hint" class="hint">{{ t('registrations.agreedHint') }}</p>
        </div>
      </div>
    </div>
    <div class="form-actions"><slot name="actions" :busy="busy" :save="save" /></div>
  </form>
</template>

<style scoped>
.fields {
  display: grid;
  /* Two in a row, one in a narrow window. */
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 14rem), 1fr));
  gap: 0.875rem 1rem;
}
.fields > :deep(div) {
  min-width: 0;
}
.fields > :deep(.whole) {
  grid-column: 1 / -1;
}
label {
  display: block;
  margin-bottom: 0.3rem;
  font-weight: 650;
}
.fields :is(input:not([type='checkbox']), select) {
  width: 100%;
}
select[aria-invalid='true'] {
  border: 2px solid var(--warning-text);
}
</style>
