import { Suspense, lazy, useMemo, useState } from 'react'
import { PlusOutlined, SearchOutlined } from '@ant-design/icons'
import { useQueryClient } from '@tanstack/react-query'
import { Alert, Button, Empty, Form, Grid, Input, InputNumber, Modal, Popconfirm, Select, Space, Spin, Tabs, Typography } from 'antd'
import { useSearchParams } from 'react-router'
import { ExpenseNecessity, VendorKind } from '../lib/api/enums'
import { hasMapPlace, startView, vendorPoints } from '../mapPin'
import { COLORS } from '../theme'
import PlaceLookup from '../PlaceLookup'
import { parseReferenceParams, toReferenceSearch } from './referenceParams'
import type { ReferenceParams } from './referenceParams'
import {
  ADDRESS_MAX,
  DESCRIPTION_MAX,
  NAME_MAX,
  PLACE_MAX,
  locationSummary,
  searchRows,
  sortedByName,
  toRow,
  validateCoordinates,
  validateName,
  visibleDescription,
} from './referenceRows'
import type { ReferenceRow, ReferenceValues } from './referenceRows'
import {
  REFERENCE_TABLES,
  referenceErrorMessage,
  tableByKey,
  useDeleteReferenceRow,
  useReferenceRows,
  useSaveReferenceRow,
} from './referenceTables'
import type { ReferenceTable } from './referenceTables'

const MUTED = COLORS.muted
type Editing = { mode: 'add' } | { mode: 'edit'; row: ReferenceRow }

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
        <TableEditor key={table.key} table={table} q={params.q} onSearch={(q) => update({ q })} />
      </div>
    </div>
  )
}

const TableEditor = ({ table, q, onSearch }: { table: ReferenceTable; q: string; onSearch: (q: string) => void }) => {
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

      {rowsQuery.isError ? (
        <Alert type="error" showIcon message="Could not load the list." style={{ marginTop: 16 }} />
      ) : rowsQuery.isPending ? (
        <Spin size="large" style={{ display: 'block', margin: '48px auto' }} />
      ) : (
        <>
          <Typography.Text type="secondary" style={{ display: 'block', margin: '12px 4px 0' }}>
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

const NECESSITY_OPTIONS = Object.values(ExpenseNecessity).map((value) => ({ value, label: value }))
const KIND_OPTIONS = [
  { value: VendorKind.Unclassified, label: 'Not set' },
  { value: VendorKind.Physical, label: 'Physical (a shop or venue)' },
  { value: VendorKind.Remote, label: 'Remote (online, bank, transit)' },
  { value: VendorKind.Individual, label: 'Individual seller' },
]

const RowDialog = ({
  table,
  rows,
  editing,
  onClose,
}: {
  table: ReferenceTable
  rows: ReferenceRow[]
  editing: Editing | null
  onClose: () => void
}) => (
  <Modal
    open={editing !== null}
    onCancel={onClose}
    footer={null}
    destroyOnHidden
    title={editing?.mode === 'edit' ? `Edit ${table.singular}` : `Add ${table.singular}`}
  >
    {editing && <RowForm table={table} rows={rows} editing={editing} onClose={onClose} />}
  </Modal>
)

const PlaceMap = lazy(() => import('../PlaceMap'))

const RowForm = ({
  table,
  rows,
  editing,
  onClose,
}: {
  table: ReferenceTable
  rows: ReferenceRow[]
  editing: Editing
  onClose: () => void
}) => {
  const queryClient = useQueryClient()
  const save = useSaveReferenceRow(queryClient, table)
  const remove = useDeleteReferenceRow(queryClient, table)
  const [error, setError] = useState<string | null>(null)
  const row = editing.mode === 'edit' ? editing.row : undefined
  const editingIndex = row ? rows.indexOf(row) : undefined
  const [form] = Form.useForm<ReferenceValues>()

  const submit = (values: ReferenceValues) => {
    setError(null)
    if (table.location && validateCoordinates(values.latitude, values.longitude)) return // the form already shows why
    save.mutate(
      { id: row ? table.idOf(row) : undefined, row: toRow(values) },
      { onSuccess: onClose, onError: (e) => setError(referenceErrorMessage(e, table, 'save')) }
    )
  }

  return (
    <Form<ReferenceValues>
      form={form}
      layout="vertical"
      requiredMark={false}
      initialValues={{
        displayName: row?.displayName ?? '',
        description: row && visibleDescription(row),
        necessity: table.necessity ? (row?.necessity ?? ExpenseNecessity.Unclassified) : undefined,
        ...(table.location && {
          kind: row?.kind ?? VendorKind.Unclassified,
          address: row?.address ?? '',
          city: row?.city ?? '',
          region: row?.region ?? '',
          country: row?.country ?? '',
          latitude: row?.latitude ?? null,
          longitude: row?.longitude ?? null,
        }),
      }}
      onFinish={submit}
    >
      <Form.Item
        name="displayName"
        label="Name"
        rules={[
          {
            validator: (_, value: string) => {
              const message = validateName(value ?? '', rows, editingIndex)
              return message ? Promise.reject(new Error(message)) : Promise.resolve()
            },
          },
        ]}
      >
        <Input autoFocus maxLength={NAME_MAX + 20} />
      </Form.Item>
      <Form.Item name="description" label="Description (optional)" rules={[{ max: DESCRIPTION_MAX }]}>
        <Input />
      </Form.Item>
      {table.necessity && (
        <Form.Item name="necessity" label="Essential or discretionary">
          <Select options={NECESSITY_OPTIONS} />
        </Form.Item>
      )}
      {table.location && <LocationFields rows={rows} />}
      {error && <Alert type="error" showIcon message={error} style={{ marginBottom: 16 }} />}
      <Space wrap>
        <Button type="primary" htmlType="submit" loading={save.isPending}>
          Save
        </Button>
        {row && (
          <Popconfirm
            title={`Delete this ${table.singular}?`}
            okText="Delete"
            okButtonProps={{ danger: true }}
            onConfirm={() =>
              remove.mutate(table.idOf(row), { onSuccess: onClose, onError: (e) => setError(referenceErrorMessage(e, table, 'delete')) })
            }
          >
            <Button danger loading={remove.isPending}>
              Delete
            </Button>
          </Popconfirm>
        )}
      </Space>
    </Form>
  )
}

/** Vendor-only fields. Coordinates are optional but come as a pair; a place can be as vague as a city. */
const LocationFields = ({ rows }: { rows: ReferenceRow[] }) => {
  const form = Form.useFormInstance<ReferenceValues>()
  const kind = Form.useWatch('kind', form)
  const latitude = Form.useWatch('latitude', form)
  const longitude = Form.useWatch('longitude', form)
  const address = Form.useWatch('address', form)
  const city = Form.useWatch('city', form)
  const region = Form.useWatch('region', form)
  const country = Form.useWatch('country', form)
  const start = useMemo(() => startView(vendorPoints(rows)), [rows])
  const point =
    typeof latitude === 'number' && typeof longitude === 'number' && !validateCoordinates(latitude, longitude)
      ? { latitude, longitude }
      : null
  return (
    <>
      <Form.Item name="kind" label="Kind">
        <Select options={KIND_OPTIONS} />
      </Form.Item>
      <Form.Item name="address" label="Address (optional)" rules={[{ max: ADDRESS_MAX }]}>
        <Input />
      </Form.Item>
      <Space.Compact block style={{ marginBottom: 24 }}>
        <Form.Item name="city" label="City" rules={[{ max: PLACE_MAX }]} style={{ flex: 2, marginBottom: 0 }}>
          <Input />
        </Form.Item>
        <Form.Item name="region" label="State" rules={[{ max: PLACE_MAX }]} style={{ flex: 1, marginBottom: 0 }}>
          <Input />
        </Form.Item>
        <Form.Item name="country" label="Country" rules={[{ max: PLACE_MAX }]} style={{ flex: 1, marginBottom: 0 }}>
          <Input />
        </Form.Item>
      </Space.Compact>
      <Form.Item noStyle dependencies={['latitude', 'longitude']}>
        {({ getFieldValue }) => {
          const message = validateCoordinates(
            getFieldValue('latitude') as number | null | undefined,
            getFieldValue('longitude') as number | null | undefined
          )
          return (
            <Form.Item
              label="Coordinates (optional)"
              validateStatus={message ? 'error' : undefined}
              help={message ?? undefined}
              style={{ marginBottom: 24 }}
            >
              <Space.Compact block>
                <Form.Item name="latitude" noStyle>
                  <InputNumber placeholder="Latitude" step={0.0001} style={{ width: '50%' }} />
                </Form.Item>
                <Form.Item name="longitude" noStyle>
                  <InputNumber placeholder="Longitude" step={0.0001} style={{ width: '50%' }} />
                </Form.Item>
              </Space.Compact>
            </Form.Item>
          )
        }}
      </Form.Item>
      {hasMapPlace(kind) && (
        <Form.Item
          label="Map"
          extra="Click the map or drag the pin to set the coordinates. Map tiles are loaded from OpenStreetMap."
          style={{ marginBottom: 24 }}
        >
          <Suspense fallback={<div style={{ height: 240 }} />}>
            <PlaceMap value={point} start={start} onChange={(p) => form.setFieldsValue(p)} />
          </Suspense>
          {point && (
            <Button size="small" style={{ marginTop: 8 }} onClick={() => form.setFieldsValue({ latitude: null, longitude: null })}>
              Clear pin
            </Button>
          )}
          <PlaceLookup
            values={{ address, city, region, country }}
            point={point}
            onUsePoint={(p) => form.setFieldsValue(p)}
            onUseAddress={(fields) => form.setFieldsValue(fields)}
          />
        </Form.Item>
      )}
    </>
  )
}

export default ReferenceData
