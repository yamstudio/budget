import { Alert, Card, Empty, Flex, Spin, Statistic, Typography } from 'antd'
import { format } from 'date-fns'
import { Link } from 'react-router'
import { failedToLoad } from '../apiErrors'
import { COLORS } from '../theme'
import { useToday } from '../useToday'
import { computeMix, gapKind } from './mixRows'
import type { MixRow } from './mixRows'
import { toPortfolioSearch } from './portfolioParams'
import { useAccounts, useAssetCategories, useHoldings, useInstruments, useTargets } from './portfolioQueries'
import { categoryRows, currentSet } from './targetsForm'

const dollars = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 0 })
const percent = (value: number | null) => (value === null ? '–' : `${value.toFixed(1)}%`)

const COLUMNS = { display: 'grid', gridTemplateColumns: 'minmax(0, 1fr) 52px 52px 96px', columnGap: 8 } as const
const RIGHT = { textAlign: 'right', fontVariantNumeric: 'tabular-nums' } as const
const GAP_COLOR = { under: COLORS.primary, over: COLORS.over, even: COLORS.muted }
const clamp = (value: number) => `${Math.min(100, Math.max(0, value))}%`

const Row = ({ row }: { row: MixRow }) => {
  const kind = gapKind(row.gap)
  return (
    <div style={{ ...COLUMNS, padding: '8px 0 6px', borderTop: `1px solid ${COLORS.line}` }}>
      <Typography.Text strong={row.depth === 1} style={{ paddingLeft: (row.depth - 1) * 12 }}>
        {row.name}
      </Typography.Text>
      <span style={RIGHT}>{percent(row.now)}</span>
      <span style={RIGHT}>{percent(row.target)}</span>
      <span style={{ ...RIGHT, color: GAP_COLOR[kind], fontWeight: 600 }}>
        {kind === 'even' ? 'on target' : `${kind === 'under' ? 'buy' : 'over'} ${dollars.format(Math.abs(row.gap))}`}
      </span>
      {/* The text above says it all; the bar is for the eye. */}
      <div aria-hidden style={{ gridColumn: '1 / -1', position: 'relative', height: 6, marginTop: 4, background: COLORS.page }}>
        <div style={{ position: 'absolute', inset: 0, width: clamp(row.now ?? 0), background: COLORS.primary, borderRadius: 3 }} />
        <div style={{ position: 'absolute', top: -3, left: clamp(row.target), width: 2, height: 12, background: COLORS.marker }} />
      </div>
    </div>
  )
}

const Mix = () => {
  const today = format(useToday(), 'yyyy-MM-dd')
  const accounts = useAccounts()
  const holdings = useHoldings()
  const categories = useAssetCategories()
  const instruments = useInstruments(today)
  const targets = useTargets()

  if ([accounts, holdings, categories, instruments, targets].some(failedToLoad)) {
    return <Alert type="error" showIcon title="Could not load the mix." />
  }
  if (!accounts.data || !holdings.data || !categories.data || !instruments.data || !targets.data) return <Spin />
  const set = currentSet(targets.data, today)
  if (!set) {
    return (
      <Empty description="No targets in effect">
        <Link to={{ search: toPortfolioSearch('targets').toString() }}>Set targets</Link>
      </Empty>
    )
  }
  const mix = computeMix(categoryRows(categories.data), instruments.data, accounts.data, holdings.data, set)

  return (
    <Flex vertical gap={12}>
      <Card size="small">
        <Flex wrap gap="12px 32px">
          <Statistic title="To allocate" value={dollars.format(mix.total)} />
          <Statistic title="Cash reserve" value={dollars.format(set.cashReserve)} />
          <Statistic title={mix.spare < 0 ? 'Short of the reserve' : 'Cash waiting above it'} value={dollars.format(Math.abs(mix.spare))} />
        </Flex>
      </Card>
      {mix.missing.length > 0 && (
        <Alert type="warning" showIcon title={`Not counted, nothing reported yet: ${mix.missing.map((a) => a.displayName).join(', ')}`} />
      )}
      <Card size="small">
        <Typography.Text type="secondary" style={COLUMNS}>
          <span>Category</span>
          <span style={RIGHT}>Now</span>
          <span style={RIGHT}>Target</span>
          <span style={RIGHT}>To reach it</span>
        </Typography.Text>
        {mix.rows.map((row) => (
          <Row key={row.key} row={row} />
        ))}
      </Card>
      {mix.oldest && (
        <Typography.Text type="secondary">
          Oldest figure: {mix.oldest.account.displayName}, {mix.oldest.day}.{' '}
          <Link to={{ search: toPortfolioSearch('holdings').toString() }}>See holdings</Link>
        </Typography.Text>
      )}
    </Flex>
  )
}

export default Mix
