import { useMemo } from 'react'
import { Grid, Select, Tabs } from 'antd'
import { useSearchParams } from 'react-router'
import { parseReferenceParams, toReferenceSearch } from './referenceParams'
import type { ReferenceParams } from './referenceParams'
import { REFERENCE_TABLES, tableByKey } from './referenceTables'
import ReferenceList from './ReferenceList'

const ReferenceData = () => {
  const [search, setSearch] = useSearchParams()
  const params = useMemo(() => parseReferenceParams(search), [search])
  const update = (patch: Partial<ReferenceParams>) => setSearch(toReferenceSearch({ ...params, ...patch }), { replace: true })
  const narrow = !Grid.useBreakpoint().md
  const table = tableByKey(params.table)

  return (
    <div style={{ flex: 1, overflow: 'auto', padding: narrow ? 12 : 24, minWidth: 0 }}>
      <div style={{ maxWidth: 820, margin: '0 auto' }}>
        {narrow ? (
          // Five tabs do not fit on a phone, so choose the list from a dropdown there.
          <Select
            aria-label="List"
            value={params.table}
            onChange={(key) => update({ table: key, q: '' })}
            options={REFERENCE_TABLES.map((t) => ({ value: t.key, label: t.label }))}
            style={{ width: '100%', marginBottom: 12 }}
          />
        ) : (
          <Tabs
            activeKey={params.table}
            onChange={(key) => update({ table: key as ReferenceParams['table'], q: '' })}
            items={REFERENCE_TABLES.map((t) => ({ key: t.key, label: t.label }))}
          />
        )}
        {/* key resets the search and dialog state when switching tables */}
        <ReferenceList key={table.key} table={table} q={params.q} onSearch={(q) => update({ q })} />
      </div>
    </div>
  )
}

export default ReferenceData
