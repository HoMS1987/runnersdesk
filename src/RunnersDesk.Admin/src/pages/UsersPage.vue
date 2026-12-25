<script setup lang="ts">
/** Who may work with the program: inviting, changing and removing (design "Anmeldung", "Benutzer"). */
import { computed, nextTick, ref, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import AppIcon from '../AppIcon.vue'
import { useWhen } from '../backups'
import InvitationDialog from '../InvitationDialog.vue'
import { send, useSession } from '../session'
import StatusMessage from '../StatusMessage.vue'

/** A user as GET /api/users lists them. */
interface User {
  id: string
  name: string
  /** Names of the tasks. A newer server may know some that have no text here. */
  tasks: string[]
  /** Last sign-in in Unix milliseconds; null if there was none. */
  lastSignInAt: number | null
  /** False until the person has accepted the invitation. */
  hasPassword: boolean
  /** Until when an open link can be used; null if there is none. */
  invitedUntil: number | null
  /** It is the person who is signed in here. */
  isSelf: boolean
  /** The person may do everything in the club, also manage users. */
  runsClub: boolean
}

const { t, te } = useI18n()
const { session, reload, can } = useSession()
const { when } = useWhen()

const users = ref<User[] | null>(null)
/** Tasks a user can get, in the order of the server. */
const tasks = ref<string[]>([])
const loadFailed = ref(false)
/** Counts loads so a slow, older answer cannot overwrite a newer one. */
let generation = 0
/** The load started last. */
let newest: Promise<void> | undefined

/** Asks for the list. Completes only with the newest one, also if another load overtakes this one. */
function load(): Promise<void> {
  return (newest = ask())
}

async function ask(): Promise<void> {
  if (!can('ManageUsers')) return
  const mine = ++generation
  try {
    const response = await fetch('/api/users')
    if (!response.ok) throw new Error(`HTTP ${response.status}`)
    const body = (await response.json()) as { users: User[]; tasks: string[] }
    if (mine !== generation) return newest
    users.value = body.users
    tasks.value = body.tasks
    loadFailed.value = false
  } catch {
    if (mine !== generation) return newest
    loadFailed.value = true
  }
}
// The server makes every page ask for its session again when somebody has accepted, changed or left.
watch(session, load, { immediate: true })

const taskNames = (names: string[]) => names.map((task) => (te(`tasks.${task}`) ? t(`tasks.${task}`) : task)).join(', ')

/** If this one person forgets the password, only the key on paper helps. */
const needsSecond = computed(() => (users.value?.filter((user) => user.runsClub && (user.hasPassword || user.invitedUntil)).length ?? 2) < 2)

const busy = ref(false)
/** Key of the text for what went wrong. */
const problem = ref('')
/** What has worked. */
const message = ref('')
/** Name of a person who runs the club no longer and may know the key for the emergency. */
const left = ref('')

/** The user in the form; null for a new one. It stays after the dialog was closed, see BackupsPage. */
const edited = ref<User | null>(null)
const name = ref('')
const chosen = ref<string[]>([])
const form = useTemplateRef('form')
/** Whether the form is open; it shows problems itself then. */
const formOpen = ref(false)
const removal = useTemplateRef('removal')
const invitation = useTemplateRef('invitation')

/** Opens the form for a user, or without one for an invitation. */
async function edit(user: User | null): Promise<void> {
  edited.value = user
  name.value = user?.name ?? ''
  chosen.value = user?.tasks.filter((task) => tasks.value.includes(task)) ?? []
  problem.value = message.value = ''
  await nextTick()
  formOpen.value = true
  form.value?.showModal()
}

/** The form was closed, also with Escape. What went wrong in it is over. */
function onFormClosed(): void {
  if (!formOpen.value) return
  formOpen.value = false
  problem.value = ''
}

/** Closes the form. */
function closeForm(): void {
  form.value?.close()
  // The browser tells about the closing only some time later.
  onFormClosed()
}

/**
 * Sends a request and says what went wrong.
 * @param request The request.
 * @param done What follows if it has worked.
 */
async function run(request: () => Promise<Response>, done: (response: Response) => unknown): Promise<void> {
  if (busy.value) return
  busy.value = true
  problem.value = message.value = left.value = ''
  try {
    const response = await request()
    if (response.status === 409) problem.value = `users.refused.${((await response.json()) as { reason: string }).reason}`
    else if (response.status === 404) problem.value = 'users.refused.Unknown'
    else if (!response.ok) throw new Error(`HTTP ${response.status}`)
    else await done(response)
  } catch {
    problem.value = 'setup.failed'
  }
  // Whoever changes the own tasks may lose this page.
  await (edited.value?.isSelf ? reload() : load())
  busy.value = false
}

/** Closes the form and shows the link from the answer. */
async function showLink(response: Response, person: string): Promise<void> {
  const { secret } = (await response.json()) as { secret: string }
  closeForm()
  await invitation.value?.open(person, secret)
}

function save(): void {
  if (!chosen.value.length) {
    problem.value = 'users.noTask'
    return
  }
  const body = { name: name.value.trim(), tasks: chosen.value }
  const user = edited.value
  if (user) {
    void run(() => send('PUT', `/api/users/${user.id}`, body), () => {
      closeForm()
      message.value = t('users.saved', { name: body.name })
    }).then(() => {
      // Only the server knows which tasks run the club.
      if (user.runsClub && user.hasPassword && users.value?.find((other) => other.id === user.id)?.runsClub === false) left.value = body.name
    })
  } else void run(() => send('POST', '/api/users', body), (response) => showLink(response, body.name))
}

function inviteAgain(user: User): void {
  void run(() => send('POST', `/api/users/${user.id}/invitation`), (response) => showLink(response, user.name))
}

/** Asks before removing, because it takes effect at once. */
function askRemoval(): void {
  closeForm()
  removal.value?.showModal()
}

function remove(user: User): void {
  void run(() => fetch(`/api/users/${user.id}`, { method: 'DELETE' }), () => {
    message.value = t('users.removed', { name: user.name })
    if (user.runsClub && user.hasPassword) left.value = user.name
  }).then(() => removal.value?.close())
}
</script>

<template>
  <h1>{{ t('pages.users.title') }}</h1>
  <p class="muted lead">{{ t('users.lead') }}</p>
  <p v-if="loadFailed" role="alert">{{ t('users.loadFailed') }}</p>
  <template v-if="users">
    <p v-if="problem && !formOpen" role="alert">{{ t(problem) }}</p>
    <p v-if="left && can('ManageBackups')" class="note left">
      {{ t('users.left', { name: left }) }}
      <RouterLink to="/settings/backup/recovery-key">{{ t('users.newKey') }}</RouterLink>
    </p>
    <p v-if="needsSecond" class="note">{{ t('users.needsSecond') }}</p>
    <div class="rows">
      <div v-for="user in users" :key="user.id">
        <strong>{{ user.name }}<span v-if="user.isSelf" class="muted self">{{ t('users.self') }}</span></strong>
        <span>
          {{ taskNames(user.tasks) }}<br />
          <span class="muted">
            <template v-if="user.hasPassword">{{ user.lastSignInAt ? t('users.lastSignIn', { when: when(user.lastSignInAt) }) : t('users.neverSignedIn') }}</template>
            <template v-else-if="!user.invitedUntil"><AppIcon name="warning" :size="16" /> {{ t('users.expired') }}</template>
            <template v-if="user.invitedUntil">{{ ' ' + t('users.invited', { when: when(user.invitedUntil) }) }}</template>
          </span>
        </span>
        <button type="button" :aria-label="t('users.editOne', { name: user.name })" @click="edit(user)">{{ t('users.edit') }}</button>
      </div>
    </div>
    <div class="form-actions">
      <button type="button" class="primary" @click="edit(null)">{{ t('users.invite') }}</button>
    </div>
  </template>

  <dialog ref="form" aria-labelledby="user-title" @close="onFormClosed">
    <h2 id="user-title">{{ edited ? t('users.editOne', { name: edited.name }) : t('users.invite') }}</h2>
    <form class="stacked" @submit.prevent="save">
      <p v-if="problem" role="alert">{{ t(problem) }}</p>
      <label for="user-name">{{ t('signIn.user') }}</label>
      <input id="user-name" v-model="name" type="text" autocomplete="off" autocapitalize="off" spellcheck="false" maxlength="100" aria-describedby="user-name-hint" required />
      <p id="user-name-hint" class="hint">{{ t('users.nameHint') }}</p>
      <fieldset>
        <legend>{{ t('users.tasks') }}</legend>
        <label v-for="task in tasks" :key="task">
          <input v-model="chosen" type="checkbox" :value="task" />
          <span>
            <strong>{{ taskNames([task]) }}</strong><br />
            <span v-if="te(`taskHelp.${task}.may`)" class="muted">{{ t(`taskHelp.${task}.may`) }}</span>
          </span>
        </label>
      </fieldset>
      <p class="hint">{{ t('users.tasksLater') }}</p>
      <div v-if="edited" class="more">
        <button type="button" class="quiet" :disabled="busy" @click="inviteAgain(edited)">{{ t('users.newLink') }}</button>
        <button type="button" class="quiet" :disabled="busy" @click="askRemoval">{{ t('users.remove') }}</button>
      </div>
      <div class="form-actions">
        <button type="submit" class="primary" :disabled="busy">{{ t(edited ? 'users.save' : 'users.createLink') }}</button>
        <button type="button" @click="closeForm">{{ t('frame.cancel') }}</button>
      </div>
    </form>
  </dialog>

  <dialog ref="removal" aria-labelledby="removal-title">
    <template v-if="edited">
      <h2 id="removal-title">{{ t('users.confirm.title', { name: edited.name }) }}</h2>
      <p>{{ t('users.confirm.effect') }}</p>
      <p v-if="edited.runsClub && edited.hasPassword">{{ t('users.confirm.invitations') }}</p>
      <div class="form-actions">
        <button type="button" class="primary" :disabled="busy" @click="remove(edited)">{{ t('users.remove') }}</button>
        <!-- Has the focus first, so that Enter by habit changes nothing. -->
        <button type="button" autofocus @click="removal?.close()">{{ t('frame.cancel') }}</button>
      </div>
    </template>
  </dialog>

  <InvitationDialog ref="invitation" />
  <StatusMessage v-model="message" />
</template>

<style scoped>
.rows strong {
  overflow-wrap: anywhere;
}
.self {
  margin-left: 0.5rem;
  font-weight: 400;
}
.rows svg {
  vertical-align: -3px;
}
fieldset {
  margin: 1rem 0 0;
  padding: 0;
  border: 0;
}
legend {
  padding: 0;
  font-weight: 650;
}
fieldset label {
  display: flex;
  gap: 0.75rem;
  padding: 0.5rem 0;
}
fieldset input {
  flex: none;
  width: 1.25rem;
  height: 1.25rem;
  min-height: 0;
  margin: 0.125rem 0 0;
  accent-color: var(--primary);
}
.more {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem;
  margin: 0.75rem 0 0 -0.75rem;
}
</style>
