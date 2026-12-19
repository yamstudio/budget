import { Alert, Flex, Spin } from 'antd'
import { format } from 'date-fns'
import { failedToLoad } from '../apiErrors'
import { useToday } from '../useToday'
import InstrumentClasses from './InstrumentClasses'
import TargetTree from './TargetTree'
import { categoryRows } from './targetsForm'
import { useAssetCategories, useInstruments, useTargets } from './portfolioQueries'

const Targets = () => {
  const today = format(useToday(), 'yyyy-MM-dd')
  const categories = useAssetCategories()
  const instruments = useInstruments(today)
  const targets = useTargets()

  if ([categories, instruments, targets].some(failedToLoad)) return <Alert type="error" showIcon title="Could not load the targets." />
  if (!categories.data || !instruments.data || !targets.data) return <Spin />
  const rows = categoryRows(categories.data)

  return (
    <Flex vertical gap={12}>
      <TargetTree rows={rows} instruments={instruments.data} sets={targets.data} today={today} />
      <InstrumentClasses rows={rows} instruments={instruments.data} today={today} />
    </Flex>
  )
}

export default Targets
