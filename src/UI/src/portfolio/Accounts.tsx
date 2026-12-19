import { useState } from 'react'
import { Alert, Button, Empty, Flex, Spin, Tag, Typography } from 'antd'
import AccountDialog from './AccountDialog'
import type { AccountDraft } from './AccountDialog'
import { failedToLoad } from '../apiErrors'
import { useAccounts } from './portfolioQueries'

const Accounts = () => {
  const accounts = useAccounts()
  const [draft, setDraft] = useState<AccountDraft | null>(null)
  if (failedToLoad(accounts)) return <Alert type="error" showIcon title="Could not load accounts." />
  if (!accounts.data) return <Spin />

  return (
    <Flex vertical gap={8}>
      <Button onClick={() => setDraft({})} style={{ alignSelf: 'flex-start' }}>
        Add account
      </Button>
      {accounts.data.length === 0 && <Empty description="No accounts yet." />}
      {accounts.data.map((account) => (
        <Button key={account.accountID} block onClick={() => setDraft(account)} style={{ height: 'auto', padding: 12 }}>
          <Flex justify="space-between" gap={8} style={{ width: '100%' }}>
            <Typography.Text ellipsis>{account.displayName}</Typography.Text>
            <span>
              {account.closed && <Tag>Closed</Tag>}
              <Typography.Text type="secondary">
                {account.institution} ····{account.last4}
              </Typography.Text>
            </span>
          </Flex>
        </Button>
      ))}
      <AccountDialog draft={draft} onClose={() => setDraft(null)} />
    </Flex>
  )
}

export default Accounts
