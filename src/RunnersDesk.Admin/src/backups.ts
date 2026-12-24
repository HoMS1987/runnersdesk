/** The backups of the database, for the header, the overview and the settings (ADR 0041). */
import { inject, onMounted, onUnmounted, provide, ref, watch, type InjectionKey, type Ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useTiming } from './timing'

/** One backup as the server lists it. */
export interface BackupView {
  /** File name; identifies it. */
  name: string
  /** Unix ms. */
  createdAt: number
  /** Bytes. */
  size: number
}

/** A USB drive at the computer the server runs on. */
export interface Drive {
  /** Root folder, for example `E:\`; identifies it. */
  root: string
  /** Name of the drive; can be empty. */
  label: string
}

/** Answer of GET /api/backups. */
export interface BackupOverview {
  /** False with PostgreSQL, which its operator backs up; everything else is empty then. */
  supported: boolean
  /** The newest first. */
  backups: BackupView[]
  /** When the newest backup was last compared with the data, Unix ms. */
  checkedAt: number | null
  /** The last attempt failed. */
  failed: boolean
  /** Last copy to a USB drive, Unix ms. */
  copiedAt: number | null
  /** It is time for a copy to a USB drive. */
  copyDue: boolean
  /** The page is open on the computer the server runs on; only there a USB drive helps. */
  atServer: boolean
  drives: Drive[]
}

/** What the pages get from {@link useBackups}. */
export interface Backups {
  /** Last loaded state; kept while a later load fails, null before the first one. */
  overview: Readonly<Ref<BackupOverview | null>>
  /** True after a failed load until the next successful one. */
  loadFailed: Readonly<Ref<boolean>>
  /** Loads the state now, for example after a change. */
  reload: () => Promise<void>
}

/** The server backs up once an hour, so a minute is soon enough for the header. */
const reloadIntervalMs = 60_000

const backupsKey: InjectionKey<Backups> = Symbol('backups')

/**
 * Keeps the state up to date while the calling component is mounted and offers it to everything inside it.
 * @param allowed Whether the person may see the backups. Without that nothing is asked, and nothing stays from before.
 */
export function provideBackups(allowed: () => boolean): Backups {
  const overview = ref<BackupOverview | null>(null)
  const loadFailed = ref(false)
  let timer: ReturnType<typeof setInterval> | undefined
  /** Counts loads so a slow, older answer cannot overwrite a newer one. */
  let generation = 0

  async function reload(): Promise<void> {
    const mine = ++generation
    if (!allowed()) {
      overview.value = null
      loadFailed.value = false
      return
    }
    try {
      const response = await fetch('/api/backups')
      if (!response.ok) throw new Error(`HTTP ${response.status}`)
      const body = (await response.json()) as BackupOverview
      if (mine !== generation) return
      overview.value = body
      loadFailed.value = false
    } catch {
      if (mine === generation) loadFailed.value = true
    }
  }

  watch(allowed, reload)
  onMounted(() => {
    void reload()
    timer = setInterval(reload, reloadIntervalMs)
  })
  onUnmounted(() => {
    clearInterval(timer)
    generation++
  })

  const backups: Backups = { overview, loadFailed, reload }
  provide(backupsKey, backups)
  return backups
}

/** The state of the surrounding {@link provideBackups}. */
export function useBackups(): Backups {
  const backups = inject(backupsKey)
  if (!backups) throw new Error('useBackups needs provideBackups in a component around it')
  return backups
}

/** Midnight before a time, on the clock of this computer. */
function dayOf(time: number): number {
  return new Date(time).setHours(0, 0, 0, 0)
}

/** Ways to write when something happened, seen from the clock of the server. */
export function useWhen(clockAhead: Readonly<Ref<number>> = useTiming().clockAhead) {
  const { t, d } = useI18n()

  /** Days since then by the calendar; rounded, because a day can have 23 or 25 hours. */
  const daysSince = (time: number) => Math.round((dayOf(Date.now() + clockAhead.value) - dayOf(time)) / 86_400_000)

  return {
    /** "heute, 09:07", "gestern, 18:42" or "20.12.2026, 18:42"; with seconds on request. */
    when(time: number, format: 'time' | 'seconds' = 'time'): string {
      const days = daysSince(time)
      const values = { time: d(time, format), date: d(time, 'date') }
      return t(days === 0 ? 'when.today' : days === 1 ? 'when.yesterday' : 'when.earlier', values)
    },
    /** Only the time today, and only the date for earlier days. */
    whenShort: (time: number) => d(time, daysSince(time) === 0 ? 'time' : 'date'),
  }
}
