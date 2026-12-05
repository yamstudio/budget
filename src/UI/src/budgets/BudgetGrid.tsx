import { COLORS } from '../theme'
import { amountsOf, yearTotal } from './budgetGrid'
import { CategoryFillForward, MONEY, MONTH_LABELS, MonthCell } from './BudgetCells'
import type { EditorProps } from './BudgetCells'

const MUTED = COLORS.muted

/** The desktop view: a category per row, a month per column, totals underneath. */
export const GridTable = ({ categories, grid, totals, onEdit }: EditorProps & { totals: number[] }) => {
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
                    <MonthCell category={c} month={i} amount={amount} grid={grid} onEdit={onEdit} />
                  </td>
                ))}
                <td style={{ ...cell, textAlign: 'right', color: MUTED }}>{MONEY.format(yearTotal(amounts))}</td>
                <td style={cell}>
                  <CategoryFillForward category={c} amounts={amounts} grid={grid} onEdit={onEdit} />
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
export const CardList = ({ categories, grid, onEdit }: EditorProps) => (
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
            <CategoryFillForward category={c} amounts={amounts} grid={grid} onEdit={onEdit} />
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 8 }}>
            {amounts.map((amount, i) => (
              <label key={MONTH_LABELS[i]} style={{ display: 'grid', gap: 2, fontSize: 12, color: MUTED }}>
                {MONTH_LABELS[i]}
                <MonthCell category={c} month={i} amount={amount} grid={grid} onEdit={onEdit} />
              </label>
            ))}
          </div>
        </section>
      )
    })}
  </div>
)
