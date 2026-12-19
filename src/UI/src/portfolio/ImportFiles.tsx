import { useState } from 'react'
import { Alert, Button, Card, Flex, Space, Tag, Typography } from 'antd'
import { saveErrorMessage } from '../apiErrors'
import type { AccountKey } from '../lib/api/generated'
import { useKeepPage } from '../session'
import AccountDialog from './AccountDialog'
import type { AccountDraft } from './AccountDialog'
import ImportHistory from './ImportHistory'
import { changeLines, countByStatus, inOrder, queueChanges, toItem, unmappedAccounts, withPreview } from './importQueue'
import type { ItemStatus, QueueItem } from './importQueue'
import { useAccounts, useCommitImport, usePreviewImport, useRefreshPortfolio, useSaveAccount } from './portfolioQueries'

const LABELS: Record<ItemStatus, string> = {
  waiting: 'not checked',
  ready: 'ready to import',
  unmapped: 'need an account',
  imported: 'imported',
  held: 'already imported',
  nothing: 'nothing to store',
  refused: 'refused',
}

const ImportFiles = () => {
  const [items, setItems] = useState<QueueItem[]>([])
  const [busy, setBusy] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [draft, setDraft] = useState<AccountDraft | null>(null)
  const preview = usePreviewImport()
  const commit = useCommitImport()
  const refresh = useRefreshPortfolio()
  const save = useSaveAccount()
  const accounts = useAccounts()
  const counts = countByStatus(items)
  useKeepPage(counts.ready + counts.unmapped + counts.waiting > 0)

  // One file at a time. A failed call stops the run; running it again continues with what is left.
  const run = async (queue: QueueItem[], pick: ItemStatus[], step: (item: QueueItem) => Promise<QueueItem>) => {
    setError(null)
    const next = [...queue]
    const todo = next.flatMap((item, i) => (pick.includes(item.status) ? [i] : []))
    try {
      for (const [done, i] of todo.entries()) {
        setBusy(`${done + 1} of ${todo.length}`)
        next[i] = await step(next[i])
        setItems([...next])
      }
    } catch (e) {
      setError(saveErrorMessage(e, 'finish the files'))
    } finally {
      setBusy(null)
    }
  }

  const check = (queue: QueueItem[]) =>
    run(queue, ['waiting', 'unmapped'], async (item) => withPreview(item, await preview.mutateAsync(item.bundle)))

  const importReady = async () => {
    await run(items, ['ready'], async (item) => {
      const result = await commit.mutateAsync(item.bundle)
      return result.importBatchID === null ? withPreview(item, result.preview) : { ...item, status: 'imported' }
    })
    await refresh()
  }

  const choose = async (files: FileList) => {
    // The loaders' manifest sits beside the documents and is not one.
    const chosen = [...files].filter((f) => f.name.endsWith('.json'))
    const queue = inOrder(await Promise.all(chosen.map(async (f) => toItem(f.name, await f.text()))))
    setItems(queue)
    await check(queue)
  }

  const starting = (key: AccountKey) => ({ institution: key.institution, last4: key.last4, displayName: `${key.institution} ${key.last4}` })
  const addAccount = (key: AccountKey) => setDraft(starting(key))

  // Every missing account under its starting name, then the files that waited for them. Names are changed on the Accounts tab.
  const addAll = async (keys: AccountKey[]) => {
    setError(null)
    try {
      for (const [done, key] of keys.entries()) {
        setBusy(`${done + 1} of ${keys.length}`)
        await save.mutateAsync({ input: { ...starting(key), taxTreatment: 'Unclassified', isTraded: false } })
      }
    } catch (e) {
      setError(saveErrorMessage(e, 'add the accounts'))
      setBusy(null)
      return
    }
    await check(items)
  }

  const missing = unmappedAccounts(items)
  const changes = queueChanges(items)
  const names = new Map(accounts.data?.map((a) => [a.accountID, a.displayName]))
  const problems = items.filter((i) => i.status === 'refused')
  const restated = items.filter((i) => i.status === 'ready' && i.preview?.outcome === 'Restate')

  return (
    <Flex vertical gap={12}>
      <label>
        <Typography.Paragraph>
          Choose the bundle files (.json) the loaders wrote. Original statements are never uploaded.
        </Typography.Paragraph>
        <input
          type="file"
          multiple
          accept=".json,application/json"
          disabled={busy !== null}
          onChange={(e) => {
            if (e.target.files?.length) void choose(e.target.files)
            e.target.value = ''
          }}
        />
      </label>
      {error && <Alert type="error" showIcon title={error} />}
      {items.length > 0 && (
        <>
          <Space wrap>
            {(Object.keys(LABELS) as ItemStatus[])
              .filter((status) => counts[status] > 0)
              .map((status) => (
                <Tag key={status} color={status === 'refused' ? 'error' : status === 'unmapped' ? 'warning' : undefined}>
                  {counts[status]} {LABELS[status]}
                </Tag>
              ))}
          </Space>
          {restated.length > 0 && (
            <Alert
              type="info"
              showIcon
              title={`${restated.length} files replace an earlier reading; ${restated.reduce((n, i) => n + i.preview!.entriesRemoved, 0)} old lines would drop out.`}
            />
          )}
          <Space wrap>
            <Button type="primary" disabled={counts.ready === 0 || busy !== null} onClick={() => void importReady()}>
              Import {counts.ready} files
            </Button>
            {counts.waiting + counts.unmapped > 0 && (
              <Button disabled={busy !== null} onClick={() => void check(items)}>
                Check again
              </Button>
            )}
            {busy && <Typography.Text type="secondary">Working, {busy}…</Typography.Text>}
          </Space>
        </>
      )}
      {missing.length > 0 && (
        <Card
          size="small"
          title={`${missing.length} accounts to add`}
          extra={
            <Button size="small" type="primary" disabled={busy !== null} onClick={() => void addAll(missing)}>
              Add all
            </Button>
          }
        >
          {missing.map((key) => (
            <Flex key={`${key.institution} ${key.last4}`} justify="space-between" style={{ padding: '4px 0' }}>
              <span>
                {key.institution} ····{key.last4}
              </span>
              <Button size="small" onClick={() => addAccount(key)}>
                Add
              </Button>
            </Flex>
          ))}
        </Card>
      )}
      {changes.length > 0 && (
        <Card size="small" title="Changes since the previous snapshot">
          {changes.map(({ file, change }) => (
            <div key={`${file} ${change.accountID} ${change.asOf}`} style={{ marginBottom: 8 }}>
              <Typography.Text strong>{names.get(change.accountID) ?? change.accountID}</Typography.Text>{' '}
              <Typography.Text type="secondary">
                {change.holdingsComparedWith ? `${change.holdingsComparedWith} to ${change.asOf}` : change.asOf}
              </Typography.Text>
              {changeLines(change).map((line) => (
                <div key={line} style={{ overflowWrap: 'anywhere' }}>
                  {line}
                </div>
              ))}
            </div>
          ))}
        </Card>
      )}
      {problems.length > 0 && (
        <Card size="small" title="Refused">
          {problems.map((item) => (
            <div key={item.name} style={{ overflowWrap: 'anywhere', marginBottom: 8 }}>
              <Typography.Text>{item.name}</Typography.Text>
              <br />
              <Typography.Text type="secondary">{item.problems.join('; ')}</Typography.Text>
            </div>
          ))}
        </Card>
      )}
      <AccountDialog draft={draft} onClose={() => setDraft(null)} />
      <ImportHistory />
    </Flex>
  )
}

export default ImportFiles
