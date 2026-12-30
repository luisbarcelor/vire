import { useState } from 'react'
import { type Account, signIn, signUp } from './account'
import { EmailField, Errors, PasswordField } from './fields'
import { useSubmit } from './useSubmit'

type Props = {
  signUpOpen: boolean
  onSignedIn: (account: Account) => void
}

function AccountForm({ signUpOpen, onSignedIn }: Props) {
  const [mode, setMode] = useState<'sign-in' | 'sign-up'>('sign-in')
  const isSignUp = mode === 'sign-up'

  return (
    <>
      <h1>{isSignUp ? 'Create your account' : 'Sign in'}</h1>
      {/* The key gives each mode a fresh form, without the other one's errors. */}
      <Fields key={mode} isSignUp={isSignUp} onSignedIn={onSignedIn} />
      {!isSignUp && (
        <p>
          <a href="#forgot-password" className="link">
            Forgot your password?
          </a>
        </p>
      )}
      {isSignUp ? (
        <p>
          Already have an account?{' '}
          <button type="button" className="link" onClick={() => setMode('sign-in')}>
            Sign in
          </button>
        </p>
      ) : signUpOpen ? (
        <p>
          New to Vire?{' '}
          <button type="button" className="link" onClick={() => setMode('sign-up')}>
            Create an account
          </button>
        </p>
      ) : (
        <p>Sign-up is closed for now.</p>
      )}
    </>
  )
}

function Fields({ isSignUp, onSignedIn }: { isSignUp: boolean; onSignedIn: Props['onSignedIn'] }) {
  // Controlled, because React clears uncontrolled fields after every submission, even a rejected one.
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const { error, submit, isPending } = useSubmit(async () => {
    onSignedIn(await (isSignUp ? signUp : signIn)(email, password))
  })

  return (
    <form action={submit}>
      <EmailField value={email} onChange={setEmail} errors={error.fields.email} />
      <PasswordField value={password} onChange={setPassword} errors={error.fields.password} isNew={isSignUp} />
      <Errors messages={error.message ? [error.message] : []} />

      <button type="submit" className="primary" disabled={isPending}>
        {isPending ? 'One moment…' : isSignUp ? 'Create account' : 'Sign in'}
      </button>
    </form>
  )
}

export default AccountForm
