import React from 'react'
import ReactDOM from 'react-dom/client'
import { ConfigProvider } from 'antd'
import { BrowserRouter } from 'react-router'
import './index.css'
import App from './App'
import { theme, withMotion } from './theme'
import { useReducedMotion } from './useReducedMotion'

const Root = () => (
  <ConfigProvider theme={withMotion(theme, !useReducedMotion())}>
    <BrowserRouter>
      <App />
    </BrowserRouter>
  </ConfigProvider>
)

const root = ReactDOM.createRoot(document.getElementById('root') as HTMLElement)
root.render(
  <React.StrictMode>
    <Root />
  </React.StrictMode>
)
