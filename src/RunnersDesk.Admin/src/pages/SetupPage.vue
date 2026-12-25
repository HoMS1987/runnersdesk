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

const club = ref('')
const user = ref('')
const password = ref('')
const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')

/** Puts the cursor into the first field. */
const vFocus = { mounted: (input: HTMLElement) => input.focus() }

async function setUp(): Promise<void> {
  if (busy.value || restoring.value) return
  busy.value = true
  problem.value = refused.value = ''
  try {
    const response = await send('POST', '/api/setup', { club: club.value, user: user.value, password: password.value })
    if (response.status === 422) problem.value = await refusal(response)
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
  void restoreFile(event)
}

const problemText = computed(() => (problem.value ? t(problem.value, { minimum: session.value?.minimumPasswordLength }) : refused.value))
</script>

<template>
  <EntryCard :step="t('setup.step', { step: 1 })">
    <h1>{{ t('pages.setup.title') }}</h1>
    <p class="muted lead">{{ t('setup.lead') }}</p>
    <form class="stacked" @submit.prevent="setUp">
      <p v-if="session?.passwordIsExposed" class="note">{{ t('signIn.exposed') }}</p>
      <p v-if="problemText" role="alert">{{ problemText }}</p>
      <label for="club">{{ t('setup.club') }}</label>
      <input id="club" v-model="club" v-focus type="text" name="organization" autocomplete="organization" maxlength="200" required />
      <label for="user">{{ t('signIn.user') }}</label>
      <input id="user" v-model="user" type="text" name="username" autocomplete="username" autocapitalize="off" spellcheck="false" maxlength="100" aria-describedby="user-hint" required />
      <p id="user-hint" class="hint">{{ t('setup.userHint') }}</p>
      <NewPasswordField v-model="password" :names="[club, user]" />
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy || restoring">{{ t(busy ? 'setup.busy' : 'setup.next') }}</button>
        <FileButton v-if="session?.canRestore" class="quiet" :disabled="busy || restoring" @change="restore">
          {{ t(restoring ? 'backups.restoring' : 'setup.restore') }}
        </FileButton>
      </div>
    </form>
  </EntryCard>
</template>
