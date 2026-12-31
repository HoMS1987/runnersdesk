<script setup lang="ts">
/** Changes a registration, or removes it after a question that says what gets lost. */
import { computed, nextTick, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Race } from './events'
import RegistrationForm from './RegistrationForm.vue'
import { emptyInput, fullName, inputOf, refusalOf, type Refusal, type Registration } from './registrations'

/** Component props. */
const props = defineProps<{
  /** The races of the event. */
  races: readonly Race[]
  /** All registrations of the event. */
  registrations: readonly Registration[]
  /** Address of the registrations. */
  address: string
}>()
const emit = defineEmits<{
  /** Stored or removed, with the message about it. */
  changed: [message: string, removed: boolean]
  /** The server knows more than this page. */
  outdated: []
}>()

const { t, locale } = useI18n()
const dialog = useTemplateRef('dialog')
const cancel = useTemplateRef('cancel')
/** The registration as it was when the dialog opened; null while it is closed. */
const registration = ref<Registration | null>(null)
const input = ref(emptyInput())
/** The question whether to remove it, instead of the fields. */
const asking = ref(false)
const problem = ref('')
const busy = ref(false)

/** The person in a sentence, also after it was deleted. */
const name = computed(() => (registration.value?.firstName ? fullName(registration.value) : t('registrations.deletedPerson')))
const raceName = computed(() => props.races.find((race) => race.id === registration.value?.raceId)?.name ?? '')

/** Opens the dialog. Of a deleted person there is nothing to change, so only the question is left. */
function open(changed: Registration): void {
  registration.value = { ...changed }
  input.value = inputOf(changed, locale.value)
  problem.value = ''
  asking.value = false
  dialog.value?.showModal()
  if (changed.firstName === null) void ask()
}
defineExpose({ open })

/** Shows the question whether to remove the registration. */
async function ask(): Promise<void> {
  asking.value = true
  await nextTick()
  // So that Enter by habit removes nothing.
  cancel.value?.focus()
}

/** Closes the dialog after the form has stored the change. */
function saved(): void {
  const text = t('registrations.saved', { name: fullName(input.value) })
  dialog.value?.close()
  emit('changed', text, false)
}

/** Removes the registration after somebody has confirmed the question. */
async function remove(): Promise<void> {
  if (busy.value) return
  const { id, hasTime } = registration.value!
  busy.value = true
  problem.value = ''
  try {
    // Tells the server that the question has warned about the time.
    const warned = hasTime ? '?withTime=true' : ''
    const response = await fetch(`${props.address}/${id}${warned}`, { method: 'DELETE' })
    const refusal: Refusal | null = await refusalOf(response)
    if (refusal === 'HasTime') {
      // A time has arrived since. Now the question names it, and somebody can decide again.
      registration.value!.hasTime = true
      emit('outdated')
      void ask()
    } else if (refusal && refusal !== 'Unknown') {
      problem.value = `registrations.refused.${refusal}`
      emit('outdated')
    } else {
      // Unknown: somebody else was faster, and it is gone as wanted.
      const text = t('registrations.removed', { name: name.value })
      dialog.value?.close()
      emit('changed', text, true)
    }
  } catch {
    problem.value = 'registrations.removeFailed'
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="registration-title" @close="registration = null">
    <template v-if="registration && asking">
      <h2 id="registration-title">{{ t('registrations.remove.title', { name }) }}</h2>
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <p v-if="registration.hasTime" class="note"><strong>{{ t('registrations.remove.time') }}</strong> {{ t('registrations.remove.timeHint') }}</p>
      <p>{{ t('registrations.remove.effect', { name, race: raceName }) }}</p>
      <p v-if="registration.firstName !== null">
        {{ t(registration.deletesPerson ? 'registrations.remove.withPerson' : 'registrations.remove.personStays') }}
      </p>
      <div class="form-actions">
        <button type="button" class="primary" :disabled="busy" @click="remove">{{ t('registrations.remove.confirm') }}</button>
        <button ref="cancel" type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </template>
    <template v-else-if="registration">
      <h2 id="registration-title">{{ t('prepare.changeOne', { name }) }}</h2>
      <RegistrationForm
        v-model="input"
        :races="races"
        :registrations="registrations"
        :address="address"
        :changed="registration"
        @saved="saved"
        @refused="emit('outdated')"
      >
        <template #actions="{ busy: saving }">
          <button type="submit" class="primary" :disabled="saving">{{ t('prepare.save') }}</button>
          <button type="button" @click="dialog?.close()">{{ t('frame.cancel') }}</button>
          <button type="button" class="quiet remove" :disabled="saving" @click="ask">{{ t('registrations.remove.open') }}</button>
        </template>
      </RegistrationForm>
    </template>
  </dialog>
</template>

<style scoped>
.remove {
  margin-left: auto;
}
</style>
