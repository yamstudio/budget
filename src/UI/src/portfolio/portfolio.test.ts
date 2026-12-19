import { describe, expect, it } from 'vitest'
import type { Account, AccountHoldings, ImportPreview } from '../lib/api/generated'
import { summarizeHoldings } from './holdingsRows'
import { changeLines, countByStatus, inOrder, queueChanges, toItem, unmappedAccounts, withPreview } from './importQueue'
import { parsePortfolioTab, toPortfolioSearch } from './portfolioParams'

const account = (accountID: number, extra: Partial<Account> = {}): Account => ({
  accountID,
  institution: 'institution1',
  last4: '0001',
  displayName: `Account ${accountID}`,
  ...extra,
})

const held = (accountID: number, extra: Partial<AccountHoldings> = {}): AccountHoldings => ({
  accountID,
  holdingsAsOf: null,
  holdings: [],
  cashAsOf: null,
  cash: null,
  ...extra,
})

const preview = (extra: Partial<ImportPreview> = {}): ImportPreview => ({
  outcome: 'New',
  problems: [],
  unmappedAccounts: [],
  changes: [],
  entriesToAdd: 0,
  entriesAlreadyHeld: 0,
  entriesRemoved: 0,
  snapshotsToAdd: 0,
  lotsNotStored: 0,
  replacesBatchId: null,
  ...extra,
})

describe('summarizeHoldings', () => {
  it('totals what was reported, names what was not, and leaves closed accounts out', () => {
    const line = { instrumentID: null, symbol: 'EXF', name: null, quantity: 1, price: null, value: 0.1, cost: null }
    const summary = summarizeHoldings(
      [account(1), account(2), account(3, { closed: '2020-01-01' }), account(4)],
      [
        held(1, { holdingsAsOf: '2020-03-31', holdings: [line], cashAsOf: '2020-02-29', cash: 0.2 }),
        held(2),
        held(3, { cashAsOf: '2019-12-31', cash: 100 }),
        held(4, { cashAsOf: '2020-03-31', cash: 5 }),
      ]
    )
    expect(summary.rows.map((r) => [r.account.accountID, r.total])).toEqual([
      [4, 5],
      [1, 0.3],
    ])
    expect(summary.total).toBe(5.3)
    expect(summary.missing.map((a) => a.accountID)).toEqual([2])
    expect(summary.oldest).toBe('2020-02-29')
  })
})

describe('import queue', () => {
  const file = (name: string, end: string | null) => toItem(name, JSON.stringify({ source: { period: end && { end } } }))

  it('orders files oldest first, undated last, and refuses what is not JSON', () => {
    const queue = inOrder([file('c', null), file('b', '2020-02-29'), file('a', '2020-03-31')])
    expect(queue.map((i) => i.name)).toEqual(['b', 'a', 'c'])
    expect(toItem('x', '{').status).toBe('refused')
  })

  it('words each change and keeps those of files that are or were to be imported', () => {
    const change = {
      accountID: 1,
      asOf: '2020-04-30',
      holdingsComparedWith: '2020-03-31',
      holdings: [
        { holding: 'AAA', before: 100, after: 120.5 },
        { holding: 'BBB', before: null, after: 1000 },
        { holding: 'CCC', before: 3, after: null },
      ],
      cashBefore: 5,
      cashAfter: 0,
    }
    expect(changeLines(change)).toEqual(['AAA: 100 → 120.5', 'BBB: new, 1,000', 'CCC: 3 → gone', 'Cash: $5.00 → $0.00'])
    const items = [
      withPreview(file('a', null), preview({ changes: [change] })),
      withPreview(file('b', null), preview({ outcome: 'Refused', changes: [change] })),
    ]
    expect(queueChanges(items).map((c) => c.file)).toEqual(['a'])
  })

  it('takes its status from the preview and lists each missing account once', () => {
    const key = { institution: 'institution1', last4: '0001' }
    const items = [
      withPreview(file('a', null), preview({ unmappedAccounts: [key] })),
      withPreview(file('b', null), preview({ unmappedAccounts: [key] })),
      withPreview(file('c', null), preview({ outcome: 'AlreadyImported' })),
      withPreview(file('d', null), preview({ outcome: 'Restate' })),
    ]
    expect(countByStatus(items)).toMatchObject({ unmapped: 2, held: 1, ready: 1 })
    expect(unmappedAccounts(items)).toEqual([key])
  })
})

describe('portfolio tab', () => {
  it('round-trips through the URL and defaults to holdings', () => {
    expect(parsePortfolioTab(toPortfolioSearch('import'))).toBe('import')
    expect(toPortfolioSearch('holdings').toString()).toBe('')
    expect(parsePortfolioTab(new URLSearchParams('tab=nope'))).toBe('holdings')
  })
})
