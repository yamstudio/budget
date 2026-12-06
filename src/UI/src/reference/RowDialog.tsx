import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { Alert, Button, Form, Input, Modal, Popconfirm, Select, Space } from 'antd'
import { ExpenseNecessity, VendorKind } from '../lib/api/enums'
import LocationFields from './LocationFields'
import { useKeepPage } from '../session'
import { DESCRIPTION_MAX, NAME_MAX, toRow, validateCoordinates, validateName, visibleDescription } from './referenceRows'
import type { ReferenceRow, ReferenceValues } from './referenceRows'
import { referenceErrorMessage, useDeleteReferenceRow, useSaveReferenceRow } from './referenceTables'
import type { ReferenceTable } from './referenceTables'

export type Editing = { mode: 'add' } | { mode: 'edit'; row: ReferenceRow }

const NECESSITY_OPTIONS = Object.values(ExpenseNecessity).map((value) => ({ value, label: value }))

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
  useKeepPage()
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
      {error && <Alert type="error" showIcon title={error} style={{ marginBottom: 16 }} />}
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

export default RowDialog
