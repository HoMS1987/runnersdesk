<script setup lang="ts">
/** "Passwort ändern" for the person who is signed in. Opens by itself after a sign-in if the club wants another password. */
import { nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import NewPasswordField from './NewPasswordField.vue'
import { refusal, send, useSession } from './session'

const { t } = useI18n()
const { session, notice, newPassword, reload } = useSession()

const dialog = useTemplateRef('dialog')
/** Counts how often the dialog was opened and closed. Each time the form is a new one, so that no password stays in it. */
const form = ref(0)
const current = ref('')
const password = ref('')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')

/** Empties the form. */
function clear(): void {
  form.value++
  current.value = password.value = problem.value = ''
}

/** Whoever closes the dialog without a new password is asked again at the next sign-in, and not before. */
function closed(): void {
  clear()
  newPassword.value = null
}

/** Opens the dialog. */
async function open(): Promise<void> {
  clear()
  await nextTick()
  dialog.value?.showModal()
}
defineExpose({ open })

// The frame, and this dialog with it, appears only once somebody is signed in.
onMounted(() => {
  if (newPassword.value) void open()
})
// Somebody has locked in another window. Leaving the page closes no dialog, and the question is not for whoever signs in next.
onBeforeUnmount(() => (newPassword.value = null))

async function save(): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = ''
  try {
    const response = await send('PUT', '/api/password', { current: current.value, password: password.value })
    const refused = await refusal(response)
    if (refused) problem.value = refused
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      dialog.value?.close()
      notice.value = t('password.changed')
    }
  } catch {
    problem.value = 'setup.failed'
    // Somebody may have locked in another window.
    void reload()
  }
  busy.value = false
}
</script>

<template>
  <dialog ref="dialog" aria-labelledby="password-title" @close="closed">
    <h2 id="password-title">{{ t('password.change') }}</h2>
    <form :key="form" class="stacked" @submit.prevent="save">
      <p v-if="newPassword" class="note">{{ t(`password.reason.${newPassword}`) }}</p>
      <p v-if="session?.passwordIsExposed" class="note">{{ t('signIn.exposed') }}</p>
      <p v-if="problem" role="alert">{{ t(problem, { minimum: session?.minimumPasswordLength }) }}</p>
      <!-- Tells the password manager of the browser whose password it is. -->
      <input type="text" name="username" autocomplete="username" :value="session?.user" hidden />
      <label for="current-password">{{ t('password.current') }}</label>
      <input id="current-password" v-model="current" type="password" name="password" autocomplete="current-password" autofocus required />
      <NewPasswordField v-model="password" :names="[session?.club ?? '', session?.user ?? '']" :label="t('password.new')" />
      <p class="hint">{{ t('password.elsewhere') }}</p>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t(busy ? 'setup.busy' : 'password.save') }}</button>
        <button type="button" @click="dialog?.close()">{{ t(newPassword ? 'password.later' : 'frame.cancel') }}</button>
      </div>
    </form>
  </dialog>
</template>
