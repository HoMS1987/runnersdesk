/** Restoring a backup where nobody can sign in: on a new computer and with a damaged database. */
import { ref, type Ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { refusal, useSession } from './session'

/** What the pages get from {@link useRestore}. */
export interface Restore {
  /** A backup is being restored. */
  restoring: Readonly<Ref<boolean>>
  /** Text for what went wrong; empty if nothing did. */
  refused: Ref<string>
  /**
   * Restores a backup and says how to go on; the page that comes next shows the message.
   * @param name What the person calls the backup.
   * @param send The request.
   */
  restore: (name: string, send: () => Promise<Response>) => Promise<void>
  /**
   * Restores the file somebody has chosen in a file field.
   * @param setupPassword What was typed, if the server asks for the password from its settings.
   */
  restoreFile: (event: Event, setupPassword?: string) => Promise<void>
}

/** Nothing to confirm, because nothing is there or nothing of it can be read. */
export function useRestore(): Restore {
  const { t } = useI18n()
  const { session, reload, warning } = useSession()
  const restoring = ref(false)
  const refused = ref('')

  async function restore(name: string, send: () => Promise<Response>): Promise<void> {
    if (restoring.value) return
    restoring.value = true
    refused.value = ''
    try {
      const response = await send()
      const secret = await refusal(response)
      if (secret) refused.value = t(secret)
      else if (response.status === 409) {
        // Texts about a file are the same as on the page for backups.
        refused.value = t(`backups.refused.${((await response.json()) as { reason: string }).reason}`)
      } else {
        // 401: somebody else has set up the club in the meantime.
        if (response.ok || response.status === 401) await reload()
        if (!response.ok) throw new Error(`HTTP ${response.status}`)
        // A backup from before the sign-in has no users; then the club is still missing.
        warning.value = t(session.value?.state === 'NewClub' ? 'setup.restoredWithoutClub' : 'backups.done.restoreHere', { name })
      }
    } catch {
      refused.value = t('setup.restoreFailed')
    }
    restoring.value = false
  }

  return {
    restoring,
    refused,
    restore,
    async restoreFile(event, setupPassword) {
      const input = event.target as HTMLInputElement
      const file = input.files?.[0]
      // Emptied, so that choosing the same file again counts as a change.
      input.value = ''
      if (file) await restore(file.name, () => fetch('/api/backups/restore', {
        method: 'PUT',
        body: file,
        // Encoded, because a header takes only simple letters.
        ...(setupPassword === undefined ? {} : { headers: { 'X-Setup-Password': encodeURIComponent(setupPassword) } }),
      }))
    },
  }
}
