export interface BudgetParams {
  year: number
}

export const MIN_YEAR = 2000
export const MAX_YEAR = 2100

/** The year in the URL; a missing or malformed one is the current year. */
export const parseBudgetParams = (search: URLSearchParams, today: Date): BudgetParams => {
  const year = Number(search.get('year'))
  return { year: Number.isInteger(year) && year >= MIN_YEAR && year <= MAX_YEAR ? year : today.getFullYear() }
}

/** Inverse of parseBudgetParams; omits the current year so the URL stays short. */
export const toBudgetSearch = (params: BudgetParams, today: Date): URLSearchParams => {
  const search = new URLSearchParams()
  if (params.year !== today.getFullYear()) search.set('year', String(params.year))
  return search
}
