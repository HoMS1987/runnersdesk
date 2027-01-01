<script setup lang="ts">
/** Where the link of an invitation leads: the person chooses a password. The secret follows the `#`, so it reaches no log. */
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import EntryCard from '../EntryCard.vue'
import NewPasswordField from '../NewPasswordField.vue'
import { refusal, send, useSession } from '../session'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const { session, reload, can, notice } = useSession()

/** Whom the link is for; null until the server has answered, or if it does not work. */
const invited = ref<{ club: string; user: string } | null>(null)
/** What the server said about the link. */
const state = ref<'loading' | 'ready' | 'invalid' | 'failed'>('loading')
const password = ref('')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')

const secret = () => route.hash.slice(1)

/** Asks whom the link is for. */
async function load(): Promise<void> {
  state.value = 'loading'
  try {
    const response = await send('POST', '/api/invitation', { secret: secret() })
    if (response.status === 404) state.value = 'invalid'
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      invited.value = (await response.json()) as { club: string; user: string }
      state.value = 'ready'
    }
  } catch {
    state.value = 'failed'
  }
}
// Another link pasted into the same window changes only this part of the address, without opening the page again.
watch(
  () => route.hash,
  () => {
    if (route.meta.page === 'invite') void load()
  },
  { immediate: true },
)

async function save(): Promise<void> {
  if (busy.value || !invited.value) return
  busy.value = true
  problem.value = ''
  try {
    const response = await send('PUT', '/api/invitation', { secret: secret(), password: password.value })
    const refused = await refusal(response)
    if (refused) problem.value = refused
    else if (response.status === 404) state.value = 'invalid'
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      await reload()
      // Somebody else was signed in here and goes on: the person who has made the link.
      const other = session.value?.state === 'SignedIn' && session.value.user !== invited.value.user
      const { user } = invited.value
      await router.replace(other && can('ManageUsers') ? '/settings/users' : '/')
      if (other) notice.value = t('invite.done', { user })
    }
  } catch {
    problem.value = 'setup.failed'
  }
  busy.value = false
}
</script>

<template>
  <EntryCard>
    <h1>{{ t(state === 'ready' ? 'invite.welcome' : 'pages.invite.title', { user: invited?.user }) }}</h1>
    <form v-if="state === 'ready'" class="stacked" @submit.prevent="save">
      <p class="muted lead">{{ t('invite.lead', { club: invited?.club }) }}</p>
      <p v-if="session?.passwordIsExposed" class="note">{{ t('signIn.exposed') }}</p>
      <p v-if="problem" role="alert">{{ t(problem, { minimum: session?.minimumPasswordLength }) }}</p>
      <!-- Tells the password manager of the browser whose password it is. -->
      <input type="text" name="username" autocomplete="username" :value="invited?.user" hidden />
      <NewPasswordField v-model="password" :names="[invited?.club ?? '', invited?.user ?? '']" focus />
      <p class="hint">{{ t('invite.name', { user: invited?.user }) }}</p>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t(busy ? 'setup.busy' : 'password.save') }}</button>
      </div>
    </form>
    <template v-else-if="state === 'invalid'">
      <p role="alert">{{ t('invite.invalid') }}</p>
      <RouterLink to="/" class="button">{{ t('invite.toStart') }}</RouterLink>
    </template>
    <template v-else-if="state === 'failed'">
      <p role="alert">{{ t('setup.failed') }}</p>
      <button type="button" @click="load">{{ t('recovery.retry') }}</button>
    </template>
  </EntryCard>
</template>
