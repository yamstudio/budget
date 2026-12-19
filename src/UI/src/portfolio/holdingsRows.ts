import type { Account, AccountHoldings } from '../lib/api/generated'
import { sumMoney } from '../money'

export interface AccountRow {
  account: Account
  held: AccountHoldings
  /** Holdings and cash as reported; null when neither has been reported (unknown, not zero). */
  total: number | null
}

export interface HoldingsSummary {
  rows: AccountRow[]
  total: number
  /** Open accounts nothing has been reported for: the total leaves them out. */
  missing: Account[]
  /** The oldest day among the figures in the total. */
  oldest: string | null
}

/** Joins accounts with what they were last reported to hold. Closed accounts are left out. */
export const summarizeHoldings = (accounts: Account[], holdings: AccountHoldings[]): HoldingsSummary => {
  const byId = new Map(holdings.map((h) => [h.accountID, h]))
  const open = accounts.filter((a) => !a.closed)
  const rows: AccountRow[] = []
  const missing: Account[] = []
  const days: string[] = []
  for (const account of open) {
    const held = byId.get(account.accountID!)
    if (!held || (held.holdingsAsOf === null && held.cashAsOf === null)) {
      missing.push(account)
      continue
    }
    if (held.holdingsAsOf) days.push(held.holdingsAsOf)
    if (held.cashAsOf) days.push(held.cashAsOf)
    rows.push({ account, held, total: sumMoney([...held.holdings.map((h) => h.value), held.cash ?? 0]) })
  }
  rows.sort((a, b) => b.total! - a.total!)
  return { rows, total: sumMoney(rows.map((r) => r.total!)), missing, oldest: days.sort()[0] ?? null }
}
