<script setup lang="ts">
/** Decides what this browser gets to see: setting up the club, signing in, restoring a damaged database, or the interface with its frame. */
import { computed, nextTick, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import AppFrame from './AppFrame.vue'
import EntryCard from './EntryCard.vue'
import HttpsNotice from './HttpsNotice.vue'
import DamagedPage from './pages/DamagedPage.vue'
import RecoveryKeyPage from './pages/RecoveryKeyPage.vue'
import SetupPage from './pages/SetupPage.vue'
import SignInPage from './pages/SignInPage.vue'
import { provideSession } from './session'
import StatusMessage from './StatusMessage.vue'
import type { HubLike } from './timing'

defineProps<{
  /** Creates the hub connection; defaults to the real one. Tests inject a fake. */
  connect?: () => HubLike
}>()

const { t } = useI18n()
const route = useRoute()
const { session, failed, notice, warning, stopped } = provideSession()

/** The page before the interface; null for the interface itself and for pages that need no sign-in. */
const entry = computed(() => {
  if (stopped.value) return 'stopped'
  // Every page before the interface asks for a password or a key. A locked computer still sees the times.
  if (session.value?.needsHttps && (route.meta.entry || session.value.state === 'NewClub' || session.value.state === 'SignedOut')) return 'https'
  if (session.value?.state === 'NewClub') return 'setup'
  if (session.value?.state === 'Damaged') return 'damaged'
  if (route.meta.entry) return null
  if (session.value?.state === 'SignedOut') return 'signIn'
  return session.value?.needsRecoveryKey ? 'recovery' : null
})

// Every page has its own title, so that tabs, history and screen readers tell them apart.
watch(
  () => entry.value ?? route.meta.page,
  (page) => {
    if (page) document.title = t('pageTitle', { page: t(`pages.${page}.title`) })
  },
  { immediate: true },
)

// A message belongs to the page on which it appeared. Later it would only cover fields and buttons. A page that leads on by itself therefore says
// its message after the change. On a locked computer the way to the overview is no choice of a person, and what was said about a backup stays.
watch(
  () => route.path,
  () => {
    if (session.value?.state !== 'Locked') notice.value = warning.value = ''
  },
  // At once, so that it does not take away the message of the new page.
  { flush: 'sync' },
)

// One step of setting up or signing in replaces the other without a new document, and the button that was pressed goes with the
// old one. Without the focus on the new page, the keyboard would start from nowhere and a screen reader would say nothing.
watch(
  () => session.value && (entry.value ?? 'frame'),
  async (_, before) => {
    // The first page is left alone: there the browser starts at the top anyway.
    if (!before) return
    await nextTick()
    // Most pages put the cursor into their first field.
    if (!document.activeElement || document.activeElement === document.body) document.querySelector<HTMLElement>('main')?.focus()
  },
  { flush: 'post' },
)
</script>

<template>
  <EntryCard v-if="!session">
    <p v-if="failed" role="alert">{{ t('status.retrying') }}</p>
  </EntryCard>
  <EntryCard v-else-if="entry === 'stopped'">
    <h1>{{ t('pages.stopped.title') }}</h1>
    <p>{{ t('quit.done') }}</p>
  </EntryCard>
  <EntryCard v-else-if="entry === 'https'">
    <h1>{{ t('pages.https.title') }}</h1>
    <HttpsNotice />
    <p class="hint">{{ t('signIn.phones') }}</p>
  </EntryCard>
  <SetupPage v-else-if="entry === 'setup'" />
  <DamagedPage v-else-if="entry === 'damaged'" />
  <RouterView v-else-if="route.meta.entry" />
  <SignInPage v-else-if="entry === 'signIn'" />
  <RecoveryKeyPage v-else-if="entry === 'recovery'" />
  <AppFrame v-else :connect="connect" />
  <!-- Outside the pages, because restoring a backup ends the session and with it the page that asked for it. -->
  <StatusMessage v-model="notice" class="notice" />
  <!-- Lies over the other one, which goes away by itself. -->
  <StatusMessage v-model="warning" class="notice" stays />
</template>

<style scoped>
/* Takes no cell of the grid the frame is laid out in. */
.notice {
  position: absolute;
}
/* Room to scroll to the end of the page while a message covers the bottom of the window. Otherwise it could lie on the last button. */
:global(main:has(~ .notice > .message)::after) {
  content: '';
  display: block;
  height: 5rem;
}
</style>
