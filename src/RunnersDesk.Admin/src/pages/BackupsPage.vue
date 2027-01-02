<script setup lang="ts">
/** Backing up, copying to a USB drive, downloading and restoring. */
import { computed, nextTick, onMounted, onUnmounted, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from '../AppIcon.vue'
import { useBackups, useWhen, type BackupView, type Drive } from '../backups'
import { megabytes } from '../i18n'
import { runMark } from '../mark'
import { useSession } from '../session'
import StatusMessage from '../StatusMessage.vue'
import TakeAlong from '../TakeAlong.vue'

const { t, n } = useI18n()
const { overview, loadFailed, reload } = useBackups()
const { when } = useWhen()
const { warning } = useSession()

/** While this page is open, a USB drive that is plugged in should show up without a click. */
const driveIntervalMs = 5000
let driveTimer: ReturnType<typeof setInterval> | undefined
onMounted(() => {
  void reload()
  driveTimer = setInterval(reload, driveIntervalMs)
})
onUnmounted(() => clearInterval(driveTimer))

const newest = computed(() => overview.value?.backups[0])
/** Set if the data was still the same some time after the last backup, so that an old one does not look forgotten. */
const unchangedUntil = computed(() => {
  const checkedAt = overview.value?.checkedAt
  return checkedAt && newest.value && checkedAt - newest.value.createdAt >= 60_000 ? checkedAt : null
})

/** The backups with their name for people. Restoring often makes several within a minute; those need the seconds. */
const rows = computed(() => {
  const all = overview.value?.backups ?? []
  const minuteOf = (backup: BackupView) => Math.floor(backup.createdAt / 60_000)
  return all.map((backup) => {
    const alone = all.filter((other) => minuteOf(other) === minuteOf(backup)).length === 1
    return { ...backup, from: when(backup.createdAt, alone ? 'time' : 'seconds') }
  })
})

/** The drive chosen by hand; only asked for if there are several. */
const chosenRoot = ref('')
const drive = computed(() => overview.value?.drives.find((d) => d.root === chosenRoot.value) ?? overview.value?.drives[0])
/** "STICK (E:)", or only the folder for a drive without a name. */
const driveName = ({ label, root }: Drive) => (label ? `${label} (${root.replace(/\\$/, '')})` : root)

/** What is running. Everything else waits, because the server does one thing at a time. */
const busy = ref<'' | 'backup' | 'copy' | 'restore'>('')
/** What has worked. */
const message = ref('')
/** Key of the text for what has not. */
const problem = ref('')
const problemText = useTemplateRef('problemText')
// It is at the top, but the button for an old backup can be far below. Not to the edge, where the warning about a lost connection
// would cover it.
watch(problemText, (text) => text?.scrollIntoView({ block: 'center' }))

/**
 * Sends a request and says how it went.
 * @param what Kind of the request; chooses the text for a failure.
 * @param send The request.
 * @param done The text if it has worked.
 */
async function run(what: 'backup' | 'copy' | 'restore', send: () => Promise<Response>, done: string): Promise<void> {
  busy.value = what
  message.value = problem.value = warning.value = ''
  let worked = false
  try {
    const response = await send()
    if (response.status === 409) problem.value = `refused.${((await response.json()) as { reason: string }).reason}`
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else {
      worked = true
      // Restoring ends the session and with it this page, so its message lives outside.
      if (what === 'restore') warning.value = done
      // A copy is less than a backup; the message is enough for it.
      if (what !== 'copy') runMark()
    }
  } catch {
    problem.value = `failed.${what}`
  }
  await reload()
  // Only now, because until then the first row is still the backup before. Whoever downloads it right after the message would
  // take the old one along.
  if (worked && what !== 'restore') message.value = done
  busy.value = ''
}

const post = (path: string, body?: object) =>
  fetch(`/api/backups${path}`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: body && JSON.stringify(body) })

const backUp = () => run('backup', () => post(''), t('backups.done.backup'))
const copy = (to: Drive) => run('copy', () => post('/copy', { root: to.root }), t('backups.done.copy', { drive: driveName(to) }))

/**
 * The restore the dialog asks about. It stays after the dialog was closed: the browser tells about the closing only some time
 * later, and clearing it then would take away what a dialog opened again in the meantime asks about.
 */
const asked = ref<{ name: string; send: () => Promise<Response> } | null>(null)
const dialog = useTemplateRef('dialog')

/** Asks before restoring, because everything newer disappears from view. */
async function ask(name: string, send: () => Promise<Response>): Promise<void> {
  asked.value = { name, send }
  await nextTick()
  dialog.value?.showModal()
}

/** Asks about a file from elsewhere, for example from a USB drive on a new computer. */
function askForFile(event: Event): void {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  // Emptied, so that choosing the same file again counts as a change.
  input.value = ''
  if (file) void ask(file.name, () => fetch('/api/backups/restore', { method: 'PUT', body: file }))
}

async function restore(): Promise<void> {
  if (!asked.value) return
  const { name, send } = asked.value
  dialog.value?.close()
  // The server tells every open page itself that devices and times are different now.
  await run('restore', send, t('backups.done.restore', { name }))
}
</script>

<template>
  <h1>{{ t('pages.backups.title') }}</h1>
  <template v-if="overview && !overview.supported">
    <p class="muted lead">{{ t('backups.byOperator') }}</p>
    <TakeAlong />
  </template>
  <p v-else-if="!overview && loadFailed" role="alert">{{ t('backups.loadFailed') }}</p>
  <template v-else-if="overview">
    <p class="muted lead">{{ t('backups.lead') }}</p>
    <p v-if="problem" ref="problemText" role="alert">{{ t(`backups.${problem}`) }}</p>

    <div class="rows">
      <div>
        <strong>{{ t('backups.last') }}</strong>
        <span v-if="overview.failed" class="state"><span class="warning"><AppIcon name="warning" :size="18" /></span>{{ t('backups.lastFailed') }}</span>
        <span v-else-if="newest" class="state">
          <AppIcon name="done" :size="17" />
          <span>{{ t('backups.checked', { when: when(newest.createdAt) }) }}<span v-if="unchangedUntil" class="muted">{{ ' ' + t('backups.unchanged', { when: when(unchangedUntil) }) }}</span></span>
        </span>
        <span v-else class="muted">{{ t('backups.none') }}</span>
        <button type="button" class="primary" :disabled="!!busy" @click="backUp">{{ t(busy === 'backup' ? 'backups.running' : 'backups.now') }}</button>
      </div>
      <div>
        <strong>{{ t('backups.drive') }}</strong>
        <span class="state">
          <span v-if="overview.copyDue" class="warning"><AppIcon name="warning" :size="18" /></span>
          <AppIcon v-else-if="overview.copiedAt" name="done" :size="17" />
          <span>
            {{ overview.copiedAt ? t('backups.copied', { when: when(overview.copiedAt) }) : t('backups.neverCopied') }}
            <span v-if="!overview.atServer" class="muted">{{ t('backups.elsewhere') }}</span>
            <span v-else-if="!drive" class="muted">{{ t('backups.plugIn') }}</span>
            <select v-else-if="overview.drives.length > 1" :value="drive.root" :aria-label="t('backups.chooseDrive')" @change="chosenRoot = ($event.target as HTMLSelectElement).value">
              <option v-for="d in overview.drives" :key="d.root" :value="d.root">{{ driveName(d) }}</option>
            </select>
          </span>
        </span>
        <button v-if="drive" type="button" :disabled="!!busy" @click="copy(drive)">{{ t(busy === 'copy' ? 'backups.copying' : 'backups.copy') }}</button>
      </div>
    </div>

    <div class="heading">
      <div>
        <h2>{{ t('backups.restoreHeading') }}</h2>
        <p class="muted">{{ t('backups.restoreHint') }}</p>
      </div>
      <!-- The field itself cannot be given our look; the label is the button and the field stays reachable by keyboard. -->
      <label class="button" :class="{ disabled: busy }">
        <input type="file" :disabled="!!busy" @change="askForFile" />{{ t('backups.fromFile') }}
      </label>
    </div>
    <p v-if="busy === 'restore'">{{ t('backups.restoring') }}</p>
    <table v-if="rows.length">
      <thead>
        <tr>
          <th>{{ t('backups.columns.from') }}</th>
          <th class="size">{{ t('backups.columns.size') }}</th>
          <th><span class="hidden">{{ t('backups.columns.actions') }}</span></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="backup in rows" :key="backup.name">
          <td class="when">{{ backup.from }}</td>
          <td class="size">{{ t('backups.megabytes', { size: n(megabytes(backup.size), 'size') }) }}</td>
          <td class="actions">
            <a class="button quiet" :href="`/api/backups/${backup.name}`" download :aria-label="t('backups.downloadOne', { when: backup.from })">
              <AppIcon name="download" :size="18" />{{ t('backups.download') }}
            </a>
            <button
              type="button"
              class="quiet"
              :disabled="!!busy"
              :aria-label="t('backups.restoreOne', { when: backup.from })"
              @click="ask(backup.from, () => post('/restore', { name: backup.name }))"
            >
              {{ t('backups.restore') }}
            </button>
          </td>
        </tr>
      </tbody>
    </table>

    <dialog ref="dialog" aria-labelledby="restore-title">
      <h2 id="restore-title">{{ t('backups.confirm.title', { name: asked?.name }) }}</h2>
      <p>{{ t('backups.confirm.lost') }}</p>
      <p>{{ t('backups.confirm.devices') }}</p>
      <p>{{ t('backups.confirm.access') }}</p>
      <p>{{ t('backups.confirm.users') }}</p>
      <button type="button" class="primary" @click="restore">{{ t('backups.restore') }}</button>
      <!-- Has the focus first, so that Enter by habit changes nothing. -->
      <button type="button" autofocus @click="dialog?.close()">{{ t('backups.confirm.cancel') }}</button>
    </dialog>
    <StatusMessage v-model="message" />
  </template>
</template>

<style scoped>
.state {
  display: flex;
  align-items: center;
  gap: 0.625rem;
}
.state > svg {
  color: var(--primary);
}
.rows button {
  min-width: 11rem;
}
.heading {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 0 1rem;
  margin: 1.25rem 0 0.5rem;
}
.heading h2,
.heading p {
  margin: 0;
}
label {
  position: relative;
}
label input {
  position: absolute;
  inset: 0;
  opacity: 0;
  cursor: pointer;
}
/* The invisible field has the focus, so the frame goes around the label. */
label:focus-within {
  outline: 3px solid var(--accent);
  outline-offset: 2px;
}
table {
  width: 100%;
}
td {
  height: 48px;
}
.when::first-letter {
  text-transform: uppercase;
}
.size {
  text-align: right;
}
td.size {
  color: var(--muted);
}
.actions {
  padding: 0;
  text-align: right;
}
dialog button {
  margin: 0.25rem 0.625rem 0 0;
}
</style>
