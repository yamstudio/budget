import { useSyncExternalStore } from 'react'

const query = () => window.matchMedia('(prefers-reduced-motion: reduce)')

const subscribe = (notify: () => void) => {
  const media = query()
  media.addEventListener('change', notify)
  return () => media.removeEventListener('change', notify)
}

/** Whether the system's "reduce motion" setting is on; follows changes while the app is open. */
export const useReducedMotion = () => useSyncExternalStore(subscribe, () => query().matches)
