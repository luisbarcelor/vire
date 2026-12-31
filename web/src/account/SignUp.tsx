import { useState } from 'react'
import { signUp } from './account'
import { EmailField, Errors, ScreenHeading } from './fields'
import { clearPendingEmail, getPendingEmail, savePendingEmail } from './pendingSignUp'
import { useSubmit } from './useSubmit'

type Props = {
  startingEmail?: string
  /** Whether the person got here from a sign-up link that can't be used. */
  hasDeadLink?: boolean
}

function SignUp({ startingEmail = '', hasDeadLink = false }: Props) {
  const [pendingEmail, setPendingEmail] = useState(hasDeadLink ? null : getPendingEmail)
  const [email, setEmail] = useState(pendingEmail ?? startingEmail)
  const { error, submit, isPending } = useSubmit(async () => {
    await signUp(email)
    savePendingEmail(email)
    setPendingEmail(email)
  })

  function startAgain() {
    clearPendingEmail()
    setPendingEmail(null)
  }

  if (pendingEmail) {
    return (
      <>
        <ScreenHeading>Check your email</ScreenHeading>
        <p>
          We've sent an email to <strong>{pendingEmail}</strong>. Open its link to choose a password and finish creating
          your account. The link works for 24 hours.
        </p>
        <p className="muted">
          Nothing after a few minutes? Look in your junk folder and check the address. We only send a few links an hour.
        </p>
        <button type="button" onClick={startAgain}>
          Ask again or change the address
        </button>
      </>
    )
  }

  return (
    <>
      {hasDeadLink ? (
        <>
          <ScreenHeading>This link no longer works</ScreenHeading>
          <p>Sign-up links work for 24 hours. Ask for another one to finish creating your account.</p>
        </>
      ) : (
        <>
          <ScreenHeading>Create your account</ScreenHeading>
          <p>Enter your email and we'll send you a link to choose a password.</p>
        </>
      )}
      <form action={submit}>
        <EmailField value={email} onChange={setEmail} errors={error.fields.email} />
        <Errors messages={error.message ? [error.message] : []} />

        <button type="submit" className="primary" disabled={isPending}>
          {isPending ? 'One moment…' : 'Send link'}
        </button>
      </form>
      <p>
        Already have an account?{' '}
        <a href="#sign-in" className="link">
          Sign in
        </a>
      </p>
    </>
  )
}

export default SignUp
