import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, expect, test } from 'vitest'
import App from '../App'
import { account, fakeApi, password, replies, sentTo } from '../fakeApi'

fakeApi()

beforeEach(() => {
  window.location.hash = '#delete-account'
  replies['GET /api/account'] = { body: account }
})

async function confirm() {
  await userEvent.type(await screen.findByLabelText('Password'), password)
  await userEvent.type(screen.getByLabelText('Type DELETE to confirm'), 'DELETE')
  await userEvent.click(deleteButton())
}

const deleteButton = () => screen.getByRole<HTMLButtonElement>('button', { name: 'Delete my account' })

test('explains the deletion, asks for the password and signs out', async () => {
  window.location.hash = ''
  render(<App />)
  await userEvent.click(await screen.findByRole('link', { name: 'Delete my account' }))

  expect(await screen.findByText("It can't be undone.")).toBeTruthy()
  expect(screen.getByLabelText<HTMLInputElement>('Email').value).toBe(account.email)
  expect(sentTo('/api/account/delete')).toEqual([])

  replies['GET /api/account'] = { status: 401 }
  await confirm()

  expect(await screen.findByRole('heading', { name: 'Your account is deleted' })).toBeTruthy()
  expect(sentTo('/api/account/delete')).toEqual([{ password }])

  await userEvent.click(screen.getByRole('link', { name: 'Go to the home page' }))
  expect(await screen.findByText('Work in progress')).toBeTruthy()
})

test('waits for the word DELETE', async () => {
  render(<App />)
  await userEvent.type(await screen.findByLabelText('Password'), `${password}{Enter}`)
  const word = screen.getByLabelText('Type DELETE to confirm')

  expect(deleteButton().disabled).toBe(true)
  await userEvent.type(word, 'DELET')
  expect(deleteButton().disabled).toBe(true)
  expect(sentTo('/api/account/delete')).toEqual([])

  await userEvent.clear(word)
  await userEvent.type(word, 'delete ')
  expect(deleteButton().disabled).toBe(false)
})

test('can be cancelled', async () => {
  render(<App />)
  await userEvent.click(await screen.findByRole('link', { name: 'Cancel' }))

  expect(await screen.findByRole('heading', { name: 'Welcome to Vire' })).toBeTruthy()
  expect(sentTo('/api/account/delete')).toEqual([])
})

test('keeps the account when the password is wrong', async () => {
  replies['POST /api/account/delete'] = { status: 400, body: { errors: { password: ['Wrong password.'] } } }
  render(<App />)
  await confirm()

  expect(await screen.findByText('Wrong password.')).toBeTruthy()
  expect(screen.getByRole('heading', { name: 'Delete your account' })).toBeTruthy()
  expect(deleteButton().disabled).toBe(false)
})

test('asks to sign in when the session has ended', async () => {
  replies['POST /api/account/delete'] = { status: 401 }
  render(<App />)
  await screen.findByLabelText('Password')
  replies['GET /api/account'] = { status: 401 }
  await confirm()

  expect(await screen.findByRole('heading', { name: 'Sign in' })).toBeTruthy()
})

test('never says that the account is deleted while signed in', async () => {
  window.location.hash = '#account-deleted'
  render(<App />)

  expect(await screen.findByText(account.email)).toBeTruthy()
  expect(screen.queryByText('Your account is deleted')).toBeNull()
})
