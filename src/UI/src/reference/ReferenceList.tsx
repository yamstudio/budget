import { useMemo, useState } from 'react'
import { PlusOutlined, SearchOutlined } from '@ant-design/icons'
import { Alert, Button, Empty, Input, Space, Spin, Typography } from 'antd'
import { ExpenseNecessity } from '../lib/api/enums'
import { COLORS } from '../theme'
import { locationSummary, searchRows, sortedByName, visibleDescription } from './referenceRows'
import { useReferenceRows } from './referenceTables'
import type { ReferenceTable } from './referenceTables'
import RowDialog from './RowDialog'
import type { Editing } from './RowDialog'
import { failedToLoad } from '../apiErrors'

const MUTED = COLORS.muted

/** One lookup table: search, the list of rows and the add/edit dialog. */
const ReferenceList = ({ table, q, onSearch }: { table: ReferenceTable; q: string; onSearch: (q: string) => void }) => {
  const rowsQuery = useReferenceRows(table)
  const [editing, setEditing] = useState<Editing | null>(null)
  const sorted = useMemo(() => sortedByName(rowsQuery.data), [rowsQuery.data])
  const shown = useMemo(() => searchRows(sorted, q), [sorted, q])

  return (
    <>
      <Space.Compact style={{ width: '100%' }}>
        <Input
          allowClear
          aria-label={`Search ${table.label.toLowerCase()}`}
          placeholder={`Search ${table.label.toLowerCase()}`}
          prefix={<SearchOutlined />}
          value={q}
          onChange={(e) => onSearch(e.target.value)}
        />
        <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing({ mode: 'add' })}>
          Add
        </Button>
      </Space.Compact>

      {failedToLoad(rowsQuery) ? (
        <Alert type="error" showIcon title="Could not load the list." style={{ marginTop: 16 }} />
      ) : rowsQuery.isPending ? (
        <Spin size="large" style={{ display: 'block', margin: '48px auto' }} />
      ) : (
        <>
          <Typography.Text type="secondary" aria-live="polite" style={{ display: 'block', margin: '12px 4px 0' }}>
            {shown.length === sorted.length
              ? `${sorted.length} ${sorted.length === 1 ? 'entry' : 'entries'}`
              : `${shown.length} of ${sorted.length}`}
          </Typography.Text>
          {shown.length === 0 ? (
            <Empty
              description={sorted.length === 0 ? `No ${table.label.toLowerCase()} yet.` : 'Nothing matches.'}
              style={{ marginTop: 48 }}
            />
          ) : (
            <ul style={{ margin: 0, padding: 0 }}>
              {shown.map((row) => (
                <li key={table.idOf(row)} style={{ listStyle: 'none', borderBottom: '1px solid rgba(128,128,128,0.18)' }}>
                  <button
                    type="button"
                    onClick={() => setEditing({ mode: 'edit', row })}
                    aria-label={`${row.displayName}. Edit`}
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      gap: 12,
                      width: '100%',
                      padding: '12px 4px',
                      background: 'none',
                      border: 0,
                      font: 'inherit',
                      color: 'inherit',
                      textAlign: 'left',
                      cursor: 'pointer',
                    }}
                  >
                    <span style={{ flex: 1, minWidth: 0 }}>
                      <span
                        style={{ display: 'block', fontWeight: 500, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}
                      >
                        {row.displayName}
                      </span>
                      {(visibleDescription(row) || (table.necessity && row.necessity) || (table.location && locationSummary(row))) && (
                        <span
                          style={{
                            display: 'block',
                            fontSize: 13,
                            color: MUTED,
                            overflow: 'hidden',
                            textOverflow: 'ellipsis',
                            whiteSpace: 'nowrap',
                          }}
                        >
                          {[
                            table.necessity && row.necessity !== ExpenseNecessity.Unclassified ? row.necessity : '',
                            table.location ? locationSummary(row) : '',
                            visibleDescription(row),
                          ]
                            .filter(Boolean)
                            .join(' · ')}
                        </span>
                      )}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </>
      )}

      <RowDialog table={table} rows={sorted} editing={editing} onClose={() => setEditing(null)} />
    </>
  )
}

export default ReferenceList
