import type { AssetCategory, InstrumentRow, TargetSetInput, TargetSetRow } from '../lib/api/generated'

export interface CategoryRow {
  id: number
  parentID: number | null
  name: string
  depth: number
  isLeaf: boolean
  /** Its siblings' ids in shown order, itself included. */
  siblings: number[]
}

export const MAX_DEPTH = 3

/** The tree as rows in the order it is shown: by sort order then name, children under their parent. */
export const categoryRows = (categories: AssetCategory[]): CategoryRow[] => {
  const under = (parent: number | null) =>
    categories
      .filter((c) => (c.parentID ?? null) === parent)
      .sort((a, b) => (a.sortOrder ?? 0) - (b.sortOrder ?? 0) || a.name.localeCompare(b.name))
  const walk = (parent: number | null, depth: number): CategoryRow[] => {
    const level = under(parent)
    const siblings = level.map((c) => c.assetCategoryID!)
    return level.flatMap((c) => {
      const id = c.assetCategoryID!
      const children = walk(id, depth + 1)
      return [{ id, parentID: parent, name: c.name, depth, isLeaf: children.length === 0, siblings }, ...children]
    })
  }
  return walk(null, 1)
}

/** "Parent › child", which tells apart leaves that share a name. */
export const categoryPaths = (rows: CategoryRow[]) => {
  const paths = new Map<number, string>()
  for (const row of rows) paths.set(row.id, row.parentID === null ? row.name : `${paths.get(row.parentID)} › ${row.name}`)
  return paths
}

/** The sibling order after moving one up (-1) or down (1); null at either end. */
export const moved = (row: CategoryRow, by: -1 | 1): number[] | null => {
  const from = row.siblings.indexOf(row.id)
  const to = from + by
  if (to < 0 || to >= row.siblings.length) return null
  const order = [...row.siblings]
  order.splice(from, 1)
  order.splice(to, 0, row.id)
  return order
}

export interface TargetDraft {
  cashReserve: number
  percents: Record<number, number>
  preferred: Record<number, number>
}

/** The set in effect on a day (ISO): the latest one that has started. */
export const currentSet = (sets: TargetSetRow[], day: string) =>
  [...sets].filter((s) => s.effectiveFrom <= day).sort((a, b) => b.effectiveFrom.localeCompare(a.effectiveFrom))[0]

export const draftFrom = (set: TargetSetRow | undefined): TargetDraft => ({
  cashReserve: set?.cashReserve ?? 0,
  percents: Object.fromEntries(set?.lines.map((l) => [l.assetCategoryID, l.percent]) ?? []),
  preferred: Object.fromEntries(
    set?.lines.flatMap((l) => (l.preferredInstrumentID ? [[l.assetCategoryID, l.preferredInstrumentID]] : [])) ?? []
  ),
})

/** Percentages have four decimals at most, so they are added as whole ten-thousandths. */
export const sumPercents = (values: number[]) => values.reduce((total, v) => total + Math.round(v * 10_000), 0) / 10_000

export interface GroupSum {
  sum: number
  ok: boolean
}

/**
 * What each divided level adds up to, keyed by the parent (0 for the top). The same rule as the server's: the top, and every
 * category with a proportion and children, adds to 100; under a category at 0 there is nothing.
 */
export const groupSums = (rows: CategoryRow[], percents: Record<number, number>) => {
  const sums = new Map<number, GroupSum>()
  const parents = [0, ...rows.filter((r) => !r.isLeaf).map((r) => r.id)]
  for (const parent of parents) {
    const sum = sumPercents(rows.filter((r) => (r.parentID ?? 0) === parent).map((r) => percents[r.id] ?? 0))
    const divides = parent === 0 || (percents[parent] ?? 0) > 0
    if (divides) sums.set(parent, { sum, ok: sum === 100 })
    else if (sum !== 0) sums.set(parent, { sum, ok: false })
  }
  return sums
}

export const addsUp = (rows: CategoryRow[], percents: Record<number, number>) =>
  rows.length > 0 && [...groupSums(rows, percents).values()].every((g) => g.ok)

/** What is saved: the categories that have a proportion or a preferred instrument, which only a leaf keeps. */
export const toTargetInput = (rows: CategoryRow[], draft: TargetDraft, effectiveFrom: string): TargetSetInput => ({
  effectiveFrom,
  cashReserve: draft.cashReserve,
  lines: rows.flatMap((r) => {
    const percent = draft.percents[r.id] ?? 0
    const preferredInstrumentID = r.isLeaf ? (draft.preferred[r.id] ?? null) : null
    return percent > 0 || preferredInstrumentID !== null ? [{ assetCategoryID: r.id, percent, preferredInstrumentID }] : []
  }),
})

export const instrumentLabel = (i: InstrumentRow) => i.symbol ?? i.name ?? 'Unnamed'

/** An instrument weights or a preference can name. */
export const takesWeights = (i: InstrumentRow) => !i.isCashEquivalent && i.sameAsInstrumentID === null

/** What needs doing first: held and unclassified, then the other held ones, then those no account holds now. */
export const sortInstruments = (instruments: InstrumentRow[]) => {
  const rank = (i: InstrumentRow) => (!i.held ? 2 : i.needsWeights ? 0 : 1)
  return [...instruments].sort((a, b) => rank(a) - rank(b) || instrumentLabel(a).localeCompare(instrumentLabel(b)))
}

export const describeInstrument = (i: InstrumentRow, instruments: InstrumentRow[], paths: Map<number, string>) => {
  if (i.sameAsInstrumentID !== null) {
    const other = instruments.find((x) => x.instrumentID === i.sameAsInstrumentID)
    return `Same as ${other ? instrumentLabel(other) : 'another'}`
  }
  if (i.isCashEquivalent) return 'Cash equivalent'
  if (i.weights.length === 0) return 'Unclassified'
  return i.weights.map((w) => `${paths.get(w.assetCategoryID) ?? '?'}${w.percent === 100 ? '' : ` ${w.percent}%`}`).join(', ')
}
