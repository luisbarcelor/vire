import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import App from '../App'
import { account, fakeApi, password, replies, sentTo } from '../fakeApi'

const forgot = '/api/account/forgot-password'
const reset = '/api/account/reset-password'

// Tokens are base64, so they can hold every character that an address treats differently.
const token = 'CfDJ8+a/b=='

fakeApi()

function open(hash: string) {
  window.location.hash = hash
  render(<App />)
}

const openLink = (email = account.email) =>
  open(`#reset-password?email=${encodeURIComponent(email)}&token=${encodeURIComponent(token)}`)

async function changePassword() {
  await userEvent.type(await screen.findByLabelText('Password'), password)
  await userEvent.click(screen.getByRole('button', { name: 'Change password' }))
}

test('asks for a link from the sign-in screen', async () => {
  open('#sign-in')
  await userEvent.click(await screen.findByRole('link', { name: 'Forgot your password?' }))
  await userEvent.type(await screen.findByLabelText('Email'), account.email)
  await userEvent.click(screen.getByRole('button', { name: 'Send link' }))

  const heading = await screen.findByRole('heading', { name: 'Check your email' })
  expect(document.activeElement).toBe(heading)
  expect(screen.getByText(/junk folder/)).toBeTruthy()
  expect(sentTo(forgot)).toEqual([{ email: account.email }])

  await userEvent.click(screen.getByRole('button', { name: 'Ask again' }))
  expect(screen.getByLabelText<HTMLInputElement>('Email').value).toBe(account.email)

  await userEvent.click(screen.getByRole('link', { name: 'Back' }))
  expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeTruthy()
})

test('leads people who never finished signing up to a sign-up link', async () => {
  open('#forgot-password')
  await userEvent.type(await screen.findByLabelText('Email'), account.email)
  await userEvent.click(screen.getByRole('button', { name: 'Send link' }))
  await userEvent.click(await screen.findByRole('link', { name: 'Ask for a new sign-up link' }))

  expect(await screen.findByRole('heading', { name: 'Create your account' })).toBeTruthy()
})

test('shows a rejected email next to its field', async () => {
  replies[`POST ${forgot}`] = { status: 400, body: { errors: { email: ['Enter a valid email address.'] } } }
  open('#forgot-password')
  await userEvent.type(await screen.findByLabelText('Email'), account.email)
  await userEvent.click(screen.getByRole('button', { name: 'Send link' }))

  expect(await screen.findByText('Enter a valid email address.')).toBeTruthy()
  expect(screen.getByLabelText('Email').getAttribute('aria-invalid')).toBe('true')
})

test('changes the password with the emailed link', async () => {
  const email = 'ana+vire@example.com'
  openLink(email)

  expect((await screen.findByLabelText<HTMLInputElement>('Email')).value).toBe(email)
  expect(sentTo(reset)).toEqual([])
  await changePassword()

  expect(await screen.findByRole('heading', { name: 'Your password is changed' })).toBeTruthy()
  expect(sentTo(reset)).toEqual([{ email, token, password }])
})

test('works while signed in, and then asks to sign in again', async () => {
  replies['GET /api/account'] = { body: account }
  openLink()
  await screen.findByLabelText('Password')
  replies['GET /api/account'] = { status: 401 }
  await changePassword()

  await userEvent.click(await screen.findByRole('link', { name: 'Sign in' }))

  expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeTruthy()
  expect(screen.queryByText('Welcome to Vire')).toBeNull()
})

test("works when the session can't be loaded", async () => {
  replies['GET /api/account'] = 'offline'
  openLink()
  await changePassword()

  expect(await screen.findByRole('heading', { name: 'Your password is changed' })).toBeTruthy()
})

test('keeps the link after a rejected password', async () => {
  replies[`POST ${reset}`] = { status: 400, body: { errors: { password: ['Too easy to guess.'] } } }
  openLink()
  await changePassword()

  expect(await screen.findByText('Too easy to guess.')).toBeTruthy()

  replies[`POST ${reset}`] = { status: 204 }
  await userEvent.click(screen.getByRole('button', { name: 'Change password' }))

  expect(await screen.findByRole('heading', { name: 'Your password is changed' })).toBeTruthy()
})

test('keeps what was typed when the connection fails', async () => {
  replies[`POST ${reset}`] = 'offline'
  openLink()
  await changePassword()

  expect(await screen.findByText(/Can't reach Vire/)).toBeTruthy()
  expect(screen.getByLabelText<HTMLInputElement>('Password').value).toBe(password)
})

test('offers a new link when this one is used or expired', async () => {
  replies[`POST ${reset}`] = { status: 410, body: { detail: 'This link no longer works. Ask for a new one.' } }
  openLink()
  await changePassword()

  expect(await screen.findByRole('heading', { name: 'This link no longer works' })).toBeTruthy()
  await userEvent.click(screen.getByRole('button', { name: 'Send link' }))

  expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
  expect(sentTo(forgot)).toEqual([{ email: account.email }])
})

test.each(['#reset-password', '#reset-password?email=ana%40example.com', `#reset-password?token=${token}`])(
  'offers a new link when this one is incomplete (%s)',
  async (hash) => {
    open(hash)

    expect(await screen.findByRole('heading', { name: 'This link no longer works' })).toBeTruthy()
    expect(screen.queryByLabelText('Password')).toBeNull()
  },
)

test('starts again with a second link opened in the same tab', async () => {
  replies[`POST ${reset}`] = { status: 410 }
  openLink()
  await changePassword()
  await screen.findByRole('heading', { name: 'This link no longer works' })

  window.location.hash = '#reset-password?email=ana%40example.com&token=another'

  expect((await screen.findByLabelText<HTMLInputElement>('Password')).value).toBe('')
})
