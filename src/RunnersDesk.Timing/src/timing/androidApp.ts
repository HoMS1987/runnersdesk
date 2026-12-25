/** The Android app that the server hands out, also without internet (ADR 0018). */

/** Address of the file on the server. */
export const ANDROID_APP_URL = '/api/android-app'

/** Whether the server has the app; the server of a developer has none. False if it cannot be asked. */
export async function hasAndroidApp(fetchFn: typeof fetch = fetch): Promise<boolean> {
  try {
    return (await fetchFn(ANDROID_APP_URL, { method: 'HEAD' })).ok
  } catch {
    return false
  }
}
