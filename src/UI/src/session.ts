import { useEffect } from 'react'
import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query'
import { statusOf } from './apiErrors'

/**
 * What happens when the server answers 401, which it does once the eight-hour session ends. A read goes straight to sign-in,
 * unless something is being edited. A save, or any answer while something is being edited, leaves the page as it is and offers
 * sign-in in a new tab.
 */

/** The sign-in address that comes back to `path` afterwards. */
export const signInUrl = (path: string) => `/signin?returnUrl=${encodeURIComponent(path)}`

let expired = false
const listeners = new Set<() => void>()

export const isSessionExpired = () => expired

export const setSessionExpired = (value: boolean) => {
  if (expired === value) return
  expired = value
  listeners.forEach((listener) => listener())
}

export const subscribeToSession = (listener: () => void) => {
  listeners.add(listener)
  return () => void listeners.delete(listener)
}

let holds = 0

/** Keeps the page from being left for sign-in until the returned function is called. */
export const holdPage = () => {
  holds += 1
  return () => {
    holds -= 1
  }
}

/** Holds the page while `editing`: a form is open, or there are unsaved changes. */
export const useKeepPage = (editing = true) => useEffect(() => (editing ? holdPage() : undefined), [editing])

/** Two redirects closer together than this mean signing in did not help; the page then stays and says so. */
const REDIRECT_GAP_MS = 30_000
const REDIRECTED_AT = 'signInRedirectedAt'

let redirecting = false

const redirectToSignIn = () => {
  if (redirecting) return // several reads fail together
  const last = Number(sessionStorage.getItem(REDIRECTED_AT) ?? 0)
  if (Date.now() - last < REDIRECT_GAP_MS) return setSessionExpired(true)
  sessionStorage.setItem(REDIRECTED_AT, String(Date.now()))
  redirecting = true
  window.location.assign(signInUrl(window.location.pathname + window.location.search))
}

export const createQueryClient = (redirect: () => void = redirectToSignIn) =>
  new QueryClient({
    queryCache: new QueryCache({
      onError: (error) => {
        if (statusOf(error) !== 401) return
        if (holds > 0) setSessionExpired(true)
        else redirect()
      },
      onSuccess: () => setSessionExpired(false),
    }),
    mutationCache: new MutationCache({
      onError: (error) => {
        if (statusOf(error) === 401) setSessionExpired(true)
      },
      onSuccess: () => setSessionExpired(false),
    }),
    // Asking again cannot help a 401.
    defaultOptions: { queries: { retry: (failures, error) => statusOf(error) !== 401 && failures < 3 } },
  })
