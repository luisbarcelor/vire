import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import App from '../App'
import { account, fakeApi, password, replies, sentTo } from '../fakeApi'

const ask = '/api/account/sign-up'
const finish = '/api/account/finish-sign-up'
const token = 'CfDJ8+a/b=='

fakeApi()

function open(hash: string) {
  window.location.hash = hash
  render(<App />)
}

const openLink = (email = account.email) =>
  open(`#finish-sign-up?email=${encodeURIComponent(email)}&token=${encodeURIComponent(token)}`)

const emailField = () => screen.findByLabelText<HTMLInputElement>('Email')

async function askForLink(email = account.email) {
  const field = await emailField()
  await userEvent.clear(field)
  await userEvent.type(field, email)
  await userEvent.click(screen.getByRole('button', { name: 'Send link' }))
}

async function createAccount() {
  await userEvent.type(await screen.findByLabelText('Password'), password)
  await userEvent.click(screen.getByRole('button', { name: 'Create account' }))
}

test('asks for a link from the sign-in screen', async () => {
  open('#sign-in')
  await userEvent.click(await screen.findByRole('link', { name: 'Create an account' }))
  await screen.findByRole('heading', { name: 'Create your account' })
  expect(screen.queryByLabelText('Password')).toBeNull()
  await askForLink()

  const heading = await screen.findByRole('heading', { name: 'Check your email' })
  expect(document.activeElement).toBe(heading)
  expect(screen.getByText(account.email)).toBeTruthy()
  expect(screen.getByText(/junk folder/)).toBeTruthy()
  expect(sentTo(ask)).toEqual([{ email: account.email }])

  await userEvent.click(screen.getByRole('link', { name: 'Back' }))
  expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeTruthy()
})

test('still says that the email is pending after a reload', async () => {
  open('#sign-up')
  await askForLink()
  await screen.findByRole('heading', { name: 'Check your email' })

  cleanup()
  render(<App />)

  expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
  expect(screen.getByText(account.email)).toBeTruthy()
})

test('works when the browser blocks storage', async () => {
  vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
    throw new Error('Blocked')
  })
  vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
    throw new Error('Blocked')
  })
  open('#sign-up')
  await askForLink()

  expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
})

test('lets a mistyped address be changed', async () => {
  open('#sign-up')
  await askForLink('anna@example.com')
  await userEvent.click(await screen.findByRole('button', { name: 'Ask again or change the address' }))
  expect((await emailField()).value).toBe('anna@example.com')
  await askForLink()

  expect(await screen.findByText(account.email)).toBeTruthy()
  expect(sentTo(ask)).toEqual([{ email: 'anna@example.com' }, { email: account.email }])
})

test('shows a rejected email next to its field', async () => {
  replies[`POST ${ask}`] = { status: 400, body: { errors: { email: ['Enter a valid email address.'] } } }
  open('#sign-up')
  await askForLink()

  expect(await screen.findByText('Enter a valid email address.')).toBeTruthy()
  expect((await emailField()).getAttribute('aria-invalid')).toBe('true')
})

test('says so when sign-up is closed', async () => {
  replies[`GET ${ask}`] = { body: { open: false } }
  open('#sign-up')

  expect(await screen.findByText('Sign-up is closed for now.')).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Send link' })).toBeNull()
})

test('creates the account with the emailed link', async () => {
  const email = 'ana+vire@example.com'
  sessionStorage.setItem('pending-sign-up', email)
  openLink(email)

  expect((await emailField()).value).toBe(email)
  expect(screen.getByText(/At least 15 characters/)).toBeTruthy()
  expect(sentTo(finish)).toEqual([])
  await createAccount()

  expect(await screen.findByRole('heading', { name: 'Welcome to Vire' })).toBeTruthy()
  expect(sentTo(finish)).toEqual([{ email, token, password }])
  expect(window.location.hash).toBe('')
  expect(sessionStorage).toHaveLength(0)
})

test('leaves the account that was signed in for the new one', async () => {
  replies['GET /api/account'] = { body: { email: 'eva@example.com' } }
  openLink()
  await createAccount()

  expect(await screen.findByText(account.email)).toBeTruthy()
  expect(screen.queryByText('eva@example.com')).toBeNull()
})

test("works when the session can't be loaded", async () => {
  replies['GET /api/account'] = 'offline'
  openLink()
  await createAccount()

  expect(await screen.findByRole('heading', { name: 'Welcome to Vire' })).toBeTruthy()
})

test('stays signed in when the first session check ends late', async () => {
  replies['GET /api/account'] = 'stuck'
  const timeout = new AbortController()
  vi.spyOn(AbortSignal, 'timeout').mockReturnValue(timeout.signal)
  openLink()
  await createAccount()
  await screen.findByRole('heading', { name: 'Welcome to Vire' })

  timeout.abort()
  await new Promise((resolve) => setTimeout(resolve, 20))

  expect(screen.getByRole('heading', { name: 'Welcome to Vire' })).toBeTruthy()
})

test('keeps the link after a rejected password', async () => {
  replies[`POST ${finish}`] = { status: 400, body: { errors: { password: ['Too easy to guess.'] } } }
  openLink()
  await createAccount()
  expect(await screen.findByText('Too easy to guess.')).toBeTruthy()

  replies[`POST ${finish}`] = { body: account }
  await userEvent.click(screen.getByRole('button', { name: 'Create account' }))

  expect(await screen.findByRole('heading', { name: 'Welcome to Vire' })).toBeTruthy()
})

test.each([
  { reply: 'offline' as const, message: /Can't reach Vire/ },
  { reply: { status: 403, body: { detail: 'Sign-up is closed for now.' } }, message: 'Sign-up is closed for now.' },
])('explains the problem and keeps what was typed ($message)', async ({ reply, message }) => {
  replies[`POST ${finish}`] = reply
  openLink()
  await createAccount()

  expect(await screen.findByText(message)).toBeTruthy()
  expect(screen.getByLabelText<HTMLInputElement>('Password').value).toBe(password)
})

test('leads to sign-in when the account exists', async () => {
  replies[`POST ${finish}`] = { status: 409 }
  openLink()
  await createAccount()

  expect(await screen.findByRole('heading', { name: 'You already have an account' })).toBeTruthy()
  await userEvent.click(screen.getByRole('main').querySelector('a')!)
  expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeTruthy()
})

test('offers a new link when this one has expired', async () => {
  replies[`POST ${finish}`] = { status: 410 }
  openLink()
  await createAccount()

  expect(await screen.findByRole('heading', { name: 'This link no longer works' })).toBeTruthy()
  await userEvent.click(screen.getByRole('button', { name: 'Send link' }))

  expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
  expect(sentTo(ask)).toEqual([{ email: account.email }])
})

test.each(['#finish-sign-up', '#finish-sign-up?email=ana%40example.com', `#finish-sign-up?token=${token}`])(
  'offers a new link when this one is incomplete (%s)',
  async (hash) => {
    open(hash)

    expect(await screen.findByRole('heading', { name: 'This link no longer works' })).toBeTruthy()
    expect(screen.queryByLabelText('Password')).toBeNull()
  },
)

test('starts again with a second link opened in the same tab', async () => {
  replies[`POST ${finish}`] = { status: 410 }
  openLink()
  await createAccount()
  await screen.findByRole('heading', { name: 'This link no longer works' })

  window.location.hash = '#finish-sign-up?email=ana%40example.com&token=another'

  await waitFor(() => expect(screen.getByLabelText<HTMLInputElement>('Password').value).toBe(''))
})
