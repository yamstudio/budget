import type { QueryClient } from '@tanstack/react-query'

/** The two kinds of dated entry the Activity feed caches by date range, under keys like `['expenses', '2026-01-01', '2026-01-31']`. */
export type EntryKey = 'expenses' | 'incomes'

interface Dated {
  date?: string
}

interface CachedRange<T> {
  queryKey: readonly unknown[]
  from: string
  to: string
  rows: T[]
}

const RANGE_KEY_LENGTH = 3 // [kind, from, to]

/** Every loaded range of one kind. Dates are yyyy-MM-dd strings, which compare correctly as text. */
const cachedRanges = <T>(queryClient: QueryClient, key: EntryKey): CachedRange<T>[] =>
  queryClient
    .getQueriesData<T[]>({
      queryKey: [key],
      predicate: ({ queryKey, state }) => queryKey.length === RANGE_KEY_LENGTH && Array.isArray(state.data),
    })
    .flatMap(([queryKey, rows]) => (rows ? [{ queryKey, from: queryKey[1] as string, to: queryKey[2] as string, rows }] : []))

/**
 * Puts a created or updated entry where it belongs in every cached range: replaced in place (or appended) in the ranges that
 * cover its date, and removed from the ranges that do not. The last case is an entry moved to another date, which used to
 * leave a stale copy in the range of its old date.
 */
export const saveInRanges = <T extends Dated>(queryClient: QueryClient, key: EntryKey, row: T, idOf: (row: T) => number | undefined) => {
  const id = idOf(row)
  for (const range of cachedRanges<T>(queryClient, key)) {
    const index = range.rows.findIndex((existing) => idOf(existing) === id)
    const covers = row.date !== undefined && range.from <= row.date && row.date <= range.to
    if (covers && index >= 0)
      queryClient.setQueryData(
        range.queryKey,
        range.rows.map((existing, i) => (i === index ? row : existing))
      )
    else if (covers) queryClient.setQueryData(range.queryKey, [...range.rows, row])
    else if (index >= 0)
      queryClient.setQueryData(
        range.queryKey,
        range.rows.filter((_, i) => i !== index)
      )
  }
}

/** Takes a deleted entry out of every cached range that holds it. */
export const removeFromRanges = <T>(
  queryClient: QueryClient,
  key: EntryKey,
  id: number | undefined,
  idOf: (row: T) => number | undefined
) => {
  for (const range of cachedRanges<T>(queryClient, key)) {
    if (range.rows.some((existing) => idOf(existing) === id)) {
      queryClient.setQueryData(
        range.queryKey,
        range.rows.filter((existing) => idOf(existing) !== id)
      )
    }
  }
}
