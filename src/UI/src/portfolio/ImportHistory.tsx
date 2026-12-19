import { useState } from 'react'
import { Alert, Button, Card, Flex, Popconfirm, Typography } from 'antd'
import { saveErrorMessage } from '../apiErrors'
import { useAccounts, useImports, useRevertImport } from './portfolioQueries'

const SHOWN = 20

const ImportHistory = () => {
  const imports = useImports()
  const accounts = useAccounts()
  const revert = useRevertImport()
  const [all, setAll] = useState(false)
  if (!imports.data?.length) return null
  const names = new Map(accounts.data?.map((a) => [a.accountID, a.displayName]))

  return (
    <Card size="small" title={`History (${imports.data.length})`}>
      {revert.isError && <Alert type="error" showIcon title={saveErrorMessage(revert.error, 'revert the import')} />}
      {imports.data.slice(0, all ? undefined : SHOWN).map((i) => (
        <Flex key={i.importBatchID} justify="space-between" align="center" gap={8} style={{ padding: '4px 0' }}>
          <div style={{ minWidth: 0 }}>
            <Typography.Text delete={i.revertedAt !== null}>
              {i.accountIds.map((id) => names.get(id) ?? id).join(', ')}
              {i.periodEnd && ` · to ${i.periodEnd}`}
            </Typography.Text>
            <br />
            <Typography.Text type="secondary">imported {new Date(i.recordedAt).toLocaleString()}</Typography.Text>
          </div>
          {i.revertedAt === null && (
            <Popconfirm title="Revert this import? Its figures stop counting." onConfirm={() => revert.mutate(i.importBatchID)}>
              <Button size="small">Revert</Button>
            </Popconfirm>
          )}
        </Flex>
      ))}
      {!all && imports.data.length > SHOWN && (
        <Button type="link" onClick={() => setAll(true)}>
          Show all
        </Button>
      )}
    </Card>
  )
}

export default ImportHistory
