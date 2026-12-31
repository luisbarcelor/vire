import { cleanup } from '@testing-library/react'
import { afterEach, beforeEach, vi } from 'vitest'

type Reply = { status?: number; body?: unknown } | 'offline' | 'stuck'

export const account = { email: 'ana@example.com' }
export const password = 'correct horse battery'

/** What the API answers, by method and address. Each test starts signed out and can change it. */
export const replies: Record<string, Reply> = {}

const defaultReplies: Record<string, Reply> = {
  'GET /api/account': { status: 401 },
  'GET /api/account/sign-up': { body: { open: true } },
  'POST /api/account/sign-up': { status: 204 },
  'POST /api/account/finish-sign-up': { body: account },
  'POST /api/account/sign-in': { body: account },
  'POST /api/account/sign-out': { status: 204 },
  'POST /api/account/forgot-password': { status: 204 },
  'POST /api/account/reset-password': { status: 204 },
  'POST /api/account/delete': { status: 204 },
}

const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
  const reply = replies[`${init?.method ?? 'GET'} ${url}`]
  if (!reply || reply === 'offline') {
    throw new TypeError('Failed to fetch')
  }
  if (reply === 'stuck') {
    return new Promise<Response>((_, reject) => {
      init?.signal?.addEventListener('abort', () => reject(init.signal!.reason))
    })
  }
  const { status = 200, body } = reply
  return new Response(body === undefined ? null : JSON.stringify(body), { status })
})

/** The bodies sent to an address, in order. */
export const sentTo = (url: string): unknown[] =>
  fetchMock.mock.calls
    .filter(([called, init]) => called === url && init?.body)
    .map(([, init]) => JSON.parse(init!.body as string))

export function fakeApi() {
  beforeEach(() => {
    Object.assign(replies, defaultReplies)
    fetchMock.mockClear()
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => {
    cleanup()
    sessionStorage.clear()
    vi.unstubAllGlobals()
    vi.restoreAllMocks()
  })
}
