import { api, ApiError } from '../api'

export type Account = { email: string }

/** The signed-in account, or null when nobody is signed in. */
export async function getAccount(): Promise<Account | null> {
  try {
    return await api<Account>('/account')
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) {
      return null
    }
    throw error
  }
}

export const isSignUpOpen = async () => (await api<{ open: boolean }>('/account/sign-up')).open

/** Asks for the email with the link that finishes the sign-up. */
export const signUp = (email: string) => api<void>('/account/sign-up', 'POST', { email })

export const finishSignUp = (email: string, token: string, password: string) =>
  api<Account>('/account/finish-sign-up', 'POST', { email, token, password })

export const signIn = (email: string, password: string) =>
  api<Account>('/account/sign-in', 'POST', { email, password })

/** Deletes the signed-in account and all its data. */
export const deleteAccount = (password: string) => api<void>('/account/delete', 'POST', { password })

export const signOut = () => api<void>('/account/sign-out', 'POST')

export const forgotPassword = (email: string) => api<void>('/account/forgot-password', 'POST', { email })

export const resetPassword = (email: string, token: string, password: string) =>
  api<void>('/account/reset-password', 'POST', { email, token, password })
