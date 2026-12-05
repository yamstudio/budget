import { addMonths, differenceInCalendarDays, endOfMonth, format, startOfMonth } from 'date-fns'
import type { Budget } from '../lib/api/generated'

/** A category is "running out" when less than this many days of budget are left. */
export const RUNNING_OUT_DAYS = 30

const FORMAT = 'yyyy-MM-dd'
const parseMonth = (month: string) => {
  const [year, m] = month.split('-').map(Number)
  return new Date(year, m - 1, 1)
}

/** The rows needed to tell what is running out: from last month to three months ahead (nothing later can be within 30 days). */
export const hintRange = (today: Date) => ({
  from: format(startOfMonth(addMonths(today, -1)), FORMAT),
  to: format(endOfMonth(addMonths(today, 3)), FORMAT),
})

/**
 * Categories whose budget ends within `days` days of today, with no later month budgeted. The last budgeted month must be this
 * month or later, or last month: a budget that ended longer ago is taken as stopped on purpose and is not nagged about.
 * `rows` must cover `hintRange(today)`.
 */
export const runningOutCategoryIds = (rows: readonly Budget[], today: Date, days = RUNNING_OUT_DAYS): number[] => {
  const latest = new Map<number, string>()
  for (const { expenseCategoryID, month } of rows) {
    if (expenseCategoryID === undefined) continue
    const current = latest.get(expenseCategoryID)
    if (current === undefined || month > current) latest.set(expenseCategoryID, month)
  }
  const cutoff = format(startOfMonth(addMonths(today, -1)), FORMAT)
  return [...latest]
    .filter(([, month]) => month >= cutoff && differenceInCalendarDays(endOfMonth(parseMonth(month)), today) < days)
    .map(([id]) => id)
    .sort((a, b) => a - b)
}
