import { useEffect, useState } from 'react'
import { isSameDay } from 'date-fns'

/** Milliseconds from `now` to the start of the next calendar day (local time). */
export const msUntilNextDay = (now: Date): number => {
  const next = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1)
  return next.getTime() - now.getTime()
}

/**
 * "Today" as a Date that moves on by itself: a page left open overnight, or a phone that was asleep, shows the new day
 * (default range, date labels, the budget year) instead of the day the page was opened. The value only changes when the
 * calendar day does, so memos that depend on it do not recompute for no reason.
 */
export const useToday = (): Date => {
  const [today, setToday] = useState(() => new Date())

  useEffect(() => {
    const refresh = () => setToday((current) => (isSameDay(current, new Date()) ? current : new Date()))
    let timer: ReturnType<typeof setTimeout>
    const schedule = () => {
      // A second past midnight, so the timer never fires just before the date changes.
      timer = setTimeout(
        () => {
          refresh()
          schedule()
        },
        msUntilNextDay(new Date()) + 1000
      )
    }
    schedule()
    // Timers do not run while a laptop sleeps or a phone tab is in the background: look again when the page comes back.
    document.addEventListener('visibilitychange', refresh)
    return () => {
      clearTimeout(timer)
      document.removeEventListener('visibilitychange', refresh)
    }
  }, [])

  return today
}
