<script setup lang="ts">
/** The frame around every page: header with the state at a glance, navigation, and the help for the current page. */
import { computed, onMounted, onUnmounted, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute } from 'vue-router'
import AboutDialog from './AboutDialog.vue'
import AppIcon from './AppIcon.vue'
import { provideBackups, useWhen } from './backups'
import BrandMark from './BrandMark.vue'
import { mergeByNumber } from './devices'
import { markRuns, runMark } from './mark'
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

const { t, d } = useI18n()
const route = useRoute()
const { theme, toggle } = useTheme()
const { overview, clockAhead } = provideTiming(props.connect)

const { overview: backups } = provideBackups()
const { whenShort } = useWhen(clockAhead)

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
const main = useTemplateRef('main')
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
  <header>
    <RouterLink to="/" class="logo" :aria-label="t('frame.toOverview')" @click="runMark">
      <BrandMark :key="markRuns" />
    </RouterLink>
    <strong>RunnersDesk</strong>
    <RouterLink v-if="connectedDevices !== null" to="/timing" class="state">
      <AppIcon name="device" :size="18" />{{ t('frame.devices', connectedDevices) }}
    </RouterLink>
    <RouterLink v-if="backups?.supported" to="/settings/backup" class="state backup">
      <template v-if="backups.failed"><AppIcon name="warning" :size="18" />{{ t('frame.backupFailed') }}</template>
      <template v-else><AppIcon name="backup" :size="18" />{{ backedUpAt ? t('frame.backedUp', { when: whenShort(backedUpAt) }) : t('frame.noBackup') }}</template>
    </RouterLink>
    <span class="state clock">{{ t('frame.time', { time: d(now + clockAhead, 'time') }) }}</span>
    <RouterLink to="/settings" class="state settings" :aria-current="route.path.startsWith('/settings') ? 'true' : undefined">
      <AppIcon name="settings" :size="18" />{{ t('frame.settings') }}
    </RouterLink>
    <button type="button" class="state" :aria-label="t('about.title')" aria-haspopup="dialog" @click="about?.open()">
      <AppIcon name="info" :size="18" />{{ t('frame.about') }}
    </button>
    <button
      type="button"
      class="icon"
      :aria-label="t(theme === 'dark' ? 'frame.toLight' : 'frame.toDark')"
      :title="t(theme === 'dark' ? 'frame.toLight' : 'frame.toDark')"
      @click="toggle"
    >
      <!-- Shows where the button leads, not where we are. -->
      <AppIcon :name="theme === 'dark' ? 'sun' : 'moon'" />
    </button>
    <button type="button" class="icon help" popovertarget="help" :aria-label="t('frame.help')" :title="t('frame.help')">
      <span aria-hidden="true">?</span>
    </button>
  </header>

  <nav :aria-label="t('frame.navigation')">
    <RouterLink to="/"><AppIcon name="overview" />{{ t('pages.overview.title') }}</RouterLink>
    <RouterLink to="/timing"><AppIcon name="timing" />{{ t('pages.timing.title') }}</RouterLink>
  </nav>

  <main ref="main" tabindex="-1">
    <p v-if="failed" role="alert">{{ t('status.retrying') }}</p>
    <p v-if="status?.settingsError" role="alert">{{ t('status.settingsError', { message: status.settingsError }) }}</p>
    <RouterView />
  </main>

  <!-- The browser closes it by itself on Escape and on a click elsewhere. -->
  <div v-if="route.meta.page" id="help" popover role="dialog" aria-labelledby="help-title">
    <h2 id="help-title">{{ t(`pages.${route.meta.page}.title`) }}</h2>
    <p>{{ t(`pages.${route.meta.page}.help`) }}</p>
    <p v-if="status" class="muted">{{ t('status.version', { version: status.version }) }}</p>
    <button type="button" popovertarget="help" popovertargetaction="hide">{{ t('frame.close') }}</button>
  </div>

  <AboutDialog ref="about" />
</template>

<style scoped>
header {
  grid-area: header;
  display: flex;
  align-items: center;
  gap: 0.75rem;
  min-height: 52px;
  padding: 0 1rem 0 1.25rem;
  background: var(--surface);
}
strong {
  flex: 1;
  margin-left: 0.5rem;
  font-size: 1.125rem;
  font-weight: 700;
}
.logo {
  display: flex;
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
.settings {
  border-radius: 8px;
}
/* Looks like the links next to it. */
button.state {
  border: 0;
  background: none;
  font-weight: inherit;
}
.settings[aria-current] {
  background: var(--selected);
  color: var(--text);
  font-weight: 650;
}
.clock {
  font-variant-numeric: tabular-nums;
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
  width: 100px;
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
  padding: 1rem 2rem 1.5rem;
}
/* It only gets the focus from the script after a change of the page, never by the Tab key. */
main:focus {
  outline: none;
}

[popover] {
  inset: 60px 1rem auto auto;
  box-sizing: border-box;
  width: min(380px, calc(100vw - 2rem));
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
  }
  nav {
    flex-direction: row;
    width: auto;
    border-right: 0;
    border-bottom: 1px solid var(--line);
  }
  nav a {
    flex: 1;
  }
  main {
    padding: 1rem;
  }
}
</style>
