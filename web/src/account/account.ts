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

export const signUp = (email: string, password: string) =>
  api<Account>('/account/sign-up', 'POST', { email, password })

export const signIn = (email: string, password: string) =>
  api<Account>('/account/sign-in', 'POST', { email, password })

export const signOut = () => api<void>('/account/sign-out', 'POST')

export const forgotPassword = (email: string) => api<void>('/account/forgot-password', 'POST', { email })

export const resetPassword = (email: string, token: string, password: string) =>
  api<void>('/account/reset-password', 'POST', { email, token, password })
