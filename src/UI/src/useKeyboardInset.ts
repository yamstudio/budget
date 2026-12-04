import { useSyncExternalStore } from 'react'

/** Height of the on-screen keyboard (or other browser UI) covering the bottom of the layout viewport, 0 when none. */
const read = () => {
  const vv = window.visualViewport
  return vv ? Math.max(0, Math.round(window.innerHeight - vv.height - vv.offsetTop)) : 0
}

const subscribe = (notify: () => void) => {
  const vv = window.visualViewport
  vv?.addEventListener('resize', notify)
  vv?.addEventListener('scroll', notify)
  return () => {
    vv?.removeEventListener('resize', notify)
    vv?.removeEventListener('scroll', notify)
  }
}

/**
 * iOS Safari overlays the keyboard on the page instead of resizing it, so bottom sheets and dropdowns end up underneath. Use this
 * as bottom padding to make room for scrolling the focused field clear of the keyboard. (Android Chrome resizes the page, see the
 * viewport meta tag, so this stays 0 there.)
 */
export const useKeyboardInset = () => useSyncExternalStore(subscribe, read, () => 0)
