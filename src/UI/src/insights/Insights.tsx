import { useMemo, useState } from 'react'
import { Alert, Button, Empty, Grid, Select, Spin, Tabs, Typography } from 'antd'
import { useSearchParams } from 'react-router'
import DateRangeControl from '../DateRangeControl'
import { useToday } from '../useToday'
import { formatDate, resolveRange } from '../dateRange'
import { ExpenseGrouping, IncomeGrouping } from '../lib/api/enums'
import { useExpenseBreakdown, useExpenseCategories, useIncomeBreakdown, usePaymentMethods, useVendors } from '../Queries'
import ClassifyCategories from './ClassifyCategories'
import Filters from './InsightsFilters'
import { BudgetView, FlowChart } from './InsightsViews'
import EChart from './EChart'
import { breakdownHeight, breakdownOption, colorMap, formatMoney, topWithOther, totalsByLabel, trendsOption } from './insightsCharts'
import { InsightsParams, InsightsView, activeFilterCount, parseInsightsParams, toSearchParams } from './insightsParams'
import { QueryClient } from '@tanstack/react-query'
import { failedToLoad } from '../apiErrors'

const GROUP_LABELS: Record<ExpenseGrouping, string> = {
  [ExpenseGrouping.Category]: 'Category',
  [ExpenseGrouping.Vendor]: 'Vendor',
  [ExpenseGrouping.PaymentMethod]: 'Payment method',
  [ExpenseGrouping.Necessity]: 'Essential vs. discretionary',
}
interface InsightsProps {
  queryClient: QueryClient
}

const Insights = ({ queryClient }: InsightsProps) => {
  const [search, setSearch] = useSearchParams()
  const params = useMemo(() => parseInsightsParams(search), [search])
  const update = (patch: Partial<InsightsParams>) => setSearch(toSearchParams({ ...params, ...patch }), { replace: true })
  const narrow = !Grid.useBreakpoint().md
  const [classifying, setClassifying] = useState(false)
  const today = useToday()

  const { fromDate, toDate } = useMemo(() => resolveRange(params, today), [params, today])
  const range = { fromDate: formatDate(fromDate), toDate: formatDate(toDate) }
  const isFlow = params.view === 'flow'
  const isBudget = params.view === 'budget'
  const expenseQuery = useExpenseBreakdown(
    {
      ...range,
      groupBy: params.groupBy,
      byMonth: params.view === 'trends',
      expenseCategoryIds: params.categoryIds,
      vendorIds: params.vendorIds,
      paymentMethodIds: params.paymentMethodIds,
      necessities: params.necessities,
    },
    !isBudget
  )
  const incomeQuery = useIncomeBreakdown({ ...range, groupBy: IncomeGrouping.Source }, isFlow)

  const categories = useExpenseCategories().data
  const vendors = useVendors().data
  const paymentMethods = usePaymentMethods().data

  const slices = useMemo(() => topWithOther(totalsByLabel(expenseQuery.data ?? [])), [expenseQuery.data])
  const colors = useMemo(() => colorMap(slices), [slices])
  const total = slices.reduce((sum, s) => sum + s.amount, 0)

  return (
    <div style={{ flex: 1, overflow: 'auto', padding: narrow ? 12 : 24, minWidth: 0 }}>
      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 12, alignItems: 'center', marginBottom: 12 }}>
        <DateRangeControl value={params} resolved={{ fromDate, toDate }} onChange={update} />
        {!isBudget && (
          <Select
            aria-label="Group by"
            value={params.groupBy}
            onChange={(groupBy) => update({ groupBy })}
            style={{ minWidth: 170 }}
            options={Object.entries(GROUP_LABELS).map(([value, label]) => ({ value, label: `By ${label.toLowerCase()}` }))}
          />
        )}
        <Button onClick={() => setClassifying(true)}>Classify categories</Button>
      </div>

      <Filters params={params} update={update} categories={categories} vendors={vendors} paymentMethods={paymentMethods} narrow={narrow} />

      <Tabs
        activeKey={params.view}
        onChange={(view) => update({ view: view as InsightsView })}
        items={[
          { key: 'breakdown', label: 'Breakdown' },
          { key: 'flow', label: 'Flow' },
          { key: 'trends', label: 'Trends' },
          { key: 'budget', label: 'Budget' },
        ]}
      />

      {isBudget ? (
        <BudgetView params={params} range={range} narrow={narrow} />
      ) : failedToLoad(expenseQuery) || failedToLoad(incomeQuery) ? (
        <Alert type="error" showIcon title="Could not load the data." />
      ) : expenseQuery.isPending || (isFlow && incomeQuery.isPending) ? (
        <Spin size="large" />
      ) : slices.length === 0 ? (
        <Empty description="No spending in this range with these filters." />
      ) : (
        <>
          <Typography.Text type="secondary">
            {formatMoney(total)} spent, {range.fromDate} to {range.toDate}
          </Typography.Text>
          {params.view === 'breakdown' && (
            <EChart
              option={breakdownOption(slices, colors)}
              height={breakdownHeight(slices.length)}
              label={`Spending by ${GROUP_LABELS[params.groupBy]}`}
            />
          )}
          {params.view === 'trends' && (
            <EChart
              option={trendsOption(expenseQuery.data ?? [], { fromDate, toDate }, colors)}
              height={narrow ? 320 : 420}
              label="Monthly spending"
            />
          )}
          {isFlow && (
            <FlowChart
              income={totalsByLabel(incomeQuery.data ?? [])}
              slices={slices}
              colors={colors}
              narrow={narrow}
              filtered={activeFilterCount(params) > 0}
            />
          )}
        </>
      )}

      <ClassifyCategories open={classifying} onClose={() => setClassifying(false)} queryClient={queryClient} />
    </div>
  )
}

export default Insights
