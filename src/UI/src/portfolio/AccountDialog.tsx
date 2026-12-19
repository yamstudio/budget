import { useState } from 'react'
import { Alert, Button, Checkbox, Form, Input, Modal, Popconfirm, Select, Space } from 'antd'
import { saveErrorMessage } from '../apiErrors'
import type { Account, AccountInput } from '../lib/api/generated'
import { useKeepPage } from '../session'
import { useDeleteAccount, useSaveAccount } from './portfolioQueries'

/** An account to edit, or the starting values of a new one. */
export type AccountDraft = Partial<Account>

const TREATMENTS: { value: AccountInput['taxTreatment']; label: string }[] = [
  { value: 'Unclassified', label: 'Unclassified' },
  { value: 'Taxable', label: 'Taxable' },
  { value: 'TaxDeferred', label: 'Tax deferred' },
  { value: 'TaxFree', label: 'Tax free' },
]

const AccountForm = ({ draft, onClose }: { draft: AccountDraft; onClose: () => void }) => {
  useKeepPage()
  const save = useSaveAccount()
  const remove = useDeleteAccount()
  const [error, setError] = useState<string | null>(null)
  const id = draft.accountID

  const submit = (values: AccountInput) => {
    setError(null)
    const input = { ...values, opened: values.opened || null, closed: values.closed || null }
    save.mutate({ id, input }, { onSuccess: onClose, onError: (e) => setError(saveErrorMessage(e, 'save the account')) })
  }

  return (
    <Form<AccountInput> layout="vertical" initialValues={{ taxTreatment: 'Unclassified', isTraded: false, ...draft }} onFinish={submit}>
      {error && <Alert type="error" showIcon title={error} style={{ marginBottom: 16 }} />}
      <Form.Item name="displayName" label="Name" rules={[{ required: true, whitespace: true }]}>
        <Input maxLength={64} autoFocus />
      </Form.Item>
      <Form.Item name="institution" label="Institution tag (as in the files)" rules={[{ required: true, whitespace: true }]}>
        <Input maxLength={32} />
      </Form.Item>
      <Form.Item name="last4" label="Last digits" rules={[{ required: true, whitespace: true }]}>
        <Input maxLength={16} />
      </Form.Item>
      <Form.Item name="taxTreatment" label="Tax treatment">
        <Select options={TREATMENTS} />
      </Form.Item>
      <Form.Item name="isTraded" valuePropName="checked">
        <Checkbox>I trade in this account</Checkbox>
      </Form.Item>
      <Form.Item name="opened" label="Opened">
        <Input type="date" />
      </Form.Item>
      <Form.Item name="closed" label="Closed (hides it from holdings)">
        <Input type="date" />
      </Form.Item>
      <Space>
        <Button type="primary" htmlType="submit" loading={save.isPending}>
          Save
        </Button>
        <Button onClick={onClose}>Cancel</Button>
        {id !== undefined && (
          <Popconfirm
            title="Delete this account?"
            onConfirm={() => remove.mutate(id, { onSuccess: onClose, onError: (e) => setError(saveErrorMessage(e, 'delete the account')) })}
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

const AccountDialog = ({ draft, onClose }: { draft: AccountDraft | null; onClose: () => void }) => (
  <Modal open={draft !== null} onCancel={onClose} footer={null} destroyOnHidden title={draft?.accountID ? 'Edit account' : 'Add account'}>
    {draft && <AccountForm draft={draft} onClose={onClose} />}
  </Modal>
)

export default AccountDialog
