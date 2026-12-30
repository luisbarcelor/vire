import { useId, useState } from 'react'

type FieldProps = {
  value: string
  onChange: (value: string) => void
  errors?: string[]
}

/** Read-only without onChange. */
type EmailFieldProps = Omit<FieldProps, 'onChange'> & Partial<Pick<FieldProps, 'onChange'>>

export function EmailField({ value, onChange, errors = [] }: EmailFieldProps) {
  const id = useId()

  return (
    <div className="field">
      <label htmlFor={id}>Email</label>
      <input
        id={id}
        name="email"
        type="email"
        autoComplete="username"
        required
        maxLength={254}
        readOnly={!onChange}
        value={value}
        onChange={(event) => onChange?.(event.target.value)}
        aria-invalid={errors.length > 0}
        aria-describedby={`${id}-error`}
      />
      <Errors id={`${id}-error`} messages={errors} />
    </div>
  )
}

export function PasswordField({ value, onChange, errors = [], isNew }: FieldProps & { isNew: boolean }) {
  const id = useId()
  const [isShown, setIsShown] = useState(false)

  return (
    <div className="field">
      <label htmlFor={id}>Password</label>
      <div className="password">
        <input
          id={id}
          name="password"
          type={isShown ? 'text' : 'password'}
          autoComplete={isNew ? 'new-password' : 'current-password'}
          autoCapitalize="none"
          spellCheck={false}
          required
          minLength={isNew ? 15 : undefined}
          maxLength={128}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          aria-invalid={errors.length > 0}
          aria-describedby={`${id}-hint ${id}-error`}
        />
        <button type="button" aria-pressed={isShown} onClick={() => setIsShown(!isShown)}>
          {isShown ? 'Hide' : 'Show'}
        </button>
      </div>
      {isNew && (
        <p id={`${id}-hint`} className="hint">
          At least 15 characters. A few unrelated words work well, and spaces are fine.
        </p>
      )}
      <Errors id={`${id}-error`} messages={errors} />
    </div>
  )
}

/** Always present, so that screen readers announce messages when they appear. */
export function Errors({ id, messages }: { id?: string; messages: string[] }) {
  return (
    <div id={id} className="error" role="alert">
      {messages.map((message) => (
        <p key={message}>{message}</p>
      ))}
    </div>
  )
}

// Outside the component, because React calls a new function on every render, which would steal the focus.
const focus = (element: HTMLElement | null) => element?.focus()

/** Takes the focus when it appears, so that screen readers announce the new screen. */
export function ScreenHeading({ children }: { children: string }) {
  return (
    <h1 key={children} ref={focus} tabIndex={-1}>
      {children}
    </h1>
  )
}
