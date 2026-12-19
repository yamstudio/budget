import { useState } from 'react'
import { Alert, Button, Card, Dropdown, Empty, Flex, Input, InputNumber, Modal, Popconfirm, Select, Tag, Typography } from 'antd'
import { saveErrorMessage } from '../apiErrors'
import type { InstrumentRow, TargetSetRow } from '../lib/api/generated'
import { useKeepPage } from '../session'
import { useDeleteCategory, useRemoveTargets, useSaveCategories, useSaveTargets } from './portfolioQueries'
import { MAX_DEPTH, addsUp, currentSet, draftFrom, groupSums, instrumentLabel, moved, takesWeights, toTargetInput } from './targetsForm'
import type { CategoryRow, GroupSum, TargetDraft } from './targetsForm'

/** A category to add (under a parent, or at the top) or to rename. */
type NameDraft = { parentID: number | null; row?: CategoryRow }

const NameForm = ({ draft, rows, onClose }: { draft: NameDraft; rows: CategoryRow[]; onClose: () => void }) => {
  useKeepPage()
  const save = useSaveCategories()
  const [name, setName] = useState(draft.row?.name ?? '')

  const submit = () => {
    const { row, parentID } = draft
    const siblings = rows.filter((r) => r.parentID === parentID)
    const sortOrder = row ? row.siblings.indexOf(row.id) : siblings.length
    save.mutate([{ id: row?.id, input: { name, parentID, sortOrder } }], { onSuccess: onClose })
  }

  return (
    <Flex vertical gap={12}>
      {save.isError && <Alert type="error" showIcon title={saveErrorMessage(save.error, 'save the category')} />}
      <Input
        aria-label="Category name"
        maxLength={64}
        autoFocus
        value={name}
        onChange={(e) => setName(e.target.value)}
        onPressEnter={submit}
      />
      <Button type="primary" disabled={!name.trim()} loading={save.isPending} onClick={submit}>
        Save
      </Button>
    </Flex>
  )
}

const SumTag = ({ group }: { group?: GroupSum }) =>
  group ? <Tag color={group.ok ? 'success' : 'error'}>{group.ok ? '100%' : `${group.sum}% of 100%`}</Tag> : null

interface Props {
  rows: CategoryRow[]
  instruments: InstrumentRow[]
  sets: TargetSetRow[]
  today: string
}

const TargetTree = ({ rows, instruments, sets, today }: Props) => {
  const current = currentSet(sets, today)
  // Nothing typed yet shows the set in effect, and follows it when it changes.
  const [edits, setEdits] = useState<TargetDraft | null>(null)
  const [from, setFrom] = useState<string | null>(null)
  const [naming, setNaming] = useState<NameDraft | null>(null)
  const draft = edits ?? draftFrom(current)
  const day = from ?? today
  const save = useSaveTargets()
  const remove = useRemoveTargets()
  const reorder = useSaveCategories()
  const removeCategory = useDeleteCategory()
  useKeepPage(edits !== null)

  const sums = groupSums(rows, draft.percents)
  const change = (part: Partial<TargetDraft>) => setEdits({ ...draft, ...part })
  const options = instruments.filter(takesWeights).map((i) => ({ value: i.instrumentID, label: instrumentLabel(i) }))
  const failed = [
    [save, 'save the targets'],
    [remove, 'remove the targets'],
    [reorder, 'move the category'],
    [removeCategory, 'delete the category'],
  ] as const

  const move = (row: CategoryRow, by: -1 | 1) => {
    const order = moved(row, by)
    if (!order) return
    reorder.mutate(
      order.map((id, sortOrder) => ({ id, input: { name: rows.find((r) => r.id === id)!.name, parentID: row.parentID, sortOrder } }))
    )
  }

  const actions = (row: CategoryRow) => [
    ...(row.depth < MAX_DEPTH ? [{ key: 'add', label: 'Add under it', onClick: () => setNaming({ parentID: row.id }) }] : []),
    { key: 'rename', label: 'Rename', onClick: () => setNaming({ parentID: row.parentID, row }) },
    { key: 'up', label: 'Move up', disabled: !moved(row, -1), onClick: () => move(row, -1) },
    { key: 'down', label: 'Move down', disabled: !moved(row, 1), onClick: () => move(row, 1) },
    { key: 'delete', label: 'Delete', danger: true, disabled: !row.isLeaf, onClick: () => removeCategory.mutate(row.id) },
  ]

  const submit = () =>
    save.mutate(toTargetInput(rows, draft, day), {
      onSuccess: () => {
        setEdits(null)
        setFrom(null)
      },
    })

  return (
    <Card size="small" title="Targets" extra={rows.length > 0 && <SumTag group={sums.get(0)} />}>
      {failed.map(([m, what]) => m.isError && <Alert key={what} type="error" showIcon title={saveErrorMessage(m.error, what)} />)}
      {rows.length === 0 && <Empty description="No categories yet" />}
      {rows.map((row) => (
        <Flex key={row.id} wrap gap={8} align="center" style={{ padding: '6px 0', paddingLeft: (row.depth - 1) * 16 }}>
          <Typography.Text strong={row.depth === 1} ellipsis style={{ flex: '1 1 160px', minWidth: 0 }}>
            {row.name}
          </Typography.Text>
          {/* One group, so the controls never break apart: on a phone they move under the name together. */}
          <Flex gap={8} align="center" style={{ marginLeft: 'auto' }}>
            {!row.isLeaf && <SumTag group={sums.get(row.id)} />}
            {row.isLeaf && (
              <Select
                aria-label={`Preferred instrument for ${row.name}`}
                placeholder="Preferred fund"
                allowClear
                showSearch={{ optionFilterProp: 'label' }}
                options={options}
                value={draft.preferred[row.id]}
                onChange={(value: number | undefined) => {
                  const preferred = { ...draft.preferred }
                  if (value === undefined) delete preferred[row.id]
                  else preferred[row.id] = value
                  change({ preferred })
                }}
                style={{ width: 140 }}
              />
            )}
            <InputNumber
              aria-label={`Target for ${row.name}`}
              min={0}
              max={100}
              precision={4}
              formatter={(v) => (v === undefined || v === null ? '' : String(Number(v)))}
              suffix="%"
              value={draft.percents[row.id] ?? null}
              onChange={(value) => change({ percents: { ...draft.percents, [row.id]: value ?? 0 } })}
              style={{ width: 100 }}
            />
            <Dropdown trigger={['click']} menu={{ items: actions(row) }}>
              <Button type="text" aria-label={`Actions for ${row.name}`}>
                ⋯
              </Button>
            </Dropdown>
          </Flex>
        </Flex>
      ))}
      <Button style={{ marginTop: 8 }} onClick={() => setNaming({ parentID: null })}>
        Add a top category
      </Button>

      {rows.length > 0 && (
        <Flex wrap gap={12} align="end" style={{ marginTop: 16 }}>
          <label>
            <div>Cash reserve</div>
            <InputNumber
              min={0}
              precision={2}
              prefix="$"
              value={draft.cashReserve}
              onChange={(v) => change({ cashReserve: v ?? 0 })}
              style={{ width: 160 }}
            />
          </label>
          <label>
            <div>From</div>
            <Input type="date" value={day} onChange={(e) => setFrom(e.target.value || null)} />
          </label>
          <Button type="primary" disabled={!addsUp(rows, draft.percents)} loading={save.isPending} onClick={submit}>
            Save targets
          </Button>
          {edits && <Button onClick={() => setEdits(null)}>Discard changes</Button>}
        </Flex>
      )}

      {sets.length > 0 && (
        <div style={{ marginTop: 16 }}>
          <Typography.Text type="secondary">Saved targets</Typography.Text>
          {sets.map((set) => (
            <Flex key={set.effectiveFrom} justify="space-between" align="center" gap={8} style={{ padding: '4px 0' }}>
              <span>
                From {set.effectiveFrom} {set === current && <Tag>in effect</Tag>}
              </span>
              <Flex gap={4}>
                <Button size="small" onClick={() => setEdits(draftFrom(set))}>
                  Load
                </Button>
                <Popconfirm title="Remove these targets?" onConfirm={() => remove.mutate(set.effectiveFrom)}>
                  <Button size="small">Remove</Button>
                </Popconfirm>
              </Flex>
            </Flex>
          ))}
        </div>
      )}

      <Modal
        open={naming !== null}
        onCancel={() => setNaming(null)}
        footer={null}
        destroyOnHidden
        title={naming?.row ? 'Rename category' : 'Add category'}
      >
        {naming && <NameForm draft={naming} rows={rows} onClose={() => setNaming(null)} />}
      </Modal>
    </Card>
  )
}

export default TargetTree
