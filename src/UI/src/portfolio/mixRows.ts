import type { Account, AccountHoldings, InstrumentRow, TargetSetRow } from '../lib/api/generated'
import { roundCents } from '../money'
import { summarizeHoldings } from './holdingsRows'
import type { CategoryRow } from './targetsForm'

export interface MixRow {
  /** A category's id, or what the row collects. */
  key: number | 'unclassified' | 'cash'
  name: string
  depth: number
  value: number
  /** Percent of the total; null when there is nothing to divide. */
  now: number | null
  target: number
  /** What to add to reach the target; negative when over it. */
  gap: number
}

export interface Mix {
  rows: MixRow[]
  /** Everything reported in open accounts, less the reserve. */
  total: number
  /** Cash and cash equivalents above the reserve; negative when they fall short of it. */
  spare: number
  missing: Account[]
  /** The account with the oldest figure in the total. */
  oldest: { account: Account; day: string } | null
}

/**
 * Compares what open accounts were last reported to hold with a target set (docs/portfolio-design.md, 5.2). A holding counts
 * toward the leaves its weights name; one that cannot be placed is unclassified. The reserve comes out of the cash.
 */
export const computeMix = (
  categories: CategoryRow[],
  instruments: InstrumentRow[],
  accounts: Account[],
  holdings: AccountHoldings[],
  set: TargetSetRow
): Mix => {
  const summary = summarizeHoldings(accounts, holdings)
  const byId = new Map(instruments.map((i) => [i.instrumentID, i]))
  const parents = new Map(categories.map((c) => [c.id, c.parentID]))
  const values = new Map<number, number>()
  let cash = 0
  let unclassified = 0

  for (const { held } of summary.rows) {
    cash += held.cash ?? 0
    for (const line of held.holdings) {
      const instrument = line.instrumentID === null ? undefined : byId.get(line.instrumentID)
      if (instrument?.isCashEquivalent) cash += line.value
      else if (!instrument || instrument.needsWeights) unclassified += line.value
      else {
        for (const weight of instrument.weights) {
          const part = (line.value * weight.percent) / 100
          // The leaf and everything above it.
          for (let id: number | null = weight.assetCategoryID; id !== null; id = parents.get(id) ?? null) {
            values.set(id, (values.get(id) ?? 0) + part)
          }
        }
      }
    }
  }

  const total = roundCents(summary.total - set.cashReserve)
  const spare = roundCents(cash - set.cashReserve)
  const percents = new Map(set.lines.map((l) => [l.assetCategoryID, l.percent]))
  const shares = new Map<number, number>()
  const row = (key: MixRow['key'], name: string, depth: number, value: number, share: number): MixRow => ({
    key,
    name,
    depth,
    value: roundCents(value),
    now: total > 0 ? (value / total) * 100 : null,
    target: share * 100,
    gap: roundCents(share * Math.max(total, 0) - value),
  })

  // Parents come before their children, so a child's share can build on its parent's.
  const rows = categories.map((c) => {
    const share = (c.parentID === null ? 1 : shares.get(c.parentID)!) * ((percents.get(c.id) ?? 0) / 100)
    shares.set(c.id, share)
    return row(c.id, c.name, c.depth, values.get(c.id) ?? 0, share)
  })
  if (roundCents(unclassified) !== 0) rows.push(row('unclassified', 'Unclassified', 1, unclassified, 0))
  rows.push(row('cash', spare < 0 ? 'Short of the reserve' : 'Cash above reserve', 1, spare, 0))

  const dated = summary.rows.flatMap(({ account, held }) =>
    [held.holdingsAsOf, held.cashAsOf].flatMap((day) => (day ? [{ account, day }] : []))
  )
  const oldest = dated.sort((a, b) => a.day.localeCompare(b.day))[0] ?? null

  return { rows, total, spare, missing: summary.missing, oldest }
}

/** How a row stands: less than a dollar either way is on target. */
export const gapKind = (gap: number) => (Math.abs(gap) < 1 ? 'even' : gap > 0 ? 'under' : 'over')
