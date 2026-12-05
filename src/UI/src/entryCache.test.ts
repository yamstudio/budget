import { QueryClient } from '@tanstack/react-query'
import { beforeEach, describe, expect, it } from 'vitest'
import { removeFromRanges, saveInRanges } from './entryCache'

interface Row {
  id: number
  date: string
  amount: number
}
const idOf = (row: Row) => row.id
const row = (id: number, date: string, amount = 10): Row => ({ id, date, amount })

const JAN = ['expenses', '2025-01-01', '2025-01-31']
const FEB = ['expenses', '2025-02-01', '2025-02-28']
const JAN_FEB = ['expenses', '2025-01-01', '2025-02-28']

let queryClient: QueryClient
const ids = (key: string[]) => queryClient.getQueryData<Row[]>(key)?.map((r) => r.id)

beforeEach(() => {
  queryClient = new QueryClient()
  queryClient.setQueryData(JAN, [row(1, '2025-01-05'), row(2, '2025-01-20')])
  queryClient.setQueryData(FEB, [row(3, '2025-02-10')])
})

describe('saveInRanges', () => {
  it('appends a new entry to every range that covers its date, and only those', () => {
    saveInRanges(queryClient, 'expenses', row(4, '2025-01-15'), idOf)
    expect(ids(JAN)).toEqual([1, 2, 4])
    expect(ids(FEB)).toEqual([3])
  })

  it('covers both ends of a range', () => {
    saveInRanges(queryClient, 'expenses', row(4, '2025-01-01'), idOf)
    saveInRanges(queryClient, 'expenses', row(5, '2025-01-31'), idOf)
    expect(ids(JAN)).toEqual([1, 2, 4, 5])
  })

  it('replaces an updated entry in place, keeping its position', () => {
    saveInRanges(queryClient, 'expenses', row(1, '2025-01-06', 99), idOf)
    expect(queryClient.getQueryData<Row[]>(JAN)).toEqual([row(1, '2025-01-06', 99), row(2, '2025-01-20')])
  })

  it('moves an entry whose date changed: it leaves the old range and joins the new one', () => {
    saveInRanges(queryClient, 'expenses', row(2, '2025-02-12'), idOf)
    expect(ids(JAN)).toEqual([1])
    expect(ids(FEB)).toEqual([3, 2])
  })

  it('keeps an entry that moved within a range spanning both dates, and updates it once', () => {
    queryClient.setQueryData(JAN_FEB, [row(1, '2025-01-05'), row(3, '2025-02-10')])
    saveInRanges(queryClient, 'expenses', row(1, '2025-02-20', 5), idOf)
    expect(queryClient.getQueryData<Row[]>(JAN_FEB)).toEqual([row(1, '2025-02-20', 5), row(3, '2025-02-10')])
  })

  it('removes an entry that left every cached range', () => {
    saveInRanges(queryClient, 'expenses', row(1, '2030-01-01'), idOf)
    expect(ids(JAN)).toEqual([2])
    expect(ids(FEB)).toEqual([3])
  })

  it('leaves untouched ranges as the very same array, and ignores other kinds and other keys', () => {
    const febBefore = queryClient.getQueryData(FEB)
    queryClient.setQueryData(['incomes', '2025-01-01', '2025-01-31'], [row(9, '2025-01-05')])
    queryClient.setQueryData(['expenses', 'unrelated'], [row(8, '2025-01-05')])
    saveInRanges(queryClient, 'expenses', row(4, '2025-01-15'), idOf)
    expect(queryClient.getQueryData(FEB)).toBe(febBefore)
    expect(queryClient.getQueryData<Row[]>(['incomes', '2025-01-01', '2025-01-31'])?.map(idOf)).toEqual([9])
    expect(queryClient.getQueryData<Row[]>(['expenses', 'unrelated'])?.map(idOf)).toEqual([8])
  })

  it('does not create data for a range that was never loaded', () => {
    queryClient.setQueryData(['expenses', '2024-01-01', '2024-01-31'], undefined)
    saveInRanges(queryClient, 'expenses', row(4, '2024-01-15'), idOf)
    expect(queryClient.getQueryData(['expenses', '2024-01-01', '2024-01-31'])).toBeUndefined()
  })
})

describe('removeFromRanges', () => {
  it('takes the entry out of every range that holds it', () => {
    queryClient.setQueryData(JAN_FEB, [row(2, '2025-01-20'), row(3, '2025-02-10')])
    removeFromRanges(queryClient, 'expenses', 2, idOf)
    expect(ids(JAN)).toEqual([1])
    expect(ids(JAN_FEB)).toEqual([3])
    expect(ids(FEB)).toEqual([3])
  })

  it('does nothing, and does not replace the cached array, for an id nobody holds', () => {
    const janBefore = queryClient.getQueryData(JAN)
    removeFromRanges(queryClient, 'expenses', 999, idOf)
    removeFromRanges(queryClient, 'expenses', undefined, idOf)
    expect(queryClient.getQueryData(JAN)).toBe(janBefore)
  })
})
