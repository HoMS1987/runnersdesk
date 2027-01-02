<script setup lang="ts">
/** The fields for signing in, on the page of an unknown browser and in the dialog that ends the lock. */
import { nextTick, onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import HttpsNotice from './HttpsNotice.vue'
import NewPasswordField from './NewPasswordField.vue'
import { refusal, send, useSession, type NewPasswordReason } from './session'

defineProps<{
  /** Text of the button, if it is not the usual one. */
  action?: string
}>()

/**
 * The password is right, but shorter than this server allows, for example after the move from a laptop (ADR 0053). Then the form asks for a
 * new one, and nobody is signed in before. The heading around the form changes with it.
 */
const isReplacing = defineModel<boolean>('replacing', { default: false })

const { t } = useI18n()
const { session, newPassword, warning, reload } = useSession()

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
/** The new password, if the old one is too short here. */
const longer = ref('')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')

const nameField = useTemplateRef('nameField')
const passwordField = useTemplateRef('passwordField')
/** Whether typing starts with the name. */
const startsWithName = (session.value?.asksForName ?? false) && !name.value
// For the page; a dialog only looks at the attribute, and only when it opens.
onMounted(() => (startsWithName ? nameField.value : passwordField.value)?.focus())

/** Goes back to the name and the password. */
async function goBack(): Promise<void> {
  isReplacing.value = false
  longer.value = problem.value = ''
  await nextTick()
  passwordField.value?.focus()
}

async function signIn(): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  const asksForName = session.value?.asksForName ?? false
  try {
    const response = await send('POST', '/api/session', {
      user: asksForName ? name.value : null,
      password: password.value,
      ...(isReplacing.value ? { newPassword: longer.value } : {}),
    })
    const refused = await refusal(response)
    if (refused) problem.value = refused
    // 404: somebody has changed the old password while the new one was being typed.
    else if (response.status === 401 || response.status === 404) {
      if (isReplacing.value) await goBack()
      problem.value = asksForName ? 'signIn.wrong' : 'signIn.wrongPassword'
      passwordField.value?.select()
    } else if (response.status === 403) {
      isReplacing.value = true
      // "Sign in with a password of the day of the backup": that has just happened.
      warning.value = ''
    } else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      password.value = longer.value = ''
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
    problem.value = 'signIn.failed'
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
    <p v-if="problem" role="alert">{{ t(problem, { minimum: session?.minimumPasswordLength }) }}</p>
    <!-- A group, so that a screen reader says why there is a new field when the cursor moves into it. -->
    <div v-if="isReplacing" class="stacked" role="group" aria-labelledby="replacing-reason">
      <p id="replacing-reason">{{ t('signIn.replacing.reason', { minimum: session?.minimumPasswordLength }) }}</p>
      <!-- Tells the password manager of the browser whose password it is. -->
      <input type="text" name="username" autocomplete="username" :value="name" hidden />
      <NewPasswordField
        v-model="longer"
        :names="[session?.club ?? '', session?.asksForName ? name : '']"
        :label="t('password.new')"
        focus
      />
    </div>
    <template v-if="!isReplacing && session?.asksForName">
      <label for="user">{{ t('signIn.user') }}</label>
      <input id="user" ref="nameField" v-model="name" type="text" name="username" autocomplete="username" autocapitalize="off" spellcheck="false" :autofocus="startsWithName" required />
    </template>
    <template v-if="!isReplacing">
      <label for="password">{{ t('signIn.password') }}</label>
      <input
        id="password"
        ref="passwordField"
        v-model="password"
        type="password"
        name="password"
        autocomplete="current-password"
        :autofocus="!startsWithName"
        required
      />
    </template>
    <div v-if="isReplacing" class="form-actions">
      <button type="submit" class="primary" :disabled="busy">{{ t(busy ? 'signIn.busy' : 'signIn.replacing.action') }}</button>
      <button type="button" :disabled="busy" @click="goBack">{{ t('signIn.replacing.back') }}</button>
    </div>
    <div v-else class="form-actions">
      <button type="submit" class="primary" :disabled="busy">{{ busy ? t('signIn.busy') : (action ?? t('signIn.action')) }}</button>
      <slot />
      <RouterLink to="/forgot">{{ t('signIn.forgot') }}</RouterLink>
    </div>
  </form>
</template>
