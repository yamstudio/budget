import { useMemo } from 'react'
import { QueryClientContext } from '@tanstack/react-query'
import type { MenuProps } from 'antd'
import { Flex, Layout, Menu } from 'antd'
import { Navigate, Link, Route, Routes, useLocation, Outlet } from 'react-router'
import Activity from './activity/Activity'
import Budgets from './budgets/Budgets'
import Insights from './insights/Insights'
import Portfolio from './portfolio/Portfolio'
import ReferenceData from './reference/ReferenceData'
import SessionBanner from './SessionBanner'
import { createQueryClient } from './session'

const { Header, Content } = Layout
const queryClient = createQueryClient()

const AppContext = () => {
  return (
    <QueryClientContext value={queryClient}>
      <Outlet />
    </QueryClientContext>
  )
}

const AppHeader = () => {
  const navItems: MenuProps['items'] = [
    {
      key: '/activity',
      label: <Link to="/activity">Activity</Link>,
    },
    {
      key: '/insights',
      label: <Link to="/insights">Insights</Link>,
    },
    {
      key: '/budgets',
      label: <Link to="/budgets">Budgets</Link>,
    },
    {
      key: '/portfolio',
      label: <Link to="/portfolio">Portfolio</Link>,
    },
    {
      key: '/lists',
      label: <Link to="/lists">Lists</Link>,
    },
  ]
  const { pathname } = useLocation()
  const selectedKeys = useMemo(() => {
    if (
      pathname === '/activity' ||
      pathname === '/insights' ||
      pathname === '/budgets' ||
      pathname === '/portfolio' ||
      pathname === '/lists'
    ) {
      return [pathname]
    }
    return []
  }, [pathname])
  return (
    <Header>
      <Menu theme="dark" mode="horizontal" selectedKeys={selectedKeys} items={navItems} style={{ flex: 1, minWidth: 0 }} />
    </Header>
  )
}

const App = () => {
  return (
    <Flex>
      <Layout style={{ height: '100vh', display: 'flex', width: '100%', minWidth: 0 }}>
        <AppHeader />
        <SessionBanner queryClient={queryClient} />
        <Content style={{ flex: 1, display: 'flex', minWidth: 0 }}>
          <Routes>
            <Route path="/" element={<AppContext />}>
              <Route path="activity" element={<Activity />} />
              <Route path="expenses" element={<Navigate to="/activity?type=expense" replace />} />
              <Route path="incomes" element={<Navigate to="/activity?type=income" replace />} />
              <Route path="insights" element={<Insights queryClient={queryClient} />} />
              <Route path="budgets" element={<Budgets />} />
              <Route path="portfolio" element={<Portfolio />} />
              <Route path="lists" element={<ReferenceData />} />
              <Route path="dashboards/*" element={<Navigate to="/insights" replace />} />
              <Route path="/" element={<Navigate to="activity" />} />
              <Route path="*" element={<Navigate to="/" />} />
            </Route>
          </Routes>
        </Content>
      </Layout>
    </Flex>
  )
}

export default App
