/** Who is signed in on this browser and what that person may do (design "Anmeldung"). */
import { inject, onMounted, onUnmounted, provide, ref, type InjectionKey, type Ref } from 'vue'

/** A single right, as the server names it (Rights.cs). The interface asks for rights and never for the task of a person. */
export type Right = 'ManageDevices' | 'SeeBackups' | 'ManageBackups' | 'ManageUsers' | 'SeeEvents' | 'ManageEvents' | 'SeeRegistrations' | 'ManageRegistrations' | 'ManageTimes' | 'ManageRunners' | 'DeleteRunners' | 'ExportRunners' | 'ManageTeams' | 'ManageClub' | 'ManageCertificates' | 'ManageAgeClasses'

/** Kinds of characters a club can require in passwords, in the order the pages show them (CharacterKinds.cs). */
export const characterKinds = ['Capital', 'Small', 'Digit', 'Special'] as const
/** One of {@link characterKinds}. */
export type CharacterKind = (typeof characterKinds)[number]

/** Why the server asks for a new password after signing in: the rules of the club, or its age. */
export type NewPasswordReason = 'Rules' | 'Age'

/** Answer of GET /api/session. */
export interface SessionView {
  /** NewClub = nothing is set up; Damaged = nobody can sign in, a backup has to be restored; SignedOut = unknown browser; Locked = times without names; SignedIn = everything allowed. */
  state: 'NewClub' | 'Damaged' | 'SignedOut' | 'Locked' | 'SignedIn'
  /** Name of the club; null before the setup. */
  club: string | null
  /** Id of the logo of the club, for its address; null without one or while nobody is signed in. */
  logo: string | null
  /** Name of the person who is signed in. */
  user: string | null
  /** Names of the tasks of that person. A newer server may know some that have no text here. */
  tasks: string[]
  /** What that person may do. */
  rights: Right[]
  /** The person has to print the recovery key of the club first. */
  needsRecoveryKey: boolean
  /** The club has several users, so signing in needs a name. */
  asksForName: boolean
  /** Fewest characters of a new password. */
  minimumPasswordLength: number
  /** Kinds of characters a new password needs. */
  requiredCharacters: CharacterKind[]
  /** This browser sees the code for connecting devices. */
  mayConnectDevices: boolean
  /** Others in the network could read a password that is typed now. */
  passwordIsExposed: boolean
  /** This browser may end RunnersDesk: somebody is signed in at the laptop itself. */
  canQuit: boolean
  /** A backup can be restored without signing in: there are no data yet, or they are damaged and this is the laptop itself. */
  canRestore: boolean
  /** The server takes no password here, because the connection is not encrypted. */
  needsHttps: boolean
  /** Setting up the club needs the password from the settings of the server. */
  asksForSetupPassword: boolean
}

/** What the pages get from {@link useSession}. */
export interface Session {
  /** Last answer of the server; kept while a later request fails, null before the first one. */
  session: Readonly<Ref<SessionView | null>>
  /** True after a failed request until the next successful one. */
  failed: Readonly<Ref<boolean>>
  /** A message for the bottom of the window. It goes with the page, so whoever changes the page sets it afterwards. */
  notice: Ref<string>
  /** The same for something that did not work or that somebody has to do. It stays until somebody closes it or changes the page. */
  warning: Ref<string>
  /** Why the person who has just signed in should choose a new password; null once that is done or put off. */
  newPassword: Ref<NewPasswordReason | null>
  /** Asks the server again, for example after signing in. */
  reload: () => Promise<void>
  /** True once this browser has ended RunnersDesk. */
  stopped: Readonly<Ref<boolean>>
  /** Remembers that there is no server any more, so that nothing keeps asking for it. */
  stop: () => void
  /** Whether the person may do something; false while nobody is signed in. */
  can: (right: Right) => boolean
}

/** Key for {@link provide}; only tests need it directly. */
export const sessionKey: InjectionKey<Session> = Symbol('session')

/** Tells the server that the page is still open; a session ends 12 hours after the last page was closed. */
const refreshIntervalMs = 60_000
/** The browser often opens before the server is ready, so it asks again soon. */
const retryAfterMs = 2000

/** Keeps the session up to date while the calling component is mounted and offers it to everything inside it. */
export function provideSession(): Session {
  const session = ref<SessionView | null>(null)
  const failed = ref(false)
  const notice = ref('')
  const warning = ref('')
  const newPassword = ref<NewPasswordReason | null>(null)
  const stopped = ref(false)
  let timer: ReturnType<typeof setTimeout> | undefined
  /** Counts requests so a slow, older answer cannot overwrite a newer one. */
  let generation = 0
  /** Set on unmount so a late answer starts no new timer. */
  let disposed = false

  async function reload(): Promise<void> {
    clearTimeout(timer)
    if (stopped.value) return
    const mine = ++generation
    try {
      const response = await fetch('/api/session')
      if (!response.ok) throw new Error(`HTTP ${response.status}`)
      const body = (await response.json()) as SessionView
      if (mine !== generation) return
      session.value = body
      failed.value = false
    } catch {
      if (mine !== generation) return
      failed.value = true
    }
    if (!disposed && !stopped.value) timer = setTimeout(reload, failed.value ? retryAfterMs : refreshIntervalMs)
  }

  function stop(): void {
    stopped.value = true
    generation++
    clearTimeout(timer)
  }

  /** Somebody may have signed in or out in another window. */
  const onFocus = () => void reload()

  onMounted(() => {
    void reload()
    window.addEventListener('focus', onFocus)
  })
  onUnmounted(() => {
    disposed = true
    generation++
    clearTimeout(timer)
    window.removeEventListener('focus', onFocus)
  })

  const provided: Session = { session, failed, notice, warning, newPassword, stopped, stop, reload, can: (right) => session.value?.rights.includes(right) ?? false }
  provide(sessionKey, provided)
  return provided
}

/** The session of the surrounding {@link provideSession}. */
export function useSession(): Session {
  const session = inject(sessionKey)
  if (!session) throw new Error('useSession needs provideSession in a component around it')
  return session
}

/** The key of the text for a refused password or key (422) or too many attempts (429); null for every other answer. */
export async function refusal(response: Response): Promise<string | null> {
  if (response.status === 429) return 'signIn.tooMany'
  if (response.status !== 422) return null
  return `password.refused.${((await response.json()) as { reason: string }).reason}`
}

/** Sends JSON to the server. */
export function send(method: 'POST' | 'PUT' | 'PATCH', path: string, body?: object): Promise<Response> {
  return fetch(path, { method, headers: { 'Content-Type': 'application/json' }, body: body && JSON.stringify(body) })
}
