// Lasts as long as the tab, so that "Check your email" survives a reload: phones often reload a tab after switching
// to the mail app. Browsers can block storage, and then only the reload is lost.
const key = 'pending-sign-up'

/** The email that a sign-up link was sent to from this tab, if it's still to be confirmed. */
export function getPendingEmail(): string | null {
  try {
    return sessionStorage.getItem(key)
  } catch {
    return null
  }
}

export function savePendingEmail(email: string) {
  try {
    sessionStorage.setItem(key, email)
  } catch {
    // Nothing to do.
  }
}

export function clearPendingEmail() {
  try {
    sessionStorage.removeItem(key)
  } catch {
    // Nothing to do.
  }
}
