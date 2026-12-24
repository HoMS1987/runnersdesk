<script setup lang="ts">
/** The first start: name of the club, first user and password, or the backup of the old computer. */
import { computed, onMounted, ref, shallowRef } from 'vue'
import { useI18n } from 'vue-i18n'
import EntryCard from '../EntryCard.vue'
import { send, useSession } from '../session'
import type { rate } from '../strength'

const { t } = useI18n()
const { session, reload, notice } = useSession()

const club = ref('')
const user = ref('')
const password = ref('')
/** Seeing it saves typing it twice. */
const visible = ref(true)
const busy = ref<'' | 'setup' | 'restore'>('')
/** Key of the text for what went wrong. */
const problem = ref('')

/** Rates the password; loaded after the page is there, because it brings a list. Without it the page works as well. */
const rating = shallowRef<typeof rate | null>(null)
onMounted(async () => {
  try {
    rating.value = (await import('../strength')).rate
  } catch {
    // Only the display is missing; the server checks the password anyway.
  }
})

/** Puts the cursor into the first field. */
const vFocus = { mounted: (input: HTMLElement) => input.focus() }

const minimum = computed(() => session.value?.minimumPasswordLength ?? 0)
/** Counted like the server: a character outside the basic plane counts once. */
const tooShort = computed(() => [...password.value.normalize('NFC')].length < minimum.value)
/** 1 to 4 bars, 0 while nothing is typed; a password that is too short never gets more than one. */
const bars = computed(() => {
  if (!password.value || !rating.value) return 0
  return tooShort.value ? 1 : Math.max(1, rating.value(password.value, [club.value, user.value]))
})
const strengths = ['', 'weak', 'medium', 'good', 'veryGood'] as const

async function setUp(): Promise<void> {
  if (busy.value) return
  busy.value = 'setup'
  problem.value = ''
  try {
    const response = await send('POST', '/api/setup', { club: club.value, user: user.value, password: password.value })
    if (response.status === 422) problem.value = `refused.${((await response.json()) as { reason: string }).reason}`
    // 409: somebody else was faster; the page for signing in says the rest.
    else if (response.ok || response.status === 409) await reload()
    else throw new Error(`HTTP ${response.status}`)
  } catch {
    problem.value = 'failed'
  }
  busy.value = ''
}

/** Takes over the state of the old computer. Nothing to confirm, because there is nothing yet that could get lost. */
async function restore(event: Event): Promise<void> {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  // Emptied, so that choosing the same file again counts as a change.
  input.value = ''
  if (!file) return
  busy.value = 'restore'
  problem.value = ''
  try {
    const response = await fetch('/api/backups/restore', { method: 'PUT', body: file })
    if (response.status === 409) problem.value = `backup.${((await response.json()) as { reason: string }).reason}`
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      await reload()
      // A backup from before the sign-in has no users; then this page stays, and only the club is still missing.
      notice.value = t(session.value?.state === 'NewClub' ? 'setup.restoredWithoutClub' : 'backups.done.restoreHere', { name: file.name })
    }
  } catch {
    problem.value = 'restoreFailed'
  }
  busy.value = ''
}

/** Texts about a file are the same as on the page for backups. */
const problemText = computed(() => t(problem.value.startsWith('backup.') ? problem.value.replace('backup.', 'backups.refused.') : `setup.${problem.value}`, { minimum: minimum.value }))
</script>

<template>
  <EntryCard :step="t('setup.step', { step: 1 })">
    <h1>{{ t('pages.setup.title') }}</h1>
    <p class="muted lead">{{ t('setup.lead') }}</p>
    <form @submit.prevent="setUp">
      <p v-if="session?.passwordIsExposed" class="note">{{ t('signIn.exposed') }}</p>
      <p v-if="problem" role="alert">{{ problemText }}</p>
      <label for="club">{{ t('setup.club') }}</label>
      <input id="club" v-model="club" v-focus type="text" name="organization" autocomplete="organization" maxlength="200" required />
      <label for="user">{{ t('signIn.user') }}</label>
      <input id="user" v-model="user" type="text" name="username" autocomplete="username" autocapitalize="off" spellcheck="false" maxlength="100" aria-describedby="user-hint" required />
      <p id="user-hint" class="hint">{{ t('setup.userHint') }}</p>
      <label for="new-password">{{ t('signIn.password') }}</label>
      <div class="field">
        <input
          id="new-password"
          v-model="password"
          :type="visible ? 'text' : 'password'"
          name="new-password"
          autocomplete="new-password"
          autocapitalize="off"
          spellcheck="false"
          aria-describedby="password-hint"
          required
        />
        <button type="button" class="quiet" @click="visible = !visible">{{ t(visible ? 'setup.hide' : 'setup.show') }}</button>
      </div>
      <div class="meter" aria-hidden="true"><i v-for="bar in 4" :key="bar" :class="{ on: bar <= bars }" /></div>
      <p id="password-hint" class="hint">
        <strong v-if="bars">{{ t(tooShort ? 'setup.tooShort' : `setup.strength.${strengths[bars]}`) }}</strong> {{ t('setup.tip', { minimum }) }}
      </p>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="!!busy">{{ t(busy === 'setup' ? 'setup.busy' : 'setup.next') }}</button>
        <label v-if="session?.canRestore" class="button quiet" :class="{ disabled: busy }">
          <input type="file" :disabled="!!busy" @change="restore" />{{ t(busy === 'restore' ? 'backups.restoring' : 'setup.restore') }}
        </label>
      </div>
    </form>
  </EntryCard>
</template>

<style scoped>
.field {
  display: flex;
  gap: 0.5rem;
}
.meter {
  display: flex;
  gap: 4px;
  margin-top: 0.5rem;
}
.meter i {
  flex: 1;
  height: 6px;
  border-radius: 3px;
  background: var(--line);
}
.meter .on {
  background: var(--primary);
}
/* The label is the button; the field itself cannot be given our look. */
label.button {
  position: relative;
  margin: 0;
}
input[type='file'] {
  position: absolute;
  inset: 0;
  opacity: 0;
}
label.button:has(:focus-visible) {
  outline: 3px solid var(--accent);
  outline-offset: 2px;
}
</style>
