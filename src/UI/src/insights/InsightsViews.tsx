import { useMemo } from 'react'
import { Alert, Empty, Spin, Typography } from 'antd'
import { useBudgetComparison } from '../Queries'
import EChart from './EChart'
import { budgetHeight, budgetOption, buildFlow, flowHeight, flowOption, formatMoney } from './insightsCharts'
import type { InsightsParams } from './insightsParams'
import { failedToLoad } from '../apiErrors'

/** Budget versus actual spending per category. */
export const BudgetView = ({
  params,
  range,
  narrow,
}: {
  params: InsightsParams
  range: { fromDate: string; toDate: string }
  narrow: boolean
}) => {
  const query = useBudgetComparison({
    ...range,
    expenseCategoryIds: params.categoryIds,
    vendorIds: params.vendorIds,
    paymentMethodIds: params.paymentMethodIds,
    necessities: params.necessities,
  })
  const rows = query.data ?? []
  const budget = rows.reduce((sum, r) => sum + r.budget, 0)
  const actual = rows.reduce((sum, r) => sum + r.actual, 0)
  if (failedToLoad(query)) return <Alert type="error" showIcon title="Could not load the data." />
  if (query.isPending) return <Spin size="large" />
  if (rows.length === 0) return <Empty description="No budgets or spending in this range with these filters." />
  return (
    <>
      <Typography.Text type="secondary">
        {formatMoney(actual)} spent of {formatMoney(budget)} budgeted, {range.fromDate} to {range.toDate}
      </Typography.Text>
      {(params.vendorIds.length > 0 || params.paymentMethodIds.length > 0) && (
        <Alert
          type="info"
          showIcon
          style={{ margin: '8px 0' }}
          title="Budgets are per category, so vendor and payment-method filters narrow only the spending."
        />
      )}
      <EChart option={budgetOption(rows, narrow)} height={budgetHeight(rows.length)} label="Budget versus actual spending by category" />
    </>
  )
}

/** Where income goes: income sources on the left, spending groups and what is left over on the right. */
export const FlowChart = ({
  income,
  slices,
  colors,
  narrow,
  filtered,
}: {
  income: { label: string; amount: number }[]
  slices: { label: string; amount: number }[]
  colors: Map<string, string>
  narrow: boolean
  filtered: boolean
}) => {
  const flow = useMemo(() => buildFlow(income, slices, colors), [income, slices, colors])
  return (
    <>
      {filtered && (
        <Alert
          type="info"
          showIcon
          style={{ margin: '8px 0' }}
          title="Filters narrow the spending side only, so “Left over” is overstated."
        />
      )}
      <EChart option={flowOption(flow, narrow)} height={flowHeight(flow)} label="Income to spending flow" />
    </>
  )
}
