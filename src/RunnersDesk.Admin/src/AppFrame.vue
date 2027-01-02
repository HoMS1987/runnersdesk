<script setup lang="ts">
/** The frame around every page: header with the state at a glance, navigation, and the help for the current page. */
import { computed, nextTick, onMounted, onUnmounted, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import AboutDialog from './AboutDialog.vue'
import AppIcon from './AppIcon.vue'
import { provideBackups, useWhen } from './backups'
import BrandMark from './BrandMark.vue'
import { mergeByNumber } from './devices'
import { provideEvent } from './events'
import { markRuns, runMark } from './mark'
import { logoAddress } from './logo'
import PasswordDialog from './PasswordDialog.vue'
import PracticeNote from './PracticeNote.vue'
import QuitDialog from './QuitDialog.vue'
import { useSession } from './session'
import SignInForm from './SignInForm.vue'
import TaskHelp from './TaskHelp.vue'
import { useTheme } from './theme'
import { provideTiming, type HubLike } from './timing'

/** Answer of GET /api/status (see Program.cs on the server). */
interface Status {
  product: string
  /** Version without the commit suffix (ADR 0023). */
  version: string
  /** Message when runnersdesk.toml is invalid while the server runs on the last valid values (ADR 0024); else null. */
  settingsError: string | null
}

/** Component props. */
const props = defineProps<{
  /** Creates the hub connection; defaults to the real one. Tests inject a fake. */
  connect?: () => HubLike
}>()

const { t, te, d } = useI18n()
const route = useRoute()
const router = useRouter()
const { session, failed: sessionFailed, notice, warning, reload: reloadSession, can } = useSession()
const locked = computed(() => session.value?.state === 'Locked')
const { theme, toggle } = useTheme()
const { overview, clockAhead, disconnected } = provideTiming(props.connect, reloadSession)

const { overview: backups } = provideBackups(() => can('SeeBackups'))
const { whenShort } = useWhen(clockAhead)

// Without the right there is no name either, for example after locking.
const { event } = provideEvent(() => (can('SeeEvents') ? (route.params.event as string | undefined) : undefined))
/** The page belongs to an event, so the navigation shows the way through it. */
const inEvent = computed(() => route.params.event !== undefined)

/** When the data was last known to be in a backup; null if there is none. */
const backedUpAt = computed(() => backups.value && (backups.value.checkedAt ?? backups.value.backups[0]?.createdAt ?? null))

/** The devices that may send times; null until the server has answered. */
const connectedDevices = computed(
  () => overview.value && mergeByNumber(overview.value.devices).filter((device) => device.connected).length,
)

// The browser often opens before the server is ready, and the server can be away for a moment;
// keep asking until it answers.
const retryAfterMs = 2000

/** Last answer of the server; null until the first one arrives. */
const status = ref<Status | null>(null)
/** True after a failed request, so the page can say that it is retrying instead of just "connecting". */
const failed = ref(false)
/** Pending retry timer, kept so it can be cancelled when the page goes away. */
let retry: ReturnType<typeof setTimeout> | undefined

/** Asks the server for its status and schedules another attempt if that fails. */
async function loadStatus() {
  try {
    const response = await fetch('/api/status')
    // fetch only rejects on network errors; an error status such as 503 must retry as well.
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    status.value = (await response.json()) as Status
    failed.value = false
  } catch {
    failed.value = true
    retry = setTimeout(loadStatus, retryAfterMs)
  }
}

/** How often the clock in the header is brought up to date; it shows minutes. */
const clockIntervalMs = 1000
/** Clock of this computer. */
const now = ref(Date.now())
let clockTimer: ReturnType<typeof setInterval> | undefined

onMounted(() => {
  void loadStatus()
  clockTimer = setInterval(() => (now.value = Date.now()), clockIntervalMs)
})
// Without this a closed page would keep polling.
onUnmounted(() => {
  clearTimeout(retry)
  clearInterval(clockTimer)
})

const about = useTemplateRef('about')
const menu = useTemplateRef('menu')
/** Closes the menu after a choice; a link does not do that by itself. */
const closeMenu = () => menu.value?.hidePopover()

/** Closes the menu first: that gives the focus back to its button, where the dialog returns it to in the end. */
function openAbout(): void {
  closeMenu()
  about.value?.open()
}

const password = useTemplateRef('password')
/** Like {@link openAbout}. */
function openPassword(): void {
  closeMenu()
  void password.value?.open()
}

const quit = useTemplateRef('quit')
/** Like {@link openAbout}. */
function openQuit(): void {
  closeMenu()
  void quit.value?.open()
}

/** What went wrong with locking or signing out. */
const lockFailed = ref(false)

/**
 * Hides the names on this computer; times go on. Signing out also forgets the computer.
 * @param path What the server is asked to end.
 */
async function end(path: '/api/session' | '/api/known-browser'): Promise<void> {
  lockFailed.value = false
  try {
    const response = await fetch(path, { method: 'DELETE' })
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    // It can name somebody.
    notice.value = warning.value = ''
    await reloadSession()
  } catch {
    // Whoever walks away now would leave everything open.
    lockFailed.value = true
  }
}

const unlockDialog = useTemplateRef('unlockDialog')
/** Counts how often the form was opened and closed. Each time it is a new one, so that a typed password does not stay in it. */
const unlockForm = ref(0)
/** The password is too short for this server and has to be replaced first. */
const isReplacing = ref(false)
async function unlock(): Promise<void> {
  unlockForm.value++
  isReplacing.value = false
  await nextTick()
  unlockDialog.value?.showModal()
}

/** Who was signed in last. While the computer is locked, nobody is. */
let lastUser: string | null = null
/** The page that locking has taken away, and from whom. */
let left: { address: string; user: string | null } | null = null
// Unlocking leads the same person back to it, unless that person has gone on to another page meanwhile.
watch(
  () => session.value?.user ?? null,
  (user) => {
    if (user === null) return
    lastUser = user
    if (left?.user === user && route.path === '/') void router.replace(left.address)
    left = null
  },
  { immediate: true },
)
// Locking, or somebody else's restored backup, can take away the page that is open.
watch(
  () => route.meta.right !== undefined && !can(route.meta.right),
  (forbidden) => {
    if (!forbidden) return
    if (locked.value) left = { address: route.fullPath, user: lastUser }
    void router.replace('/')
  },
  { immediate: true },
)

const main = useTemplateRef('main')
// The button for locking and the dialog for unlocking disappear with their use, and the focus with them.
watch(
  locked,
  () => {
    if (!document.activeElement || document.activeElement === document.body) main.value?.focus()
  },
  { flush: 'post' },
)
// The address changes without a new document, so nothing tells a screen reader or the keyboard that there is a new page.
// Moving the focus does. The first page is left alone: there the browser starts at the top anyway.
watch(
  // Undefined until the router has found the first page.
  () => (route.matched.length ? route.path : undefined),
  (_, before) => {
    if (before !== undefined) main.value?.focus()
  },
  { flush: 'post' },
)
</script>

<template>
  <!-- The first stop of the Tab key: past header and navigation, which are the same on every page. A button, because a link to
       "#…" would go through the router. -->
  <button type="button" class="skip" @click="main?.focus()">{{ t('frame.skip') }}</button>
  <header>
    <RouterLink to="/" class="logo" :aria-label="t('frame.toOverview')" @click="runMark">
      <BrandMark :key="markRuns" />
    </RouterLink>
    <!-- The name stands next to it, except while an event is open. -->
    <span v-if="session?.logo" class="club-logo"><img :src="logoAddress(session.logo)" :alt="event ? session.club ?? '' : ''" /></span>
    <RouterLink v-if="event" to="/events" class="event" :aria-label="t('frame.changeEvent', { name: event.name })">{{ event.name }}<AppIcon name="open" :size="18" /></RouterLink>
    <strong v-else>{{ session?.club }}</strong>
    <div class="states">
      <RouterLink v-if="connectedDevices !== null" to="/timing" class="state">
        <AppIcon name="device" :size="18" />{{ t('frame.devices', connectedDevices) }}
      </RouterLink>
      <component :is="can('ManageBackups') ? 'RouterLink' : 'span'" v-if="backups?.supported" :to="can('ManageBackups') ? '/settings/backup' : undefined" class="state backup">
        <template v-if="backups.failed"><AppIcon name="warning" :size="18" />{{ t('frame.backupFailed') }}</template>
        <template v-else><AppIcon name="backup" :size="18" />{{ backedUpAt ? t('frame.backedUp', { when: whenShort(backedUpAt) }) : t('frame.noBackup') }}</template>
      </component>
      <span class="state clock">{{ t('frame.time', { time: d(now + clockAhead, 'time') }) }}</span>
    </div>
    <div class="buttons">
      <button v-if="!locked" type="button" class="icon" :aria-label="t('frame.lock')" :title="t('frame.lock')" @click="end('/api/session')">
        <AppIcon name="lock" />
      </button>
      <button type="button" class="icon menu" popovertarget="menu" :aria-label="t('frame.menu')" :title="t('frame.menu')"><AppIcon name="menu" /></button>
      <button type="button" class="icon help" popovertarget="help" :aria-label="t('frame.help')" :title="t('frame.help')">
        <span aria-hidden="true">?</span>
      </button>
    </div>
  </header>

  <nav :aria-label="t('frame.navigation')">
    <template v-if="inEvent">
      <RouterLink :to="`/events/${route.params.event}`"><AppIcon name="overview" />{{ t('pages.eventOverview.title') }}</RouterLink>
      <RouterLink :to="`/events/${route.params.event}/prepare`"><AppIcon name="prepare" />{{ t('pages.prepare.title') }}</RouterLink>
      <!-- Stands for all pages about registrations, so it is the current one on each of them. -->
      <RouterLink
        v-if="can('SeeRegistrations')"
        :to="`/events/${route.params.event}/registrations`"
        :aria-current="route.path.includes('/registrations') ? 'page' : undefined"
      >
        <AppIcon name="list" />{{ t('frame.registration') }}
      </RouterLink>
      <!-- Always there: a wrong start is often noticed only when everybody has a time. -->
      <RouterLink
        v-if="can('ManageTimes')"
        :to="`/events/${route.params.event}/times/file`"
        :aria-current="route.path.includes('/times/') ? 'page' : undefined"
      >
        <AppIcon name="timing" />{{ t('frame.times') }}
      </RouterLink>
      <RouterLink v-if="can('SeeRegistrations')" :to="`/events/${route.params.event}/results`">
        <AppIcon name="document" />{{ t('pages.results.title') }}
      </RouterLink>
      <RouterLink v-if="can('ManageTimes')" :to="`/events/${route.params.event}/closing`">
        <AppIcon name="done" />{{ t('pages.closing.title') }}
      </RouterLink>
    </template>
    <template v-else>
      <RouterLink to="/"><AppIcon name="overview" />{{ t('pages.overview.title') }}</RouterLink>
      <RouterLink v-if="can('SeeEvents')" to="/events"><AppIcon name="events" />{{ t('pages.events.title') }}</RouterLink>
      <!-- Also the current one on the page of a single person. -->
      <RouterLink v-if="can('ManageRunners')" to="/runners" :aria-current="route.path.startsWith('/runners') ? 'page' : undefined">
        <AppIcon name="people" />{{ t('pages.runners.title') }}
      </RouterLink>
      <RouterLink to="/timing"><AppIcon name="timing" />{{ t('pages.timing.title') }}</RouterLink>
    </template>
  </nav>

  <main ref="main" tabindex="-1">
    <div v-if="locked" class="locked">
      <AppIcon name="lock" />
      <span><strong>{{ t('frame.locked') }}</strong> {{ t('frame.lockedHint') }}</span>
      <button type="button" class="primary" @click="unlock">{{ t('frame.unlock') }}</button>
    </div>
    <p v-if="lockFailed" role="alert">{{ t('frame.lockFailed') }}</p>
    <!-- Otherwise the last numbers would stay and look as if nobody crossed the line any more. -->
    <p v-if="failed || disconnected || sessionFailed" class="away" role="alert">{{ t('status.retrying') }}</p>
    <p v-if="status?.settingsError" role="alert">{{ t('status.settingsError', { message: status.settingsError }) }}</p>
    <PracticeNote v-if="event?.isPractice" />
    <!-- A new page for another event: what somebody has chosen for one must not end up in the other. -->
    <RouterView :key="String(route.params.event)" />
  </main>

  <!-- The browser closes it by itself on Escape and on a click elsewhere. -->
  <div v-if="route.meta.page" id="help" popover role="dialog" aria-labelledby="help-title">
    <h2 id="help-title">{{ t(`pages.${route.meta.page}.title`) }}</h2>
    <p>{{ t(`pages.${route.meta.page}.help`) }}</p>
    <TaskHelp v-if="route.meta.page === 'users'" />
    <p v-if="status" class="muted">{{ t('status.version', { version: status.version }) }}</p>
    <button type="button" popovertarget="help" popovertargetaction="hide">{{ t('frame.close') }}</button>
  </div>

  <!-- What is needed rarely; the header keeps what counts on race day. -->
  <div id="menu" ref="menu" popover role="dialog" :aria-label="t('frame.menu')">
    <div v-if="session?.user" class="who">
      <strong>{{ session.user }}</strong>
      <span class="muted">{{ session.tasks.map((task) => (te(`tasks.${task}`) ? t(`tasks.${task}`) : task)).join(', ') }}</span>
    </div>
    <RouterLink v-if="can('ManageBackups')" to="/settings" @click="closeMenu"><AppIcon name="settings" :size="20" />{{ t('frame.settings') }}</RouterLink>
    <button v-if="!locked" type="button" aria-haspopup="dialog" @click="openPassword"><AppIcon name="key" :size="20" />{{ t('password.change') }}</button>
    <button type="button" @click="toggle">
      <!-- Shows where the button leads, not where we are. -->
      <AppIcon :name="theme === 'dark' ? 'sun' : 'moon'" :size="20" />{{ t(theme === 'dark' ? 'frame.toLight' : 'frame.toDark') }}
    </button>
    <button type="button" aria-haspopup="dialog" @click="openAbout"><AppIcon name="info" :size="20" />{{ t('about.title') }}</button>
    <button v-if="!locked" type="button" @click="end('/api/known-browser')"><AppIcon name="signOut" :size="20" />{{ t('frame.signOut') }}</button>
    <button v-if="session?.canQuit" type="button" @click="openQuit"><AppIcon name="quit" :size="20" />{{ t('quit.action') }}</button>
  </div>

  <dialog v-if="locked" ref="unlockDialog" aria-labelledby="unlock-title" @close="unlockForm++">
    <h2 id="unlock-title">{{ t(isReplacing ? 'signIn.replacing.title' : 'frame.unlock') }}</h2>
    <SignInForm :key="unlockForm" v-model:replacing="isReplacing" :action="t('frame.unlock')">
      <button type="button" @click="unlockDialog?.close()">{{ t('frame.cancel') }}</button>
    </SignInForm>
  </dialog>

  <!-- A new one for each person, so that nobody gets what the one before has typed. -->
  <PasswordDialog v-if="!locked" :key="session?.user ?? ''" ref="password" />
  <QuitDialog v-if="session?.canQuit" ref="quit" />
  <AboutDialog ref="about" />
</template>

<style scoped>
/* Outside the window until somebody reaches it with the keyboard. */
.skip {
  position: fixed;
  z-index: 3;
  top: 0.25rem;
  left: 0.5rem;
}
.skip:not(:focus) {
  transform: translateY(-200%);
}
header {
  grid-area: header;
  display: flex;
  align-items: center;
  gap: 0.75rem;
  min-height: 52px;
  padding: 0 1rem 0 1.25rem;
  background: var(--surface);
}
strong,
.event {
  flex: 1;
  margin-left: 0.5rem;
  font-size: 1.125rem;
  font-weight: 700;
}
.event {
  display: flex;
  align-items: center;
  gap: 0.375rem;
  min-width: 0;
  min-height: 44px;
  color: var(--text);
  overflow-wrap: anywhere;
  text-decoration: none;
}
.logo {
  display: flex;
}
/* As high as the mark. Most logos are made for paper, so in the dark design they get a white ground. */
.club-logo {
  display: grid;
  flex: none;
  box-sizing: border-box;
  height: 36px;
  border-radius: 4px;
  background: light-dark(transparent, #fff);
}
.club-logo img {
  box-sizing: border-box;
  max-width: 7.5rem;
  height: 36px;
  padding: 2px;
  object-fit: contain;
}
.states {
  display: flex;
  gap: 0.75rem;
}
.state {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
  min-height: 44px;
  padding: 0 0.625rem;
  color: var(--muted);
  font-size: 0.9375rem;
  text-decoration: none;
  white-space: nowrap;
}
.clock {
  font-variant-numeric: tabular-nums;
}
.buttons {
  display: flex;
  gap: 0.75rem;
}
.icon {
  display: grid;
  place-items: center;
  width: 44px;
  padding: 0;
  border: 0;
  background: none;
  color: var(--muted);
}
.help span {
  display: grid;
  place-items: center;
  box-sizing: border-box;
  width: 34px;
  height: 34px;
  border: 2px solid var(--primary);
  border-radius: 50%;
  color: var(--primary);
  font-size: 1.125rem;
  font-weight: 700;
}

nav {
  grid-area: nav;
  display: flex;
  flex-direction: column;
  gap: 4px;
  box-sizing: border-box;
  /* As wide as "Veranstaltungen" needs. */
  width: 120px;
  padding: 10px 6px;
  border-right: 1px solid var(--line);
}
nav a {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 4px;
  min-height: 64px;
  border-radius: 8px;
  color: var(--muted);
  font-size: 0.8125rem;
  font-weight: 500;
  text-decoration: none;
}
nav a[aria-current='page'] {
  background: var(--selected);
  color: var(--text);
  font-weight: 650;
}

main {
  grid-area: main;
  overflow: auto;
  padding: 0 2rem 1.5rem;
}
/* The space at the top scrolls away. As a padding it would stay, and rows would be seen above the headings of a table. */
main::before {
  display: block;
  height: 1rem;
  content: '';
}
/* Stays at the top while the page scrolls below it, because it matters most to somebody who watches the last times. */
.away {
  position: sticky;
  /* Above the headings of a table, which stay at the top as well. */
  z-index: 2;
  top: 0;
}
/* It only gets the focus from the script after a change of the page, never by the Tab key. */
main:focus {
  outline: none;
}

#menu {
  /* Below its button, on a phone as far as there is room. */
  right: min(3.75rem, 100vw - 17.5rem);
  width: 17rem;
  padding: 0.5rem;
  background: var(--raised);
}
.who {
  display: grid;
  margin-bottom: 0.375rem;
  padding: 0.375rem 0.75rem 0.625rem;
  border-bottom: 1px solid var(--line);
}
.who strong {
  margin: 0;
  font-size: 1rem;
}
#menu a,
#menu button {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  width: 100%;
  min-height: 44px;
  padding: 0 0.75rem;
  border: 0;
  border-radius: 8px;
  background: none;
  color: var(--text);
  font-size: 1rem;
  font-weight: 400;
  text-decoration: none;
}
#menu :is(a, button):hover {
  background: var(--raised-button);
}

.locked {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 0.75rem;
  margin-bottom: 1rem;
  padding: 0.5rem 0.75rem;
  border-radius: 8px;
  background: var(--surface);
}
.locked span {
  flex: 1 1 16rem;
}
.locked strong {
  margin: 0;
  font-size: inherit;
}

[popover] {
  inset: 60px 1rem auto auto;
  box-sizing: border-box;
  width: min(380px, calc(100vw - 2rem));
  /* Scrolls inside, because it stays where it is when the page scrolls. */
  max-height: calc(100dvh - 60px - 1rem);
  margin: 0;
  padding: 1.25rem;
  border: 1px solid var(--line);
  border-radius: 12px;
  background: var(--background);
  color: var(--text);
  box-shadow: var(--shadow);
}
[popover] h2 {
  margin-top: 0;
}

/* Narrow windows and strong magnification: navigation above the page, and the page scrolls as a whole. */
@media (max-width: 720px) {
  header {
    flex-wrap: wrap;
    gap: 0 0.5rem;
    padding-left: 1rem;
  }
  /* Logo, club and buttons share the first row, so that the menu is at the top right as in a wide window. */
  header > :is(strong, .event) {
    /* Without it, a long word would push the buttons into the next row. */
    min-width: 0;
    margin: 0;
    font-size: 1rem;
    hyphens: auto;
    overflow-wrap: anywhere;
  }
  /* The logo says enough here. Screen readers still read the name. */
  header > .club-logo + strong {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
  }
  .states {
    flex-basis: 100%;
    flex-wrap: wrap;
    row-gap: 0;
    order: 1;
  }
  .state {
    padding: 0;
  }
  .buttons {
    margin-left: auto;
    gap: 0;
    min-height: 52px;
    align-items: center;
  }
  nav {
    /* The entries of an event do not fit next to each other on a phone, so they go on in a second row. */
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(5.5rem, 1fr));
    width: auto;
    border-right: 0;
    border-bottom: 1px solid var(--line);
  }
  main {
    /* The whole page scrolls here. If this part could scroll as well, nothing in it would stay at the top of the window. */
    overflow: visible;
    padding: 0 1rem 1rem;
  }
}
</style>
