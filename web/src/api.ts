export type FieldErrors = Record<string, string[]>

export class ApiError extends Error {
  readonly status: number
  readonly fields: FieldErrors

  constructor(status: number, message: string, fields: FieldErrors = {}) {
    super(message)
    this.status = status
    this.fields = fields
  }
}

const readTimeout = 8000

type Problem = { detail?: string; errors?: FieldErrors }

/** Calls the API and returns its JSON, or throws an ApiError with a message that can be shown to the user. */
export async function api<T>(path: string, method: 'GET' | 'POST' = 'GET', body?: unknown): Promise<T> {
  let response: Response

  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
      // Only for reads: a change that is cut off may still have been saved.
      signal: method === 'GET' ? AbortSignal.timeout(readTimeout) : undefined,
    })
  } catch {
    throw new ApiError(0, "Can't reach Vire. Check your connection and try again.")
  }

  if (!response.ok) {
    if (response.status === 429) {
      throw new ApiError(429, 'Too many attempts. Wait a minute and try again.')
    }

    // Errors from the proxy, unlike the API's, aren't JSON.
    const problem: Problem = await response.json().catch(() => ({}))
    const message = problem.detail ?? 'Something went wrong. Please try again.'
    throw new ApiError(response.status, message, problem.errors)
  }

  return response.status === 204 ? (undefined as T) : response.json()
}
