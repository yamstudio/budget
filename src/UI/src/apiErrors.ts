/** What the generated client throws for a non-2xx answer: the status and the parsed body (problem details, or plain text). */
interface HttpErrorLike {
  status: number
  data?: unknown
}

const isHttpError = (error: unknown): error is HttpErrorLike =>
  typeof error === 'object' && error !== null && typeof (error as { status?: unknown }).status === 'number'

/** The HTTP status of a failed call, or undefined when there was no answer at all (offline, server unreachable). */
export const statusOf = (error: unknown): number | undefined => (isHttpError(error) ? error.status : undefined)

/**
 * Whether a query's failure should take the place of its content. Not when the session ended while something is already on
 * screen: that stays, with whatever is being edited, and the session banner says what to do.
 */
export const failedToLoad = (query: { isError: boolean; error: unknown; data: unknown }): boolean =>
  query.isError && !(statusOf(query.error) === 401 && query.data !== undefined)

const MAX_MESSAGE = 200

/**
 * The reason the server gave, when it gave one a person can read: the first validation error, a problem's detail, or a
 * plain-text body. Never anything for a 5xx, where the body is not meant for the user.
 */
export const serverReason = (error: unknown): string | undefined => {
  if (!isHttpError(error) || error.status >= 500) return undefined
  const { data } = error
  const text = (value: unknown) => (typeof value === 'string' && value.trim() !== '' ? value.trim().slice(0, MAX_MESSAGE) : undefined)
  if (typeof data === 'string') return text(data)
  if (typeof data !== 'object' || data === null) return undefined
  const { errors, detail } = data as { errors?: unknown; detail?: unknown }
  if (typeof errors === 'object' && errors !== null) {
    for (const messages of Object.values(errors)) {
      const first = Array.isArray(messages) ? text(messages[0]) : undefined
      if (first) return first
    }
  }
  return text(detail)
}

/**
 * A sentence for a failed save, honest about the cause: the server's reason when it refused the values, a "try again"
 * when it failed, and "check your connection" only when there was no answer.
 */
export const saveErrorMessage = (error: unknown, what = 'save'): string => {
  const status = statusOf(error)
  if (status === undefined) return `Could not ${what}. Check your connection and try again.`
  if (status === 401) return `Could not ${what}: your session has ended. Sign in, then try again.`
  if (status >= 500) return `Could not ${what}: the server had a problem. Try again in a moment.`
  const reason = serverReason(error)
  return reason ? `Could not ${what}: ${reason}` : `Could not ${what}: the server did not accept it.`
}
