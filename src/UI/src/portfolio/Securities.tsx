import { useState } from 'react'
import { Alert, Button, Card, Checkbox, Empty, Flex, Input, Modal, Select, Spin, Typography, Upload } from 'antd'
import { format } from 'date-fns'
import { failedToLoad, saveErrorMessage } from '../apiErrors'
import type { InstrumentInput, InstrumentRow, PendingValue } from '../lib/api/generated'
import { useKeepPage } from '../session'
import { useToday } from '../useToday'
import { useDeleteSecurity, useInstruments, usePendingValues, useSaveAlias, useSaveSecurity, useSeedSecurities } from './portfolioQueries'
import { aliasFor, blankSecurity, needsAlias, parseSeed, searchSecurities, securityFor, securityText } from './securitiesRows'

/** What the form is open on: a security to edit, or a pending value to make one from (neither: a new one). */
type Editing = { security?: InstrumentRow; pending?: PendingValue }

const SecurityForm = ({ security, pending, onClose }: Editing & { onClose: () => void }) => {
  useKeepPage()
  const save = useSaveSecurity()
  const remove = useDeleteSecurity()
  const [input, setInput] = useState<InstrumentInput>(() => security ?? (pending ? securityFor(pending) : blankSecurity))
  const field = (label: string, key: 'symbol' | 'name' | 'cusip' | 'isin') => (
    <label>
      <div>{label}</div>
      <Input value={input[key] ?? ''} onChange={(e) => setInput({ ...input, [key]: e.target.value })} />
    </label>
  )
  const submit = () =>
    save.mutate(
      {
        id: security?.instrumentID,
        input,
        alias: pending && needsAlias(pending, input) ? aliasFor(pending, null) : undefined,
      },
      { onSuccess: onClose }
    )

  return (
    <Flex vertical gap={12}>
      {save.isError && <Alert type="error" showIcon title={saveErrorMessage(save.error, 'save the security')} />}
      {remove.isError && <Alert type="error" showIcon title={saveErrorMessage(remove.error, 'delete the security')} />}
      {field('Name', 'name')}
      {field('Ticker or contract code', 'symbol')}
      {field('CUSIP', 'cusip')}
      {field('ISIN', 'isin')}
      <Checkbox checked={input.isCashEquivalent} onChange={(e) => setInput({ ...input, isCashEquivalent: e.target.checked })}>
        Counts as cash
      </Checkbox>
      <Button type="primary" disabled={!input.name.trim()} loading={save.isPending} onClick={submit}>
        Save
      </Button>
      {security && (
        <Button danger loading={remove.isPending} onClick={() => remove.mutate(security.instrumentID, { onSuccess: onClose })}>
          Delete
        </Button>
      )}
    </Flex>
  )
}

const Pending = ({ securities, onCreate }: { securities: InstrumentRow[]; onCreate: (p: PendingValue) => void }) => {
  const pending = usePendingValues()
  const save = useSaveAlias()
  if (failedToLoad(pending)) return <Alert type="error" showIcon title="Could not load what is waiting." />
  if (!pending.data?.length) return null
  const options = securities.map((s) => ({ value: s.instrumentID, label: securityText(s) }))

  return (
    <Card size="small" title={`Not matched (${pending.data.length})`}>
      {save.isError && <Alert type="error" showIcon title={saveErrorMessage(save.error, 'save that')} />}
      {pending.data.map((p) => (
        <Flex key={`${p.institution} ${p.kind} ${p.value}`} wrap gap={8} align="center" style={{ padding: '8px 0' }}>
          <div style={{ flex: '1 1 220px', minWidth: 0 }}>
            <Typography.Text strong style={{ display: 'block', overflowWrap: 'anywhere' }}>
              {p.value}
            </Typography.Text>
            <Typography.Text type="secondary">
              {[p.sampleName, p.institution, `${p.lines} ${p.lines === 1 ? 'line' : 'lines'}`].filter(Boolean).join(' · ')}
            </Typography.Text>
          </div>
          <Select
            aria-label={`Security for ${p.value}`}
            placeholder="It is..."
            value={null}
            showSearch={{ optionFilterProp: 'label' }}
            popupMatchSelectWidth={false}
            options={options}
            onChange={(id: number | null) => id !== null && save.mutate(aliasFor(p, id))}
            style={{ width: 180 }}
          />
          <Button size="small" onClick={() => onCreate(p)}>
            New
          </Button>
          <Button size="small" onClick={() => save.mutate(aliasFor(p, null))}>
            Not a security
          </Button>
        </Flex>
      ))}
    </Card>
  )
}

/** Fills an empty list from a reviewed file. */
const Seed = () => {
  const seed = useSeedSecurities()
  const [unreadable, setUnreadable] = useState(false)
  const read = async (file: File) => {
    const list = parseSeed(await file.text())
    setUnreadable(list === null)
    if (list) seed.mutate(list)
  }

  return (
    <Flex vertical gap={8} align="center">
      {unreadable && <Alert type="error" showIcon title="That file is not a list of securities." />}
      {seed.isError && <Alert type="error" showIcon title={saveErrorMessage(seed.error, 'load the list')} />}
      <Upload
        accept=".json"
        showUploadList={false}
        beforeUpload={(file) => {
          void read(file)
          return false
        }}
      >
        <Button loading={seed.isPending}>Load a reviewed list</Button>
      </Upload>
    </Flex>
  )
}

const Securities = () => {
  const today = format(useToday(), 'yyyy-MM-dd')
  const securities = useInstruments(today)
  const [editing, setEditing] = useState<Editing | null>(null)
  const [text, setText] = useState('')

  if (failedToLoad(securities)) return <Alert type="error" showIcon title="Could not load the securities." />
  if (!securities.data) return <Spin />
  const shown = searchSecurities(securities.data, text)

  return (
    <Flex vertical gap={12}>
      <Pending securities={securities.data} onCreate={(pending) => setEditing({ pending })} />
      <Card size="small" title={`Securities (${securities.data.length})`} extra={<Button onClick={() => setEditing({})}>Add</Button>}>
        {securities.data.length === 0 ? (
          <Empty description="No securities yet">
            <Seed />
          </Empty>
        ) : (
          <Input.Search aria-label="Search securities" allowClear value={text} onChange={(e) => setText(e.target.value)} />
        )}
        {shown.map((s) => (
          <Flex key={s.instrumentID} justify="space-between" align="center" gap={8} style={{ padding: '6px 0' }}>
            <div style={{ minWidth: 0 }}>
              <Typography.Text strong ellipsis style={{ display: 'block' }}>
                {s.symbol ?? s.name}
              </Typography.Text>
              <Typography.Text type="secondary">{[s.symbol && s.name, s.cusip, s.isin].filter(Boolean).join(' · ')}</Typography.Text>
            </div>
            <Button size="small" onClick={() => setEditing({ security: s })}>
              Edit
            </Button>
          </Flex>
        ))}
      </Card>
      <Modal
        open={editing !== null}
        onCancel={() => setEditing(null)}
        footer={null}
        destroyOnHidden
        title={editing?.security ? 'Edit security' : 'New security'}
      >
        {editing && <SecurityForm {...editing} onClose={() => setEditing(null)} />}
      </Modal>
    </Flex>
  )
}

export default Securities
