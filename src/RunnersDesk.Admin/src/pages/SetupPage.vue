<script setup lang="ts">
/** The first start: name of the club, first user and password, or the backup of the old computer. */
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import EntryCard from '../EntryCard.vue'
import FileButton from '../FileButton.vue'
import NewPasswordField from '../NewPasswordField.vue'
import { useRestore } from '../restore'
import { refusal, send, useSession } from '../session'

const { t } = useI18n()
const { session, reload } = useSession()
/** Takes over the state of the old computer. */
const { restoring, refused, restoreFile } = useRestore()

/** The password from the settings of the server. */
const setupPassword = ref('')
const club = ref('')
const user = ref('')
const password = ref('')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')

/** A server that asks for its password usually gets a club that already works on a laptop, so that way comes first there. */
const startsWithBackup = computed(() => session.value?.asksForSetupPassword === true && session.value.canRestore)

/** Puts the cursor into the first field. */
const vFocus = { mounted: (input: HTMLElement, { value }: { value: boolean }) => value && input.focus() }

async function setUp(): Promise<void> {
  if (busy.value || restoring.value) return
  busy.value = true
  problem.value = refused.value = ''
  try {
    const response = await send('POST', '/api/setup', { club: club.value, user: user.value, password: password.value, ...(session.value?.asksForSetupPassword ? { setupPassword: setupPassword.value } : {}) })
    const secret = await refusal(response)
    if (secret) problem.value = secret
    // 409: somebody else was faster; the page for signing in says the rest.
    else if (response.ok || response.status === 409) await reload()
    else throw new Error(`HTTP ${response.status}`)
  } catch {
    problem.value = 'setup.failed'
  }
  busy.value = false
}

function restore(event: Event): void {
  problem.value = ''
  void restoreFile(event, session.value?.asksForSetupPassword ? setupPassword.value : undefined)
}

const problemText = computed(() => (problem.value ? t(problem.value, { minimum: session.value?.minimumPasswordLength }) : refused.value))
</script>

<template>
  <EntryCard :step="t('setup.step', { step: 1 })">
    <h1>{{ t('pages.setup.title') }}</h1>
    <p v-if="!startsWithBackup" class="muted lead">{{ t('setup.lead') }}</p>
    <form class="stacked" @submit.prevent="setUp">
      <p v-if="session?.passwordIsExposed" class="note">{{ t('signIn.exposed') }}</p>
      <p v-if="problemText" role="alert">{{ problemText }}</p>
      <template v-if="session?.asksForSetupPassword">
        <label for="setup-password">{{ t('setup.setupPassword') }}</label>
        <input id="setup-password" v-model="setupPassword" v-focus="true" type="password" autocomplete="off" aria-describedby="setup-password-hint" required />
        <p id="setup-password-hint" class="hint">{{ t('setup.setupPasswordHint') }}</p>
      </template>
      <template v-if="startsWithBackup">
        <section class="move" aria-labelledby="move-title">
          <div>
            <h2 id="move-title">{{ t('setup.move.title') }}</h2>
            <p>{{ t('setup.move.text') }}</p>
          </div>
          <FileButton :disabled="busy || restoring" @change="restore">{{ t(restoring ? 'backups.restoring' : 'setup.move.action') }}</FileButton>
        </section>
        <h2>{{ t('setup.startAnew') }}</h2>
      </template>
      <label for="club">{{ t('setup.club') }}</label>
      <input id="club" v-model="club" v-focus="!session?.asksForSetupPassword" type="text" name="organization" autocomplete="organization" maxlength="200" required />
      <label for="user">{{ t('signIn.user') }}</label>
      <input id="user" v-model="user" type="text" name="username" autocomplete="username" autocapitalize="off" spellcheck="false" maxlength="100" aria-describedby="user-hint" required />
      <p id="user-hint" class="hint">{{ t('setup.userHint') }}</p>
      <NewPasswordField v-model="password" :names="[club, user]" />
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy || restoring">{{ t(busy ? 'setup.busy' : 'setup.next') }}</button>
        <FileButton v-if="session?.canRestore && !startsWithBackup" class="quiet" :disabled="busy || restoring" @change="restore">
          {{ t(restoring ? 'backups.restoring' : 'setup.restore') }}
        </FileButton>
      </div>
    </form>
  </EntryCard>
</template>

<style scoped>
.move {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem 1rem;
  margin: 1.25rem 0;
  padding: 1rem;
  border: 1px solid var(--line);
  border-radius: 10px;
}
.move div {
  flex: 1 1 17rem;
}
.move h2 {
  margin: 0 0 0.25rem;
  font-size: 1rem;
}
.move p {
  margin: 0;
  color: var(--muted);
}
</style>
