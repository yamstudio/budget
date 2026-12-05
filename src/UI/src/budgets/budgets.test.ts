import { describe, expect, it } from 'vitest'
import type { Budget } from '../lib/api/generated'
import {
  changedCells,
  emptyAmounts,
  fillEmptyFrom,
  fillForward,
  gridFromRows,
  hasAnyBudget,
  monthStart,
  monthTotals,
  setCell,
  toAmount,
  yearTotal,
} from './budgetGrid'
import type { Grid } from './budgetGrid'
import { hintRange, runningOutCategoryIds } from './budgetHints'
import { parseBudgetParams, toBudgetSearch } from './budgetParams'

const row = (expenseCategoryID: number, month: string, amount: number): Budget => ({ budgetID: 1, expenseCategoryID, month, amount })

describe('gridFromRows', () => {
  it('places amounts by category and month and ignores other years', () => {
    const grid = gridFromRows(
      [row(1, '2027-01-01', 20), row(1, '2027-03-01', 25), row(2, '2027-12-01', 400), row(1, '2026-05-01', 99)],
      2027
    )
    expect(grid[1]).toEqual([20, null, 25, null, null, null, null, null, null, null, null, null])
    expect(grid[2][11]).toBe(400)
    expect(grid[1]).not.toContain(99)
    expect(hasAnyBudget(grid)).toBe(true)
    expect(hasAnyBudget({})).toBe(false)
  })

  it('keeps a budget of zero distinct from no budget', () => {
    const grid = gridFromRows([row(1, '2027-02-01', 0)], 2027)
    expect(grid[1][1]).toBe(0)
    expect(grid[1][0]).toBeNull()
  })
})

describe('editing', () => {
  it('setCell changes one cell without touching the original', () => {
    const grid: Grid = { 1: emptyAmounts() }
    const next = setCell(grid, 1, 2, 25)
    expect(next[1][2]).toBe(25)
    expect(grid[1][2]).toBeNull()
    expect(setCell({}, 7, 0, 5)[7][0]).toBe(5)
  })

  it('fillForward copies a month into the later months only', () => {
    const grid = setCell(setCell({}, 1, 0, 20), 1, 2, 25)
    const next = fillForward(grid, 1, 2)
    expect(next[1]).toEqual([20, null, 25, 25, 25, 25, 25, 25, 25, 25, 25, 25])
  })

  it('fillEmptyFrom takes the previous year into empty cells and keeps existing ones', () => {
    const previous: Grid = { 1: [10, 11, 12, null, null, null, null, null, null, null, null, 400], 2: [5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5] }
    const next = fillEmptyFrom(setCell({}, 1, 1, 99), previous)
    expect(next[1][0]).toBe(10)
    expect(next[1][1]).toBe(99)
    expect(next[1][11]).toBe(400)
    expect(next[1][3]).toBeNull()
    expect(next[2][6]).toBe(5)
  })

  it('toAmount accepts non-negative numbers, rounds to cents and treats blanks and bad input as no budget', () => {
    expect(toAmount('25')).toBe(25)
    expect(toAmount(33.336)).toBe(33.34)
    expect(toAmount(0)).toBe(0)
    expect(toAmount('')).toBeNull()
    expect(toAmount(null)).toBeNull()
    expect(toAmount(-1)).toBeNull()
    expect(toAmount('abc')).toBeNull()
  })
})

describe('changedCells', () => {
  const saved: Grid = { 1: [20, 20, null, null, null, null, null, null, null, null, null, null] }

  it('lists only the cells that changed, with null for a deleted one', () => {
    const draft = setCell(setCell(setCell(saved, 1, 1, null), 1, 2, 25), 2, 11, 400)
    expect(changedCells(saved, draft, 2027)).toEqual([
      { expenseCategoryID: 1, month: '2027-02-01', amount: null },
      { expenseCategoryID: 1, month: '2027-03-01', amount: 25 },
      { expenseCategoryID: 2, month: '2027-12-01', amount: 400 },
    ])
  })

  it('is empty when nothing changed, including a category that exists only as empty cells', () => {
    expect(changedCells(saved, saved, 2027)).toEqual([])
    expect(changedCells(saved, { ...saved, 3: emptyAmounts() }, 2027)).toEqual([])
  })

  it('names months by their first day', () => {
    expect(monthStart(2027, 0)).toBe('2027-01-01')
    expect(monthStart(2027, 11)).toBe('2027-12-01')
  })
})

describe('totals', () => {
  it('sums a year and each month, without floating-point noise', () => {
    expect(yearTotal([0.1, 0.2, null, ...Array<null>(9).fill(null)])).toBe(0.3)
    const grid: Grid = { 1: [10, null, ...Array<null>(10).fill(null)], 2: [5.5, 1, ...Array<null>(10).fill(null)] }
    expect(monthTotals(grid, [1, 2]).slice(0, 3)).toEqual([15.5, 1, 0])
    expect(monthTotals(grid, [1]).slice(0, 2)).toEqual([10, 0])
  })
})

describe('runningOutCategoryIds', () => {
  const today = new Date(2026, 10, 20) // 20 November 2026

  it('flags a category whose last budgeted month ends within 30 days', () => {
    const rows = [row(1, '2026-12-01', 10), row(2, '2027-03-01', 10), row(3, '2026-11-01', 10)]
    expect(runningOutCategoryIds(rows, today)).toEqual([3]) // 1 ends 31 December (41 days away): not yet; 3 ends 30 November
  })

  it('uses the last month of a category, not an earlier one', () => {
    expect(runningOutCategoryIds([row(1, '2026-11-01', 10), row(1, '2027-06-01', 10)], today)).toEqual([])
  })

  it('stops flagging a budget that ended more than about a month ago', () => {
    const rows = [row(1, '2026-10-01', 10), row(2, '2026-09-01', 10), row(3, '2025-12-01', 10)]
    expect(runningOutCategoryIds(rows, today)).toEqual([1]) // last month still counts; older ones were stopped on purpose
  })

  it('treats exactly 30 days left as not yet and 29 as running out', () => {
    expect(runningOutCategoryIds([row(1, '2026-12-01', 10)], new Date(2026, 11, 1))).toEqual([]) // 30 days to 31 December
    expect(runningOutCategoryIds([row(1, '2026-12-01', 10)], new Date(2026, 11, 2))).toEqual([1]) // 29 days
  })

  it('looks at last month through three months ahead', () => {
    expect(hintRange(new Date(2026, 10, 20))).toEqual({ from: '2026-10-01', to: '2027-02-28' })
  })
})

describe('budget URL state', () => {
  const today = new Date(2026, 5, 15)

  it('reads a valid year and falls back to the current year', () => {
    expect(parseBudgetParams(new URLSearchParams('year=2027'), today).year).toBe(2027)
    expect(parseBudgetParams(new URLSearchParams(''), today).year).toBe(2026)
    expect(parseBudgetParams(new URLSearchParams('year=abc'), today).year).toBe(2026)
    expect(parseBudgetParams(new URLSearchParams('year=1999'), today).year).toBe(2026)
    expect(parseBudgetParams(new URLSearchParams('year=2026.5'), today).year).toBe(2026)
  })

  it('omits the current year and round-trips another', () => {
    expect(toBudgetSearch({ year: 2026 }, today).toString()).toBe('')
    expect(toBudgetSearch({ year: 2028 }, today).toString()).toBe('year=2028')
    expect(parseBudgetParams(toBudgetSearch({ year: 2028 }, today), today).year).toBe(2028)
  })
})
