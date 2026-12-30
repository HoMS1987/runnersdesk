<script setup lang="ts">
/** "Passwort vergessen?": a new link from somebody who runs the club, or the key for the emergency. */
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import EntryCard from '../EntryCard.vue'
import NewPasswordField from '../NewPasswordField.vue'
import { refusal, send, useSession } from '../session'

const { t } = useI18n()
const router = useRouter()
const { session, reload } = useSession()

/** The key as typed. */
const key = ref('')
/** The people who run the club; null until the key was right. */
const administrators = ref<{ id: string; name: string }[] | null>(null)
/** Whose password is replaced. */
const userId = ref('')
const password = ref('')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')

/**
 * Sends the key.
 * @param method POST asks who can be chosen, PUT saves the new password.
 * @param body What goes with the key.
 * @param done What follows if it has worked.
 */
async function request(method: 'POST' | 'PUT', body: object, done: (response: Response) => Promise<unknown>): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  try {
    const response = await send(method, '/api/recovery', { key: key.value, ...body })
    const refused = await refusal(response)
    if (refused) problem.value = refused
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else await done(response)
  } catch {
    problem.value = 'setup.failed'
  }
  busy.value = false
}

const check = () =>
  request('POST', {}, async (response) => {
    const people = (await response.json()) as { id: string; name: string }[]
    userId.value = people[0]?.id ?? ''
    administrators.value = people
  })

const save = () =>
  request('PUT', { userId: userId.value, password: password.value }, async () => {
    await reload()
    // There the new key for the emergency has to be printed first.
    await router.replace('/')
  })

/** The name of the chosen person. */
const chosenName = () => administrators.value?.find((person) => person.id === userId.value)?.name ?? ''
</script>

<template>
  <EntryCard>
    <h1>{{ t('pages.forgot.title') }}</h1>
    <template v-if="!administrators">
      <h2>{{ t('forgot.ask') }}</h2>
      <p>{{ t('forgot.askHint') }}</p>
      <h2>{{ t('forgot.key') }}</h2>
      <p>{{ t('forgot.keyHint') }}</p>
    </template>
    <form v-if="!administrators" class="stacked" @submit.prevent="check">
      <p v-if="session?.passwordIsExposed" class="note">{{ t('signIn.exposed') }}</p>
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <label for="key">{{ t('forgot.keyLabel') }}</label>
      <input id="key" v-model="key" type="text" autocomplete="off" autocapitalize="characters" spellcheck="false" required />
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t(busy ? 'setup.busy' : 'setup.next') }}</button>
        <RouterLink to="/" class="button">{{ t('about.back') }}</RouterLink>
      </div>
    </form>
    <form v-else class="stacked" @submit.prevent="save">
      <p class="muted lead">{{ t('forgot.choose') }}</p>
      <p v-if="problem" role="alert">{{ t(problem, { minimum: session?.minimumPasswordLength }) }}</p>
      <label for="administrator">{{ t('signIn.user') }}</label>
      <select id="administrator" v-model="userId">
        <option v-for="person in administrators" :key="person.id" :value="person.id">{{ person.name }}</option>
      </select>
      <NewPasswordField v-model="password" :names="[session?.club ?? '', chosenName()]" :label="t('password.new')" focus />
      <p class="hint">{{ t('forgot.newKey') }}</p>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t(busy ? 'setup.busy' : 'password.save') }}</button>
      </div>
    </form>
  </EntryCard>
</template>
