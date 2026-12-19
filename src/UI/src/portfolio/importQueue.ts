import type { AccountChange, AccountKey, ImportPreview } from '../lib/api/generated'

export type ItemStatus = 'waiting' | 'ready' | 'unmapped' | 'imported' | 'held' | 'nothing' | 'refused'

export interface QueueItem {
  name: string
  bundle: unknown
  /** The period end the document prints, which orders the queue. */
  end: string | null
  status: ItemStatus
  problems: string[]
  preview?: ImportPreview
}

const periodEnd = (bundle: unknown): string | null => {
  const end = (bundle as { source?: { period?: { end?: unknown } | null } } | null)?.source?.period?.end
  return typeof end === 'string' ? end : null
}

/** A chosen file as a queue item. Text that is not JSON is refused here; the server judges everything else. */
export const toItem = (name: string, text: string): QueueItem => {
  try {
    const bundle: unknown = JSON.parse(text)
    return { name, bundle, end: periodEnd(bundle), status: 'waiting', problems: [] }
  } catch {
    return { name, bundle: null, end: null, status: 'refused', problems: ['not a JSON file'] }
  }
}

/** Oldest first, so each statement follows the one before it; files without a period go last. */
export const inOrder = (items: QueueItem[]) =>
  [...items].sort((a, b) => (a.end ?? '9999').localeCompare(b.end ?? '9999') || a.name.localeCompare(b.name))

export const statusAfterPreview = (preview: ImportPreview): ItemStatus => {
  switch (preview.outcome) {
    case 'AlreadyImported':
      return 'held'
    case 'NothingToStore':
      return 'nothing'
    case 'Refused':
      return 'refused'
    default:
      return preview.unmappedAccounts.length > 0 ? 'unmapped' : 'ready'
  }
}

export const withPreview = (item: QueueItem, preview: ImportPreview): QueueItem => ({
  ...item,
  preview,
  status: statusAfterPreview(preview),
  problems: preview.problems,
})

export const countByStatus = (items: QueueItem[]) => {
  const counts: Record<ItemStatus, number> = { waiting: 0, ready: 0, unmapped: 0, imported: 0, held: 0, nothing: 0, refused: 0 }
  for (const item of items) counts[item.status] += 1
  return counts
}

/** Each account some queued file names and the app does not have, once. */
export const unmappedAccounts = (items: QueueItem[]): AccountKey[] => {
  const found = new Map<string, AccountKey>()
  for (const item of items) {
    if (item.status !== 'unmapped') continue
    for (const key of item.preview!.unmappedAccounts) found.set(`${key.institution}\n${key.last4}`, key)
  }
  return [...found.values()].sort((a, b) => a.institution.localeCompare(b.institution) || a.last4.localeCompare(b.last4))
}

const money = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })
const shares = new Intl.NumberFormat('en-US', { maximumFractionDigits: 6 })

/** One line per thing that differs from the account's previous snapshot. */
export const changeLines = (change: AccountChange) => {
  const lines = change.holdings.map((h) => {
    if (h.before === null) return `${h.holding}: new, ${shares.format(h.after!)}`
    if (h.after === null) return `${h.holding}: ${shares.format(h.before)} → gone`
    return `${h.holding}: ${shares.format(h.before)} → ${shares.format(h.after)}`
  })
  if (change.cashBefore !== null && change.cashAfter !== null) {
    lines.push(`Cash: ${money.format(change.cashBefore)} → ${money.format(change.cashAfter)}`)
  }
  return lines
}

/** The changes of the files that will be or were just imported, in queue order. */
export const queueChanges = (items: QueueItem[]) =>
  items.flatMap((item) =>
    item.status === 'ready' || item.status === 'imported'
      ? (item.preview?.changes ?? []).map((change) => ({ file: item.name, change }))
      : []
  )
