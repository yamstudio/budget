import { Alert, Card, Empty, Flex, Spin, Statistic, Typography } from 'antd'
import { failedToLoad } from '../apiErrors'
import type { HoldingLine } from '../lib/api/generated'
import { summarizeHoldings } from './holdingsRows'
import type { AccountRow } from './holdingsRows'
import { useAccounts, useHoldings } from './portfolioQueries'

const money = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })
const quantity = new Intl.NumberFormat('en-US', { maximumFractionDigits: 6 })

const Line = ({ label, detail, value }: { label: string; detail?: string; value: number }) => (
  <Flex justify="space-between" gap={12} style={{ padding: '4px 0' }}>
    <div style={{ minWidth: 0 }}>
      <Typography.Text ellipsis style={{ display: 'block' }}>
        {label}
      </Typography.Text>
      {detail && <Typography.Text type="secondary">{detail}</Typography.Text>}
    </div>
    <Typography.Text style={{ whiteSpace: 'nowrap' }}>{money.format(value)}</Typography.Text>
  </Flex>
)

const describe = (h: HoldingLine) =>
  [h.symbol && h.name, `${quantity.format(h.quantity)}${h.price === null ? '' : ` × ${money.format(h.price)}`}`].filter(Boolean).join(' · ')

const AccountCard = ({ row: { account, held, total } }: { row: AccountRow }) => (
  <Card size="small" title={account.displayName} extra={<Typography.Text strong>{money.format(total!)}</Typography.Text>}>
    {held.holdings.map((h, i) => (
      // Lines have no id and never reorder within one answer.
      // eslint-disable-next-line @eslint-react/no-array-index-key
      <Line key={i} label={h.symbol ?? h.name ?? 'Unnamed'} detail={describe(h)} value={h.value} />
    ))}
    {held.holdingsAsOf !== null && held.holdings.length === 0 && <Typography.Paragraph>Nothing held.</Typography.Paragraph>}
    {held.cash !== null && <Line label="Cash" value={held.cash} />}
    <Typography.Text type="secondary">
      {[held.holdingsAsOf && `Holdings as of ${held.holdingsAsOf}`, held.cashAsOf && `Cash as of ${held.cashAsOf}`]
        .filter(Boolean)
        .join(' · ')}
    </Typography.Text>
  </Card>
)

const Holdings = () => {
  const accounts = useAccounts()
  const holdings = useHoldings()
  if (failedToLoad(accounts) || failedToLoad(holdings)) return <Alert type="error" showIcon title="Could not load holdings." />
  if (!accounts.data || !holdings.data) return <Spin />
  const summary = summarizeHoldings(accounts.data, holdings.data)
  if (accounts.data.length === 0) return <Empty description="No accounts yet. Import a file to start." />

  return (
    <Flex vertical gap={12}>
      <Statistic
        title={summary.oldest ? `Reported total (oldest figure ${summary.oldest})` : 'Reported total'}
        value={money.format(summary.total)}
      />
      {summary.missing.length > 0 && (
        <Alert
          type="warning"
          showIcon
          title={`Not in the total, nothing reported yet: ${summary.missing.map((a) => a.displayName).join(', ')}`}
        />
      )}
      {summary.rows.map((row) => (
        <AccountCard key={row.account.accountID} row={row} />
      ))}
    </Flex>
  )
}

export default Holdings
