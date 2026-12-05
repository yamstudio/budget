import type { Budget, BudgetCell } from '../lib/api/generated'

export const MONTHS = 12

/** One category's budget for each month of a year (index 0 is January); null means no budget that month. */
export type MonthAmounts = (number | null)[]
/** The budget grid of one year, by expense category id. A category without an entry has no budget that year. */
export type Grid = Record<number, MonthAmounts>

const pad = (n: number) => String(n).padStart(2, '0')

/** The API's name for a month: its first day. `monthIndex` is 0 for January. */
export const monthStart = (year: number, monthIndex: number) => `${year}-${pad(monthIndex + 1)}-01`

export const emptyAmounts = (): MonthAmounts => Array<number | null>(MONTHS).fill(null)

export const amountsOf = (grid: Grid, categoryId: number): MonthAmounts => grid[categoryId] ?? emptyAmounts()

/** Rounds to whole cents, so sums of cent amounts never show floating-point noise. */
export const roundCents = (value: number) => Math.round(value * 100) / 100

/** An amount a cell may hold: a finite, non-negative number. Anything else is not a budget. */
export const toAmount = (value: number | string | null | undefined): number | null => {
  if (value === null || value === undefined || value === '') return null
  const n = Number(value)
  return Number.isFinite(n) && n >= 0 ? roundCents(n) : null
}

/** The grid for one year from the rows the API returned; rows of other years are ignored. */
export const gridFromRows = (rows: readonly Budget[], year: number): Grid => {
  const grid: Grid = {}
  for (const row of rows) {
    const [rowYear, month] = row.month.split('-').map(Number)
    if (rowYear !== year || row.expenseCategoryID === undefined || row.amount === undefined) continue
    grid[row.expenseCategoryID] ??= emptyAmounts()
    grid[row.expenseCategoryID][month - 1] = row.amount
  }
  return grid
}

export const hasAnyBudget = (grid: Grid) => Object.values(grid).some((amounts) => amounts.some((amount) => amount !== null))

export const setCell = (grid: Grid, categoryId: number, monthIndex: number, amount: number | null): Grid => ({
  ...grid,
  [categoryId]: amountsOf(grid, categoryId).map((current, i) => (i === monthIndex ? amount : current)),
})

/** Copies the amount of one month into every later month of the year ("goes up in March": type it, then fill forward). */
export const fillForward = (grid: Grid, categoryId: number, monthIndex: number): Grid => {
  const amounts = amountsOf(grid, categoryId)
  return { ...grid, [categoryId]: amounts.map((current, i) => (i > monthIndex ? amounts[monthIndex] : current)) }
}

/** Fills the empty cells from the same month of another year (the previous one); cells that already have a budget are kept. */
export const fillEmptyFrom = (grid: Grid, source: Grid): Grid => {
  const result: Grid = { ...grid }
  for (const [id, sourceAmounts] of Object.entries(source)) {
    const categoryId = Number(id)
    result[categoryId] = amountsOf(grid, categoryId).map((current, i) => current ?? sourceAmounts[i])
  }
  return result
}

/** The cells to send to the API: those whose draft amount differs from the saved one (null deletes the cell). */
export const changedCells = (saved: Grid, draft: Grid, year: number): BudgetCell[] => {
  const categoryIds = [...new Set([...Object.keys(saved), ...Object.keys(draft)].map(Number))].sort((a, b) => a - b)
  return categoryIds.flatMap((categoryId) => {
    const before = amountsOf(saved, categoryId)
    const after = amountsOf(draft, categoryId)
    return after.flatMap((amount, i) =>
      amount === before[i] ? [] : [{ expenseCategoryID: categoryId, month: monthStart(year, i), amount }]
    )
  })
}

export const yearTotal = (amounts: MonthAmounts) => roundCents(amounts.reduce<number>((sum, amount) => sum + (amount ?? 0), 0))

/** The total of each month across the given categories. */
export const monthTotals = (grid: Grid, categoryIds: readonly number[]): number[] =>
  Array.from({ length: MONTHS }, (_, i) => roundCents(categoryIds.reduce((sum, id) => sum + (amountsOf(grid, id)[i] ?? 0), 0)))
