import { Alert, Modal, Select, Table, Typography } from 'antd'
import type { QueryClient } from '@tanstack/react-query'
import { saveErrorMessage } from '../apiErrors'
import { ExpenseNecessity } from '../lib/api/enums'
import { useExpenseCategories, useUpdateExpenseCategory } from '../Queries'
import { NECESSITY_OPTIONS } from './InsightsFilters'

/** A dialog to mark each expense category as essential or discretionary. */
const ClassifyCategories = ({ open, onClose, queryClient }: { open: boolean; onClose: () => void; queryClient: QueryClient }) => {
  const categories = useExpenseCategories().data
  const mutation = useUpdateExpenseCategory(queryClient)
  return (
    <Modal open={open} onCancel={onClose} onOk={onClose} footer={null} title="Classify categories" destroyOnHidden>
      <Typography.Paragraph type="secondary">
        Mark each category as essential or discretionary. This powers the “Essential / discretionary” grouping and filter.
      </Typography.Paragraph>
      <Table
        size="small"
        pagination={false}
        rowKey="expenseCategoryID"
        dataSource={[...(categories ?? [])].sort((a, b) => (a.displayName ?? '').localeCompare(b.displayName ?? ''))}
        columns={[
          { title: 'Category', dataIndex: 'displayName' },
          {
            title: 'Kind',
            render: (_, category) => (
              <Select
                aria-label={`Kind of ${category.displayName}`}
                value={category.necessity ?? ExpenseNecessity.Unclassified}
                options={NECESSITY_OPTIONS}
                loading={mutation.isPending && mutation.variables?.expenseCategoryID === category.expenseCategoryID}
                onChange={(necessity) => mutation.mutate({ ...category, necessity })}
                style={{ width: 160 }}
              />
            ),
          },
        ]}
      />
      {mutation.isError && <Alert type="error" showIcon message={saveErrorMessage(mutation.error)} />}
    </Modal>
  )
}

export default ClassifyCategories
