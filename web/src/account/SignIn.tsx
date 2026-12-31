import { useState } from 'react'
import { type Account, signIn } from './account'
import { EmailField, Errors, PasswordField } from './fields'
import { useSubmit } from './useSubmit'

type Props = {
  signUpOpen: boolean
  onSignedIn: (account: Account) => void
}

function SignIn({ signUpOpen, onSignedIn }: Props) {
  // Controlled, because React clears uncontrolled fields after every submission, even a rejected one.
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const { error, submit, isPending } = useSubmit(async () => {
    onSignedIn(await signIn(email, password))
  })

  return (
    <>
      <h1>Sign in</h1>
      <form action={submit}>
        <EmailField value={email} onChange={setEmail} errors={error.fields.email} />
        <PasswordField value={password} onChange={setPassword} errors={error.fields.password} isNew={false} />
        <Errors messages={error.message ? [error.message] : []} />

        <button type="submit" className="primary" disabled={isPending}>
          {isPending ? 'One moment…' : 'Sign in'}
        </button>
      </form>
      <p>
        <a href={email ? `#forgot-password?email=${encodeURIComponent(email)}` : '#forgot-password'} className="link">
          Forgot your password?
        </a>
      </p>
      {signUpOpen ? (
        <p>
          New to Vire?{' '}
          <a href="#sign-up" className="link">
            Create an account
          </a>
        </p>
      ) : (
        <p>Sign-up is closed for now.</p>
      )}
    </>
  )
}

export default SignIn
