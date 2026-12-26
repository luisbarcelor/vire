import { useActionState, useId, useState } from 'react'
import { ApiError, type FieldErrors } from '../api'
import { type Account, signIn, signUp } from './account'

type Props = {
  signUpOpen: boolean
  onSignedIn: (account: Account) => void
}

type FormError = { message?: string; fields: FieldErrors }

const noError: FormError = { fields: {} }

function AccountForm({ signUpOpen, onSignedIn }: Props) {
  const [mode, setMode] = useState<'sign-in' | 'sign-up'>('sign-in')
  const isSignUp = mode === 'sign-up'

  return (
    <>
      <h2>{isSignUp ? 'Create your account' : 'Sign in'}</h2>
      {/* The key gives each mode a fresh form, without the other one's errors. */}
      <Fields key={mode} isSignUp={isSignUp} onSignedIn={onSignedIn} />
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
  const id = useId()
  // Controlled, because React clears uncontrolled fields after every submission, even a rejected one.
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)

  const [error, submit, isPending] = useActionState(async (): Promise<FormError> => {
    try {
      onSignedIn(await (isSignUp ? signUp : signIn)(email, password))
      return noError
    } catch (e) {
      if (!(e instanceof ApiError)) {
        throw e
      }
      const hasFields = Object.keys(e.fields).length > 0
      return { message: hasFields ? undefined : e.message, fields: e.fields }
    }
  }, noError)

  const emailErrors = error.fields.email ?? []
  const passwordErrors = error.fields.password ?? []

  return (
    <form action={submit}>
      <div className="field">
        <label htmlFor={`${id}-email`}>Email</label>
        <input
          id={`${id}-email`}
          name="email"
          type="email"
          autoComplete="username"
          required
          maxLength={254}
          value={email}
          onChange={(event) => setEmail(event.target.value)}
          aria-invalid={emailErrors.length > 0}
          aria-describedby={`${id}-email-error`}
        />
        <Errors id={`${id}-email-error`} messages={emailErrors} />
      </div>

      <div className="field">
        <label htmlFor={`${id}-password`}>Password</label>
        <div className="password">
          <input
            id={`${id}-password`}
            name="password"
            type={showPassword ? 'text' : 'password'}
            autoComplete={isSignUp ? 'new-password' : 'current-password'}
            autoCapitalize="none"
            spellCheck={false}
            required
            minLength={isSignUp ? 15 : undefined}
            maxLength={128}
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            aria-invalid={passwordErrors.length > 0}
            aria-describedby={`${id}-password-hint ${id}-password-error`}
          />
          <button type="button" aria-pressed={showPassword} onClick={() => setShowPassword(!showPassword)}>
            {showPassword ? 'Hide' : 'Show'}
          </button>
        </div>
        {isSignUp && (
          <p id={`${id}-password-hint`} className="hint">
            At least 15 characters. A few unrelated words work well, and spaces are fine.
          </p>
        )}
        <Errors id={`${id}-password-error`} messages={passwordErrors} />
      </div>

      <Errors messages={error.message ? [error.message] : []} />

      <button type="submit" className="primary" disabled={isPending}>
        {isPending ? 'One moment…' : isSignUp ? 'Create account' : 'Sign in'}
      </button>
    </form>
  )
}

/** Always present, so that screen readers announce messages when they appear. */
function Errors({ id, messages }: { id?: string; messages: string[] }) {
  return (
    <div id={id} className="error" role="alert">
      {messages.map((message) => (
        <p key={message}>{message}</p>
      ))}
    </div>
  )
}

export default AccountForm
