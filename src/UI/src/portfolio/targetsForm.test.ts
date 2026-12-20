import { describe, expect, it } from 'vitest'
import type { AssetCategory, InstrumentRow, TargetSetRow } from '../lib/api/generated'
import {
  addsUp,
  categoryPaths,
  categoryRows,
  currentSet,
  describeInstrument,
  draftFrom,
  groupSums,
  moved,
  sortInstruments,
  toTargetInput,
} from './targetsForm'

const category = (assetCategoryID: number, name: string, parentID: number | null = null, sortOrder = 0): AssetCategory => ({
  assetCategoryID,
  name,
  parentID,
  sortOrder,
})
const rows = categoryRows([category(1, 'Beta', null, 2), category(2, 'Alpha', null, 1), category(3, 'Y', 2, 2), category(4, 'X', 2, 1)])

const instrument = (instrumentID: number, extra: Partial<InstrumentRow> = {}): InstrumentRow => ({
  instrumentID,
  symbol: `S${instrumentID}`,
  name: `Security ${instrumentID}`,
  cusip: null,
  isin: null,
  isCashEquivalent: false,
  held: true,
  needsWeights: false,
  weightsFrom: null,
  weights: [],
  ...extra,
})

describe('category tree', () => {
  it('lists children under their parent in sort order', () => {
    expect(rows.map((r) => [r.name, r.depth, r.isLeaf])).toEqual([
      ['Alpha', 1, false],
      ['X', 2, true],
      ['Y', 2, true],
      ['Beta', 1, true],
    ])
    expect(categoryPaths(rows).get(3)).toBe('Alpha › Y')
  })

  it('moves a category among its siblings only', () => {
    expect(moved(rows[0], 1)).toEqual([1, 2])
    expect(moved(rows[0], -1)).toBeNull()
    expect(moved(rows[2], -1)).toEqual([3, 4])
  })
})

describe('targets', () => {
  it('adds up every divided level exactly', () => {
    expect(addsUp(rows, { 2: 60, 1: 40, 4: 33.3333, 3: 66.6667 })).toBe(true)
    expect(addsUp(rows, { 2: 60, 1: 40, 4: 50 })).toBe(false)
    expect(addsUp(rows, { 1: 100 })).toBe(true)
    expect(addsUp(rows, { 1: 100, 4: 100 })).toBe(false)
    expect(groupSums(rows, { 2: 60 }).get(0)).toEqual({ sum: 60, ok: false })
    expect(addsUp([], {})).toBe(false)
  })

  it('takes the latest set that has started and saves only what says something', () => {
    const set = (effectiveFrom: string, cashReserve: number): TargetSetRow => ({ effectiveFrom, recordedAt: '', cashReserve, lines: [] })
    const sets = [set('2030-03-01', 3), set('2030-01-01', 1), set('2030-02-01', 2)]
    expect(currentSet(sets, '2030-02-15')?.cashReserve).toBe(2)
    expect(currentSet(sets, '2029-01-01')).toBeUndefined()

    const draft = { ...draftFrom(undefined), percents: { 1: 100, 2: 0 }, preferred: { 1: 7, 2: 8 } }
    expect(toTargetInput(rows, draft, '2030-01-01').lines).toEqual([{ assetCategoryID: 1, percent: 100, preferredInstrumentID: 7 }])
  })
})

describe('instruments', () => {
  it('puts what is held and unclassified first and words what each is', () => {
    const list = [instrument(1, { held: false }), instrument(2), instrument(3, { needsWeights: true })]
    expect(sortInstruments(list).map((i) => i.instrumentID)).toEqual([3, 2, 1])
    const paths = categoryPaths(rows)
    expect(describeInstrument(instrument(4, { isCashEquivalent: true }), paths)).toBe('Cash equivalent')
    const split = instrument(5, {
      weights: [
        { assetCategoryID: 1, percent: 25 },
        { assetCategoryID: 4, percent: 75 },
      ],
    })
    expect(describeInstrument(split, paths)).toBe('Beta 25%, Alpha › X 75%')
  })
})
