import { describe, expect, it } from 'vitest'
import type { Account, AccountHoldings, AssetCategory, HoldingLine, InstrumentRow, TargetSetRow } from '../lib/api/generated'
import { computeMix, gapKind } from './mixRows'
import { categoryRows } from './targetsForm'

const category = (assetCategoryID: number, name: string, parentID: number | null = null): AssetCategory => ({
  assetCategoryID,
  name,
  parentID,
  sortOrder: assetCategoryID,
})
const categories = categoryRows([category(1, 'Growth'), category(2, 'Near', 1), category(3, 'Far', 1), category(4, 'Steady')])

const instrument = (instrumentID: number, weights: [number, number][], extra: Partial<InstrumentRow> = {}): InstrumentRow => ({
  instrumentID,
  symbol: `S${instrumentID}`,
  name: `Security ${instrumentID}`,
  cusip: null,
  isin: null,
  isCashEquivalent: false,
  held: true,
  needsWeights: false,
  weightsFrom: null,
  weights: weights.map(([assetCategoryID, percent]) => ({ assetCategoryID, percent })),
  ...extra,
})
const instruments = [
  instrument(1, [
    [2, 75],
    [3, 25],
  ]),
  instrument(2, [[4, 100]]),
  instrument(3, [], { isCashEquivalent: true }),
]

const account = (accountID: number, closed = false): Account => ({
  accountID,
  institution: 'bank',
  last4: '0000',
  displayName: `Account ${accountID}`,
  taxTreatment: 'Unclassified',
  isTraded: false,
  closed: closed ? '2026-01-01' : null,
})
const line = (instrumentID: number | null, value: number): HoldingLine => ({
  instrumentID,
  symbol: null,
  name: null,
  quantity: 1,
  price: null,
  value,
  cost: null,
})
const held = (accountID: number, lines: HoldingLine[], cash: number | null = null, day = '2026-02-01'): AccountHoldings => ({
  accountID,
  holdingsAsOf: day,
  holdings: lines,
  cashAsOf: cash === null ? null : day,
  cash,
})

const set: TargetSetRow = {
  effectiveFrom: '2026-01-01',
  recordedAt: '2026-01-01T00:00:00Z',
  cashReserve: 100,
  lines: [
    { assetCategoryID: 1, percent: 80, preferredInstrumentID: null },
    { assetCategoryID: 2, percent: 50, preferredInstrumentID: null },
    { assetCategoryID: 3, percent: 50, preferredInstrumentID: null },
    { assetCategoryID: 4, percent: 20, preferredInstrumentID: null },
  ],
}

const shown = (mix: ReturnType<typeof computeMix>) => mix.rows.map((r) => [r.name, r.value, r.target, r.gap])

describe('mix against target', () => {
  it('looks through weights, takes the reserve out of cash and adds the gaps to zero', () => {
    const mix = computeMix(
      categories,
      instruments,
      [account(1), account(2)],
      [held(1, [line(1, 600), line(3, 50)], 150), held(2, [line(2, 300)], null, '2026-01-15')],
      set
    )
    expect(mix.total).toBe(1000)
    expect(mix.spare).toBe(100)
    expect(shown(mix)).toEqual([
      ['Growth', 600, 80, 200],
      ['Near', 450, 40, -50],
      ['Far', 150, 40, 250],
      ['Steady', 300, 20, -100],
      ['Cash above reserve', 100, 0, -100],
    ])
    expect(mix.rows[0].now).toBe(60)
    expect(mix.oldest).toMatchObject({ day: '2026-01-15', account: { accountID: 2 } })
  })

  it('counts what cannot be placed as unclassified, and leaves closed and unreported accounts out', () => {
    const waiting = instrument(5, [], { needsWeights: true })
    const mix = computeMix(
      categories,
      [waiting],
      [account(1), account(2, true), account(3)],
      [held(1, [line(null, 70), line(5, 30)], 40), held(2, [line(null, 999)])],
      set
    )
    expect(mix.total).toBe(40)
    expect(mix.spare).toBe(-60)
    expect(shown(mix).slice(-2)).toEqual([
      ['Unclassified', 100, 0, -100],
      ['Short of the reserve', -60, 0, 60],
    ])
    expect(mix.missing.map((a) => a.accountID)).toEqual([3])
  })

  it('has no percentages when nothing is above the reserve', () => {
    const mix = computeMix(categories, instruments, [account(1)], [held(1, [], 100)], set)
    expect(mix.total).toBe(0)
    expect(mix.rows.every((r) => r.now === null && r.gap === 0)).toBe(true)
  })

  it('calls less than a dollar on target', () => {
    expect([gapKind(0.99), gapKind(-0.99), gapKind(1), gapKind(-1)]).toEqual(['even', 'even', 'under', 'over'])
  })
})
