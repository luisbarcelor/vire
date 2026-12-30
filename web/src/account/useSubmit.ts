import { useActionState } from 'react'
import { ApiError, type FieldErrors } from '../api'

type FormError = { message?: string; fields: FieldErrors }

const noError: FormError = { fields: {} }

/** Runs a form's API call and keeps its error, either next to the fields or as one message. */
export function useSubmit(action: () => Promise<void>) {
  const [error, submit, isPending] = useActionState(async (): Promise<FormError> => {
    try {
      await action()
      return noError
    } catch (e) {
      if (!(e instanceof ApiError)) {
        throw e
      }
      const hasFields = Object.keys(e.fields).length > 0
      return { message: hasFields ? undefined : e.message, fields: e.fields }
    }
  }, noError)

  return { error, submit, isPending }
}
