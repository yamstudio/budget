import { Grid, Tabs } from 'antd'
import { useSearchParams } from 'react-router'
import Accounts from './Accounts'
import Holdings from './Holdings'
import ImportFiles from './ImportFiles'
import Mix from './Mix'
import Securities from './Securities'
import Targets from './Targets'
import { parsePortfolioTab, toPortfolioSearch } from './portfolioParams'
import type { PortfolioTab } from './portfolioParams'

const Portfolio = () => {
  const [search, setSearch] = useSearchParams()
  const tab = parsePortfolioTab(search)
  const narrow = !Grid.useBreakpoint().md

  return (
    <div style={{ flex: 1, overflow: 'auto', padding: narrow ? 12 : 24, minWidth: 0 }}>
      <div style={{ maxWidth: 820, margin: '0 auto' }}>
        {/* Inactive panes stay mounted, so a queue of files survives a look at another tab. */}
        <Tabs
          activeKey={tab}
          onChange={(key) => setSearch(toPortfolioSearch(key as PortfolioTab), { replace: true })}
          items={[
            { key: 'mix', label: 'Mix', children: <Mix /> },
            { key: 'holdings', label: 'Holdings', children: <Holdings /> },
            { key: 'targets', label: 'Targets', children: <Targets /> },
            { key: 'securities', label: 'Securities', children: <Securities /> },
            { key: 'import', label: 'Import', children: <ImportFiles /> },
            { key: 'accounts', label: 'Accounts', children: <Accounts /> },
          ]}
        />
      </div>
    </div>
  )
}

export default Portfolio
