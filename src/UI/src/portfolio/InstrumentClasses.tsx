import { useState } from 'react'
import { Alert, Button, Card, Checkbox, Empty, Flex, Input, InputNumber, Modal, Select, Tag, Typography } from 'antd'
import { saveErrorMessage } from '../apiErrors'
import type { CategoryWeight, InstrumentRow } from '../lib/api/generated'
import { useKeepPage } from '../session'
import { useSaveInstrument } from './portfolioQueries'
import { categoryPaths, describeInstrument, instrumentLabel, sortInstruments, sumPercents, takesWeights } from './targetsForm'
import type { CategoryRow } from './targetsForm'

interface FormProps {
  instrument: InstrumentRow
  instruments: InstrumentRow[]
  rows: CategoryRow[]
  today: string
  onClose: () => void
}

/** A weight being typed; its key keeps the inputs with their row when one above is removed. */
type Line = { key: number; assetCategoryID?: number; percent: number }

const InstrumentForm = ({ instrument, instruments, rows, today, onClose }: FormProps) => {
  useKeepPage()
  const save = useSaveInstrument()
  const [cash, setCash] = useState(instrument.isCashEquivalent)
  const [sameAs, setSameAs] = useState(instrument.sameAsInstrumentID)
  const [lines, setLines] = useState<Line[]>(() => instrument.weights.map((w, key) => ({ ...w, key })))
  const [from, setFrom] = useState(today)
  const paths = categoryPaths(rows)
  const plain = !cash && sameAs === null
  const total = sumPercents(lines.map((l) => l.percent))
  const complete = lines.every((l) => l.assetCategoryID !== undefined && l.percent > 0) && (lines.length === 0 || total === 100)

  const submit = () => {
    const weights: CategoryWeight[] = plain ? lines.map((l) => ({ assetCategoryID: l.assetCategoryID!, percent: l.percent })) : []
    const same = (a: CategoryWeight[]) => JSON.stringify([...a].sort((x, y) => x.assetCategoryID - y.assetCategoryID))
    // A new version only for weights that differ from those in effect, or that start on another day.
    const changed = plain && (same(weights) !== same(instrument.weights) || from !== today)
    save.mutate(
      {
        id: instrument.instrumentID,
        settings: { isCashEquivalent: sameAs === null && cash, sameAsInstrumentID: sameAs },
        weights: changed ? { effectiveFrom: from, weights } : undefined,
      },
      { onSuccess: onClose }
    )
  }

  const update = (key: number, part: Partial<Line>) => setLines(lines.map((l) => (l.key === key ? { ...l, ...part } : l)))

  return (
    <Flex vertical gap={12}>
      {save.isError && <Alert type="error" showIcon title={saveErrorMessage(save.error, 'save the instrument')} />}
      {instrument.symbol && instrument.name && <Typography.Text type="secondary">{instrument.name}</Typography.Text>}
      <label>
        <div>Same as</div>
        <Select
          allowClear
          showSearch={{ optionFilterProp: 'label' }}
          placeholder="Its own instrument"
          value={sameAs ?? undefined}
          onChange={(v: number | undefined) => setSameAs(v ?? null)}
          options={instruments
            .filter((i) => i.instrumentID !== instrument.instrumentID && i.sameAsInstrumentID === null)
            .map((i) => ({ value: i.instrumentID, label: [i.symbol, i.name].filter(Boolean).join(' · ') }))}
          style={{ width: '100%' }}
        />
      </label>
      {sameAs === null && (
        <Checkbox checked={cash} onChange={(e) => setCash(e.target.checked)}>
          Counts as cash
        </Checkbox>
      )}
      {plain && (
        <>
          {lines.map((line) => (
            <Flex key={line.key} gap={8}>
              <Select
                aria-label="Category"
                placeholder="Category"
                value={line.assetCategoryID}
                onChange={(assetCategoryID: number) => update(line.key, { assetCategoryID })}
                options={rows.filter((r) => r.isLeaf).map((r) => ({ value: r.id, label: paths.get(r.id) }))}
                style={{ flex: 1, minWidth: 0 }}
              />
              <InputNumber
                aria-label="Weight"
                min={0}
                max={100}
                suffix="%"
                value={line.percent}
                onChange={(v) => update(line.key, { percent: v ?? 0 })}
                style={{ width: 100 }}
              />
              <Button type="text" aria-label="Remove category" onClick={() => setLines(lines.filter((l) => l.key !== line.key))}>
                ✕
              </Button>
            </Flex>
          ))}
          <Flex justify="space-between" align="center">
            <Button
              onClick={() => setLines([...lines, { key: Math.max(-1, ...lines.map((l) => l.key)) + 1, percent: Math.max(0, 100 - total) }])}
            >
              Add a category
            </Button>
            {lines.length > 0 && <Tag color={total === 100 ? 'success' : 'error'}>{total === 100 ? '100%' : `${total}% of 100%`}</Tag>}
          </Flex>
          <label>
            <div>Weights count from</div>
            <Input type="date" value={from} onChange={(e) => setFrom(e.target.value || today)} />
          </label>
        </>
      )}
      <Button type="primary" disabled={plain && !complete} loading={save.isPending} onClick={submit}>
        Save
      </Button>
    </Flex>
  )
}

const InstrumentClasses = ({ rows, instruments, today }: { rows: CategoryRow[]; instruments: InstrumentRow[]; today: string }) => {
  const [open, setOpen] = useState<InstrumentRow | null>(null)
  const [all, setAll] = useState(false)
  const paths = categoryPaths(rows)
  const sorted = sortInstruments(instruments)
  const shown = all ? sorted : sorted.filter((i) => i.held)
  const waiting = instruments.filter((i) => i.held && i.needsWeights).length

  return (
    <Card size="small" title="Instruments" extra={waiting > 0 && <Tag color="warning">{waiting} to classify</Tag>}>
      {shown.length === 0 && <Empty description="Nothing held yet" />}
      {shown.map((i) => (
        <Flex key={i.instrumentID} justify="space-between" align="center" gap={8} style={{ padding: '6px 0' }}>
          <div style={{ minWidth: 0 }}>
            <Typography.Text strong ellipsis style={{ display: 'block' }}>
              {instrumentLabel(i)}
            </Typography.Text>
            <Typography.Text type={i.needsWeights && takesWeights(i) ? 'warning' : 'secondary'}>
              {describeInstrument(i, instruments, paths)}
            </Typography.Text>
          </div>
          <Button size="small" onClick={() => setOpen(i)}>
            Edit
          </Button>
        </Flex>
      ))}
      {instruments.length > shown.length && (
        <Button type="link" onClick={() => setAll(true)}>
          Show the {instruments.length - shown.length} no longer held
        </Button>
      )}
      <Modal open={open !== null} onCancel={() => setOpen(null)} footer={null} destroyOnHidden title={open && instrumentLabel(open)}>
        {open && <InstrumentForm instrument={open} instruments={instruments} rows={rows} today={today} onClose={() => setOpen(null)} />}
      </Modal>
    </Card>
  )
}

export default InstrumentClasses
