<script setup lang="ts">
/** The fields for signing in, on the page of an unknown browser and in the dialog that ends the lock. */
import { onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import HttpsNotice from './HttpsNotice.vue'
import { send, useSession, type NewPasswordReason } from './session'

defineProps<{
  /** Text of the button, if it is not the usual one. */
  action?: string
}>()

const { t } = useI18n()
const { session, newPassword, reload } = useSession()

/** Where the browser keeps the last name; only a convenience. */
const nameKey = 'runnersdesk.user'

/** The name of the last sign-in on this browser. */
function lastName(): string {
  try {
    return localStorage.getItem(nameKey) ?? ''
  } catch {
    // Storage can be blocked.
    return ''
  }
}

const name = ref(lastName())
const password = ref('')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref<'' | 'wrong' | 'wrongPassword' | 'tooMany' | 'failed'>('')

const nameField = useTemplateRef('nameField')
const passwordField = useTemplateRef('passwordField')
/** Whether typing starts with the name. */
const startsWithName = (session.value?.asksForName ?? false) && !name.value
// For the page; a dialog only looks at the attribute, and only when it opens.
onMounted(() => (startsWithName ? nameField.value : passwordField.value)?.focus())

async function signIn(): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  const asksForName = session.value?.asksForName ?? false
  try {
    const response = await send('POST', '/api/session', { user: asksForName ? name.value : null, password: password.value })
    if (response.status === 401) {
      problem.value = asksForName ? 'wrong' : 'wrongPassword'
      passwordField.value?.select()
    } else if (response.status === 429) problem.value = 'tooMany'
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      password.value = ''
      try {
        if (asksForName) localStorage.setItem(nameKey, name.value.trim())
      } catch {
        // See lastName.
      }
      // Without a body the password is fine.
      newPassword.value = response.status === 204 ? null : ((await response.json()) as { newPassword: NewPasswordReason }).newPassword
      await reload()
    }
  } catch {
    problem.value = 'failed'
  }
  busy.value = false
}
</script>

<template>
  <!-- In the dialog of a locked computer, which still sees the times. -->
  <template v-if="session?.needsHttps">
    <HttpsNotice />
    <div class="form-actions"><slot /></div>
  </template>
  <form v-else class="stacked" @submit.prevent="signIn">
    <p v-if="session?.passwordIsExposed" class="note">{{ t('signIn.exposed') }}</p>
    <p v-if="problem" role="alert">{{ t(`signIn.${problem}`) }}</p>
    <template v-if="session?.asksForName">
      <label for="user">{{ t('signIn.user') }}</label>
      <input id="user" ref="nameField" v-model="name" type="text" name="username" autocomplete="username" autocapitalize="off" spellcheck="false" :autofocus="startsWithName" required />
    </template>
    <label for="password">{{ t('signIn.password') }}</label>
    <input id="password" ref="passwordField" v-model="password" type="password" name="password" autocomplete="current-password" :autofocus="!startsWithName" required />
    <div class="form-actions">
      <button type="submit" class="primary" :disabled="busy">{{ busy ? t('signIn.busy') : (action ?? t('signIn.action')) }}</button>
      <slot />
      <RouterLink to="/forgot">{{ t('signIn.forgot') }}</RouterLink>
    </div>
  </form>
</template>
