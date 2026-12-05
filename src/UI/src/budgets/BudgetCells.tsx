import { useState } from 'react'
import { ArrowRightOutlined } from '@ant-design/icons'
import { Button, InputNumber, Popover, Select, Space, Typography } from 'antd'
import type { ExpenseCategory } from '../lib/api/generated'
import { MONTHS, fillForward, setCell, toAmount } from './budgetGrid'
import type { Grid, MonthAmounts } from './budgetGrid'

export const MONTH_LABELS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
export const MONEY = new Intl.NumberFormat(undefined, { maximumFractionDigits: 2 })

export type NamedCategory = ExpenseCategory & { expenseCategoryID: number }

/** What the table and the phone cards both receive: the categories, the grid being edited and how to change it. */
export interface EditorProps {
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
        <Space orientation="vertical">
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

/** One month's amount of one category, wired to the grid. Used by both the table and the phone cards. */
export const MonthCell = ({
  category,
  month,
  amount,
  grid,
  onEdit,
}: { category: NamedCategory; month: number; amount: number | null } & Pick<EditorProps, 'grid' | 'onEdit'>) => (
  <AmountInput
    label={`${category.displayName}, ${MONTH_LABELS[month]}`}
    value={amount}
    onChange={(next) => onEdit(setCell(grid, category.expenseCategoryID, month, next))}
  />
)

/** The fill-forward button of one category, wired to the grid. */
export const CategoryFillForward = ({
  category,
  amounts,
  grid,
  onEdit,
}: { category: NamedCategory; amounts: MonthAmounts } & Pick<EditorProps, 'grid' | 'onEdit'>) => (
  <FillForward name={category.displayName} amounts={amounts} onFill={(i) => onEdit(fillForward(grid, category.expenseCategoryID, i))} />
)
