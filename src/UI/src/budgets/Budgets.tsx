import { useMemo, useState } from 'react'
import { ArrowRightOutlined, LeftOutlined, RightOutlined } from '@ant-design/icons'
import { Alert, Button, Grid as AntGrid, InputNumber, Popover, Select, Space, Spin, Typography } from 'antd'
import { useSearchParams } from 'react-router'
import { useExpenseCategories } from '../Queries'
import { saveErrorMessage, statusOf } from '../apiErrors'
import { COLORS } from '../theme'
import { useToday } from '../useToday'
import type { ExpenseCategory } from '../lib/api/generated'
import {
  MONTHS,
  amountsOf,
  changedCells,
  fillEmptyFrom,
  fillForward,
  gridFromRows,
  hasAnyBudget,
  monthStart,
  monthTotals,
  setCell,
  toAmount,
  yearTotal,
} from './budgetGrid'
import type { Grid, MonthAmounts } from './budgetGrid'
import { RUNNING_OUT_DAYS, hintRange, runningOutCategoryIds } from './budgetHints'
import { MAX_YEAR, MIN_YEAR, parseBudgetParams, toBudgetSearch } from './budgetParams'
import { useBudgets, useSaveBudgets } from './budgetQueries'

const MUTED = COLORS.muted
const MONTH_LABELS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
const MONEY = new Intl.NumberFormat(undefined, { maximumFractionDigits: 2 })

type NamedCategory = ExpenseCategory & { expenseCategoryID: number }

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
  const onSave = () => save.mutate(changes, { onSuccess: () => setDraft(null) })
  const edit = (next: Grid) => setDraft(next)
  const canPrefill = !dirty && !hasAnyBudget(saved) && hasAnyBudget(previous)

  if (categoriesQuery.isError || yearQuery.isError) return <Alert type="error" showIcon message="Could not load the budgets." />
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
          message={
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
          message={`Less than ${RUNNING_OUT_DAYS} days of budget left, and the next months are not set: ${runningOut.map((c) => c.displayName).join(', ')}.`}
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
          message={`No budgets are set for ${year}.`}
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

interface EditorProps {
  categories: NamedCategory[]
  grid: Grid
  onEdit: (grid: Grid) => void
}

const AmountInput = ({ label, value, onChange }: { label: string; value: number | null; onChange: (value: number | null) => void }) => (
  <InputNumber
    aria-label={label}
    value={value}
    min={0}
    precision={2}
    controls={false}
    placeholder="–"
    inputMode="decimal"
    onChange={(next) => onChange(toAmount(next))}
    style={{ width: '100%' }}
  />
)

/** "Copy the amount of this month into the months after it" for one category. */
const FillForward = ({ name, amounts, onFill }: { name: string; amounts: MonthAmounts; onFill: (monthIndex: number) => void }) => {
  const lastSet = amounts.reduce<number>((last, amount, i) => (amount === null ? last : i), 0)
  const [monthIndex, setMonthIndex] = useState(lastSet)
  const [open, setOpen] = useState(false)
  return (
    <Popover
      open={open}
      onOpenChange={setOpen}
      trigger="click"
      title={name}
      content={
        <Space direction="vertical">
          <Typography.Text>Copy the amount of</Typography.Text>
          <Select
            aria-label="Month to copy"
            value={monthIndex}
            onChange={setMonthIndex}
            options={MONTH_LABELS.map((label, i) => ({ value: i, label }))}
            style={{ width: 120 }}
          />
          <Button
            type="primary"
            disabled={monthIndex === MONTHS - 1}
            onClick={() => {
              onFill(monthIndex)
              setOpen(false)
            }}
          >
            Fill to December
          </Button>
        </Space>
      }
    >
      <Button aria-label={`Fill ${name} forward`} size="small" type="text" icon={<ArrowRightOutlined />} />
    </Popover>
  )
}

const GridTable = ({ categories, grid, totals, onEdit }: EditorProps & { totals: number[] }) => {
  const cell = { padding: '6px 4px', borderBottom: '1px solid rgba(128,128,128,0.18)' }
  return (
    <div style={{ overflowX: 'auto', background: '#fff', borderRadius: 12, padding: '4px 12px' }}>
      <table style={{ borderCollapse: 'collapse', width: '100%', minWidth: 1100, tableLayout: 'fixed' }}>
        <thead>
          <tr style={{ color: MUTED, fontSize: 13, textAlign: 'left' }}>
            <th style={{ ...cell, width: 170 }}>Category</th>
            {MONTH_LABELS.map((label) => (
              <th key={label} style={{ ...cell, width: 74, textAlign: 'right', paddingRight: 8 }}>
                {label}
              </th>
            ))}
            <th style={{ ...cell, width: 90, textAlign: 'right' }}>Year</th>
            <th style={{ ...cell, width: 40 }} />
          </tr>
        </thead>
        <tbody>
          {categories.map((c) => {
            const amounts = amountsOf(grid, c.expenseCategoryID)
            return (
              <tr key={c.expenseCategoryID}>
                <td style={{ ...cell, fontWeight: 500, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                  {c.displayName}
                </td>
                {amounts.map((amount, i) => (
                  <td key={MONTH_LABELS[i]} style={cell}>
                    <AmountInput
                      label={`${c.displayName}, ${MONTH_LABELS[i]}`}
                      value={amount}
                      onChange={(next) => onEdit(setCell(grid, c.expenseCategoryID, i, next))}
                    />
                  </td>
                ))}
                <td style={{ ...cell, textAlign: 'right', color: MUTED }}>{MONEY.format(yearTotal(amounts))}</td>
                <td style={cell}>
                  <FillForward name={c.displayName} amounts={amounts} onFill={(i) => onEdit(fillForward(grid, c.expenseCategoryID, i))} />
                </td>
              </tr>
            )
          })}
        </tbody>
        <tfoot>
          <tr style={{ fontWeight: 500 }}>
            <td style={cell}>Total</td>
            {totals.map((total, i) => (
              <td key={MONTH_LABELS[i]} style={{ ...cell, textAlign: 'right', paddingRight: 8 }}>
                {MONEY.format(total)}
              </td>
            ))}
            <td style={{ ...cell, textAlign: 'right' }}>{MONEY.format(totals.reduce((sum, t) => sum + t, 0))}</td>
            <td style={cell} />
          </tr>
        </tfoot>
      </table>
    </div>
  )
}

/** On a phone a category is a card with its twelve months in three columns. */
const CardList = ({ categories, grid, onEdit }: EditorProps) => (
  <div style={{ display: 'grid', gap: 12 }}>
    {categories.map((c) => {
      const amounts = amountsOf(grid, c.expenseCategoryID)
      return (
        <section key={c.expenseCategoryID} style={{ background: '#fff', borderRadius: 12, padding: 12 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, marginBottom: 8 }}>
            <span style={{ flex: 1, minWidth: 0, fontWeight: 500, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
              {c.displayName}
            </span>
            <span style={{ color: MUTED, fontSize: 13 }}>{MONEY.format(yearTotal(amounts))} a year</span>
            <FillForward name={c.displayName} amounts={amounts} onFill={(i) => onEdit(fillForward(grid, c.expenseCategoryID, i))} />
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 8 }}>
            {amounts.map((amount, i) => (
              <label key={MONTH_LABELS[i]} style={{ display: 'grid', gap: 2, fontSize: 12, color: MUTED }}>
                {MONTH_LABELS[i]}
                <AmountInput
                  label={`${c.displayName}, ${MONTH_LABELS[i]}`}
                  value={amount}
                  onChange={(next) => onEdit(setCell(grid, c.expenseCategoryID, i, next))}
                />
              </label>
            ))}
          </div>
        </section>
      )
    })}
  </div>
)

export default Budgets
