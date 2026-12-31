import { useState } from 'react'
import { ApiError } from '../api'
import { type Account, finishSignUp } from './account'
import { EmailField, Errors, PasswordField, ScreenHeading } from './fields'
import SignUp from './SignUp'
import { useSubmit } from './useSubmit'

type Props = {
  /** What follows the "?" in the emailed link. */
  linkValues: string
  onCreated: (account: Account) => void
}

function FinishSignUp({ linkValues, onCreated }: Props) {
  const link = new URLSearchParams(linkValues)
  const email = link.get('email') ?? ''
  const token = link.get('token') ?? ''

  const [password, setPassword] = useState('')
  const [status, setStatus] = useState<'open' | 'dead' | 'used'>(email && token ? 'open' : 'dead')
  const { error, submit, isPending } = useSubmit(async () => {
    try {
      onCreated(await finishSignUp(email, token, password))
    } catch (e) {
      if (e instanceof ApiError && e.status === 410) {
        setStatus('dead')
      } else if (e instanceof ApiError && e.status === 409) {
        setStatus('used')
      } else {
        throw e
      }
    }
  })

  if (status === 'dead') {
    return <SignUp startingEmail={email} hasDeadLink />
  }

  if (status === 'used') {
    return (
      <>
        <ScreenHeading>You already have an account</ScreenHeading>
        <p>
          There's already a Vire account for <strong>{email}</strong>. If you've just created it, sign in with the password
          you chose.
        </p>
        <a href="#sign-in" className="button primary">
          Sign in
        </a>
      </>
    )
  }

  return (
    <>
      <ScreenHeading>Choose a password</ScreenHeading>
      <form action={submit}>
        {/* Shown so that people see which address they confirm, and password managers save the right one. */}
        <EmailField value={email} />
        <PasswordField value={password} onChange={setPassword} errors={error.fields.password} isNew />
        <Errors messages={error.message ? [error.message] : []} />

        <button type="submit" className="primary" disabled={isPending}>
          {isPending ? 'One moment…' : 'Create account'}
        </button>
      </form>
    </>
  )
}

export default FinishSignUp
