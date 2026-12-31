import { useId, useState } from 'react'
import { ApiError } from '../api'
import { type Account, deleteAccount } from './account'
import { EmailField, Errors, PasswordField, ScreenHeading } from './fields'
import { useSubmit } from './useSubmit'

type Props = {
  account: Account
  onDeleted: () => void
  onSessionEnded: () => void
}

function DeleteAccount({ account, onDeleted, onSessionEnded }: Props) {
  const confirmationId = useId()
  const [password, setPassword] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const isConfirmed = confirmation.trim().toUpperCase() === 'DELETE'
  const { error, submit, isPending } = useSubmit(async () => {
    try {
      await deleteAccount(password)
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) {
        onSessionEnded()
        return
      }
      throw e
    }
    onDeleted()
  })

  return (
    <>
      <ScreenHeading>Delete your account</ScreenHeading>
      <p>
        This deletes your account and all its data, and signs you out on every device.{' '}
        <strong>It can't be undone.</strong>
      </p>
      <form action={submit}>
        {/* Shown so that people see which account it is, and password managers fill in the right password. */}
        <EmailField value={account.email} />
        <PasswordField value={password} onChange={setPassword} errors={error.fields.password} isNew={false} />
        <div className="field">
          <label htmlFor={confirmationId}>
            {/* A translated page would ask for a word that isn't accepted. */}
            Type <span translate="no">DELETE</span> to confirm
          </label>
          <input
            id={confirmationId}
            name="confirmation"
            autoComplete="off"
            autoCapitalize="characters"
            autoCorrect="off"
            spellCheck={false}
            required
            value={confirmation}
            onChange={(event) => setConfirmation(event.target.value)}
          />
        </div>
        <Errors messages={error.message ? [error.message] : []} />

        <button type="submit" className="primary danger" disabled={isPending || !isConfirmed}>
          {isPending ? 'One moment…' : 'Delete my account'}
        </button>
        <a href="#" className="button">
          Cancel
        </a>
      </form>
    </>
  )
}

export default DeleteAccount
