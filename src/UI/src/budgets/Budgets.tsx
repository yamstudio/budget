import { useMemo, useState } from 'react'
import { LeftOutlined, RightOutlined } from '@ant-design/icons'
import { Alert, Button, Grid as AntGrid, Space, Spin, Typography } from 'antd'
import { useSearchParams } from 'react-router'
import { useExpenseCategories } from '../Queries'
import { failedToLoad, saveErrorMessage, statusOf } from '../apiErrors'
import { useToday } from '../useToday'
import { useKeepPage } from '../session'
import { CardList, GridTable } from './BudgetGrid'
import type { NamedCategory } from './BudgetCells'
import { changedCells, fillEmptyFrom, gridFromRows, hasAnyBudget, monthStart, monthTotals } from './budgetGrid'
import type { Grid } from './budgetGrid'
import { RUNNING_OUT_DAYS, hintRange, runningOutCategoryIds } from './budgetHints'
import { MAX_YEAR, MIN_YEAR, parseBudgetParams, toBudgetSearch } from './budgetParams'
import { useBudgets, useSaveBudgets } from './budgetQueries'

const Budgets = () => {
  const [search, setSearch] = useSearchParams()
  const today = useToday()
  const { year } = useMemo(() => parseBudgetParams(search, today), [search, today])
  const goToYear = (next: number) => setSearch(toBudgetSearch({ year: next }, today), { replace: true })
  const narrow = !AntGrid.useBreakpoint().md

  return (
    <div style={{ flex: 1, overflow: 'auto', padding: narrow ? 12 : 24, minWidth: 0 }}>
      {/* key drops unsaved edits when the year changes (the year buttons are disabled while there are edits) */}
      <YearEditor key={year} year={year} today={today} narrow={narrow} onYear={goToYear} />
    </div>
  )
}

const YearEditor = ({ year, today, narrow, onYear }: { year: number; today: Date; narrow: boolean; onYear: (year: number) => void }) => {
  const categoriesQuery = useExpenseCategories()
  const yearQuery = useBudgets(monthStart(year, 0), `${year}-12-31`)
  const previousQuery = useBudgets(`${year - 1}-01-01`, `${year - 1}-12-31`)
  const hint = useMemo(() => hintRange(today), [today])
  const hintQuery = useBudgets(hint.from, hint.to)
  const save = useSaveBudgets()
  const [draft, setDraft] = useState<Grid | null>(null)

  const saved = useMemo(() => gridFromRows(yearQuery.data ?? [], year), [yearQuery.data, year])
  const previous = useMemo(() => gridFromRows(previousQuery.data ?? [], year - 1), [previousQuery.data, year])
  const grid = draft ?? saved
  const changes = useMemo(() => changedCells(saved, grid, year), [saved, grid, year])
  const categories = useMemo(
    () =>
      (categoriesQuery.data ?? [])
        .filter((c): c is NamedCategory => c.expenseCategoryID !== undefined)
        .sort((a, b) => a.displayName.localeCompare(b.displayName, undefined, { sensitivity: 'base' })),
    [categoriesQuery.data]
  )
  const runningOut = useMemo(() => {
    const ids = new Set(runningOutCategoryIds(hintQuery.data ?? [], today))
    return categories.filter((c) => ids.has(c.expenseCategoryID))
  }, [hintQuery.data, today, categories])
  const totals = useMemo(
    () =>
      monthTotals(
        grid,
        categories.map((c) => c.expenseCategoryID)
      ),
    [grid, categories]
  )

  const dirty = changes.length > 0
  useKeepPage(dirty)
  const onSave = () => save.mutate(changes, { onSuccess: () => setDraft(null) })
  const edit = (next: Grid) => setDraft(next)
  const canPrefill = !dirty && !hasAnyBudget(saved) && hasAnyBudget(previous)

  if (failedToLoad(categoriesQuery) || failedToLoad(yearQuery)) return <Alert type="error" showIcon title="Could not load the budgets." />
  if (categoriesQuery.isPending || yearQuery.isPending) return <Spin size="large" style={{ display: 'block', margin: '48px auto' }} />

  return (
    <div style={{ maxWidth: 1320, margin: '0 auto' }}>
      <Space wrap style={{ width: '100%', justifyContent: 'space-between', marginBottom: 12 }}>
        <Space>
          <Button
            aria-label="Previous year"
            icon={<LeftOutlined />}
            disabled={dirty || year <= MIN_YEAR}
            onClick={() => onYear(year - 1)}
          />
          <Typography.Title level={4} style={{ margin: 0, minWidth: 64, textAlign: 'center' }}>
            {year}
          </Typography.Title>
          <Button aria-label="Next year" icon={<RightOutlined />} disabled={dirty || year >= MAX_YEAR} onClick={() => onYear(year + 1)} />
        </Space>
        <Space>
          <Button disabled={!dirty || save.isPending} onClick={() => setDraft(null)}>
            Discard
          </Button>
          <Button type="primary" disabled={!dirty} loading={save.isPending} onClick={onSave}>
            {dirty ? `Save ${changes.length} ${changes.length === 1 ? 'change' : 'changes'}` : 'Save'}
          </Button>
        </Space>
      </Space>

      {save.isError && (
        <Alert
          type="error"
          showIcon
          style={{ marginBottom: 12 }}
          title={
            statusOf(save.error) === 409
              ? 'Another change got there first. Reload and try again.'
              : saveErrorMessage(save.error, 'save the budgets')
          }
        />
      )}
      {runningOut.length > 0 && (
        <Alert
          type="warning"
          showIcon
          style={{ marginBottom: 12 }}
          title={`Less than ${RUNNING_OUT_DAYS} days of budget left, and the next months are not set: ${runningOut.map((c) => c.displayName).join(', ')}.`}
          action={
            year === today.getFullYear() ? (
              <Button size="small" onClick={() => onYear(year + 1)} disabled={dirty}>
                Open {year + 1}
              </Button>
            ) : undefined
          }
        />
      )}
      {canPrefill && (
        <Alert
          type="info"
          showIcon
          style={{ marginBottom: 12 }}
          title={`No budgets are set for ${year}.`}
          action={
            <Button size="small" onClick={() => edit(fillEmptyFrom(grid, previous))}>
              Fill from {year - 1}
            </Button>
          }
        />
      )}

      {categories.length === 0 ? (
        <Typography.Text type="secondary">Add an expense category in Lists first.</Typography.Text>
      ) : narrow ? (
        <CardList categories={categories} grid={grid} onEdit={edit} />
      ) : (
        <GridTable categories={categories} grid={grid} totals={totals} onEdit={edit} />
      )}
    </div>
  )
}

export default Budgets
