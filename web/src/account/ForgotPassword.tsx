import { useState } from 'react'
import { forgotPassword } from './account'
import { EmailField, Errors, ScreenHeading } from './fields'
import { useSubmit } from './useSubmit'

type Props = {
  startingEmail?: string
  /** Whether the person got here from a reset link that can't be used. */
  hasDeadLink?: boolean
}

function ForgotPassword({ startingEmail = '', hasDeadLink = false }: Props) {
  const [email, setEmail] = useState(startingEmail)
  const [isSent, setIsSent] = useState(false)
  const { error, submit, isPending } = useSubmit(async () => {
    await forgotPassword(email)
    setIsSent(true)
  })

  if (isSent) {
    return (
      <>
        <ScreenHeading>Check your email</ScreenHeading>
        <p>
          If <strong>{email.trim()}</strong> has a Vire account, you'll get an email with a link to choose a new
          password. The link works once, for one hour.
        </p>
        <p className="muted">
          Nothing after a few minutes? Look in your junk folder, or ask again. We only send a few links an hour.
        </p>
        <p className="muted">
          Never finished signing up? <a href="#sign-up">Ask for a new sign-up link</a> instead.
        </p>
        <button type="button" onClick={() => setIsSent(false)}>
          Ask again
        </button>
      </>
    )
  }

  return (
    <>
      {hasDeadLink ? (
        <>
          <ScreenHeading>This link no longer works</ScreenHeading>
          <p>
            Links work once, for one hour. If you've just changed your password, <a href="#sign-in">sign in</a> with
            the new one. If not, ask for another link.
          </p>
        </>
      ) : (
        <>
          <ScreenHeading>Forgot your password?</ScreenHeading>
          <p>Enter your email and we'll send you a link to choose a new one.</p>
        </>
      )}
      <form action={submit}>
        <EmailField value={email} onChange={setEmail} errors={error.fields.email} />
        <Errors messages={error.message ? [error.message] : []} />

        <button type="submit" className="primary" disabled={isPending}>
          {isPending ? 'One moment…' : 'Send link'}
        </button>
      </form>
    </>
  )
}

export default ForgotPassword
