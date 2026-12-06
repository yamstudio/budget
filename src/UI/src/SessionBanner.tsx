import { useEffect, useSyncExternalStore } from 'react'
import type { QueryClient } from '@tanstack/react-query'
import { Alert, Button, Grid } from 'antd'
import { isSessionExpired, subscribeToSession } from './session'

/** Shown above everything, open panels and dialogs included, while the session has ended. */
const SessionBanner = ({ queryClient }: { queryClient: QueryClient }) => {
  const expired = useSyncExternalStore(subscribeToSession, isSessionExpired)
  const wide = !!Grid.useBreakpoint().md

  // Coming back from the sign-in tab: ask again, and the first answer that works takes the banner away.
  useEffect(() => {
    if (!expired) return
    const retry = () => void queryClient.invalidateQueries()
    window.addEventListener('focus', retry)
    return () => window.removeEventListener('focus', retry)
  }, [expired, queryClient])

  if (!expired) return null
  return (
    // On a wide screen it stays left of the entry panel (440px), so the panel's close button is not covered.
    <div
      role="alert"
      style={{ position: 'fixed', top: 8, left: 8, zIndex: 2000, width: wide ? 'min(560px, 100vw - 456px)' : 'calc(100vw - 16px)' }}
    >
      <Alert
        type="warning"
        showIcon
        title="Your session has ended. Sign in, then try again. What you typed is still here."
        action={
          <Button size="small" type="primary" href="/signin" target="_blank">
            Sign in
          </Button>
        }
      />
    </div>
  )
}

export default SessionBanner
