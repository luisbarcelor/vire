import { useState } from 'react'
import { ApiError } from '../api'
import { resetPassword } from './account'
import { EmailField, Errors, PasswordField, ScreenHeading } from './fields'
import ForgotPassword from './ForgotPassword'
import { useSubmit } from './useSubmit'

type Props = {
  /** What follows the "?" in the emailed link. */
  linkValues: string
  onReset: () => void
}

function ResetPassword({ linkValues, onReset }: Props) {
  const link = new URLSearchParams(linkValues)
  const email = link.get('email') ?? ''
  const token = link.get('token') ?? ''

  const [password, setPassword] = useState('')
  const [status, setStatus] = useState<'open' | 'dead' | 'done'>(email && token ? 'open' : 'dead')
  const { error, submit, isPending } = useSubmit(async () => {
    try {
      await resetPassword(email, token, password)
    } catch (e) {
      if (e instanceof ApiError && e.status === 410) {
        setStatus('dead')
        return
      }
      throw e
    }
    setStatus('done')
    onReset()
  })

  if (status === 'dead') {
    return <ForgotPassword startingEmail={email} hasDeadLink />
  }

  if (status === 'done') {
    return (
      <>
        <ScreenHeading>Your password is changed</ScreenHeading>
        <p>
          <strong>{email}</strong> has been signed out on every device. Sign in with the new password.
        </p>
        <a href="#sign-in" className="button primary">
          Sign in
        </a>
      </>
    )
  }

  return (
    <>
      <ScreenHeading>Choose a new password</ScreenHeading>
      <form action={submit}>
        {/* Shown so that people see which account it is, and password managers update the right one. */}
        <EmailField value={email} />
        <PasswordField value={password} onChange={setPassword} errors={error.fields.password} isNew />
        <Errors messages={error.message ? [error.message] : []} />

        <button type="submit" className="primary" disabled={isPending}>
          {isPending ? 'One moment…' : 'Change password'}
        </button>
      </form>
    </>
  )
}

export default ResetPassword
