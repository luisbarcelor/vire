import { cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import App from './App'

type Reply = { status?: number; body?: unknown } | 'offline' | 'stuck'

let replies: Record<string, Reply>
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

const account = { email: 'ana@example.com' }
const password = 'correct horse battery'

beforeEach(() => {
  replies = {
    'GET /api/account': { status: 401 },
    'GET /api/account/sign-up': { body: { open: true } },
    'POST /api/account/sign-up': { body: account },
    'POST /api/account/sign-in': { body: account },
    'POST /api/account/sign-out': { status: 204 },
  }
  fetchMock.mockClear()
  window.location.hash = '#sign-in'
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

async function fillAndSubmit(button: string) {
  await userEvent.type(await screen.findByLabelText('Email'), account.email)
  await userEvent.type(screen.getByLabelText('Password'), password)
  await userEvent.click(screen.getByRole('button', { name: button }))
}

test('shows the landing page first and opens the sign-in form from it', async () => {
  window.location.hash = ''
  render(<App />)

  expect(await screen.findByText('Work in progress')).toBeTruthy()
  expect(screen.queryByLabelText('Email')).toBeNull()

  await userEvent.click(screen.getByRole('link', { name: 'Sign in' }))
  expect(await screen.findByLabelText('Email')).toBeTruthy()

  await userEvent.click(screen.getByRole('link', { name: 'Back' }))
  expect(await screen.findByText('Work in progress')).toBeTruthy()
})

test.each([
  { open: true, notices: 0 },
  { open: false, notices: 1 },
])('says whether accounts are open (open: $open)', async ({ open, notices }) => {
  window.location.hash = ''
  replies['GET /api/account/sign-up'] = { body: { open } }
  render(<App />)

  await screen.findByText('Work in progress')
  expect(screen.queryAllByText(/Accounts aren't open yet/)).toHaveLength(notices)
})

test('still shows the landing page when the API is down', async () => {
  window.location.hash = ''
  replies['GET /api/account'] = 'offline'
  render(<App />)

  expect(await screen.findByText('Work in progress')).toBeTruthy()
  expect(screen.queryByText("Can't reach Vire right now.")).toBeNull()
})

test('stops waiting for an API that never answers', async () => {
  window.location.hash = ''
  replies['GET /api/account'] = 'stuck'
  const timeout = new AbortController()
  vi.spyOn(AbortSignal, 'timeout').mockReturnValue(timeout.signal)
  render(<App />)
  expect(screen.getByText('Loading…')).toBeTruthy()

  timeout.abort()

  expect(await screen.findByText('Work in progress')).toBeTruthy()
})

test('signs in, then signs out', async () => {
  render(<App />)
  await fillAndSubmit('Sign in')

  expect(await screen.findByText(account.email)).toBeTruthy()
  const [, request] = fetchMock.mock.calls.find(([url]) => url === '/api/account/sign-in')!
  expect(JSON.parse(request!.body as string)).toEqual({ email: account.email, password })

  await userEvent.click(screen.getByRole('button', { name: 'Sign out' }))

  expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeTruthy()
  expect(screen.queryByText(account.email)).toBeNull()
})

test('creates an account', async () => {
  render(<App />)
  await userEvent.click(await screen.findByRole('button', { name: 'Create an account' }))

  expect(screen.getByText(/At least 15 characters/)).toBeTruthy()
  await fillAndSubmit('Create account')

  expect(await screen.findByText(account.email)).toBeTruthy()
})

test('stays signed in after a reload', async () => {
  replies['GET /api/account'] = { body: account }
  render(<App />)

  expect(await screen.findByText(account.email)).toBeTruthy()
})

test('shows a sign-in error and keeps what was typed', async () => {
  replies['POST /api/account/sign-in'] = { status: 401, body: { detail: 'Wrong email or password.' } }
  render(<App />)
  await fillAndSubmit('Sign in')

  expect(await screen.findByText('Wrong email or password.')).toBeTruthy()
  expect(screen.getByLabelText<HTMLInputElement>('Email').value).toBe(account.email)
})

test('shows a field error next to its field', async () => {
  replies['POST /api/account/sign-up'] = {
    status: 400,
    body: { errors: { email: ['An account with this email already exists.'] } },
  }
  render(<App />)
  await userEvent.click(await screen.findByRole('button', { name: 'Create an account' }))
  await fillAndSubmit('Create account')

  expect(await screen.findByText('An account with this email already exists.')).toBeTruthy()
  expect(screen.getByLabelText('Email').getAttribute('aria-invalid')).toBe('true')
  expect(screen.getByLabelText('Password').getAttribute('aria-invalid')).toBe('false')
})

test('explains too many attempts', async () => {
  replies['POST /api/account/sign-in'] = { status: 429 }
  render(<App />)
  await fillAndSubmit('Sign in')

  expect(await screen.findByText(/Too many attempts/)).toBeTruthy()
})

test('hides sign-up while it is closed', async () => {
  replies['GET /api/account/sign-up'] = { body: { open: false } }
  render(<App />)

  expect(await screen.findByText('Sign-up is closed for now.')).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Create an account' })).toBeNull()
})

test('offers to try again when the API is down', async () => {
  replies['GET /api/account'] = 'offline'
  render(<App />)

  expect(await screen.findByText("Can't reach Vire right now.")).toBeTruthy()
  expect(screen.queryByLabelText('Email')).toBeNull()

  replies['GET /api/account'] = { body: account }
  await userEvent.click(screen.getByRole('button', { name: 'Try again' }))

  expect(await screen.findByText(account.email)).toBeTruthy()
})

test("says so when signing out doesn't work", async () => {
  replies['GET /api/account'] = { body: account }
  replies['POST /api/account/sign-out'] = 'offline'
  render(<App />)
  await userEvent.click(await screen.findByRole('button', { name: 'Sign out' }))

  expect(await screen.findByText(/still signed in/)).toBeTruthy()
  expect(screen.getByText(account.email)).toBeTruthy()
})

test('can show the password', async () => {
  render(<App />)
  const field = await screen.findByLabelText<HTMLInputElement>('Password')

  expect(field.type).toBe('password')
  await userEvent.click(screen.getByRole('button', { name: 'Show' }))
  expect(field.type).toBe('text')
})
