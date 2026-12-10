import React from 'react'
import { createRoot } from 'react-dom/client'
import App from './App.jsx'
import AppErrorBoundary from './components/AppErrorBoundary.jsx'
import TrainerWelcome from './components/TrainerWelcome.jsx'
import './App.css'

const launcher = new URLSearchParams(window.location.search).get('view') === 'welcome'
const start = () => {
  if (window.chrome?.webview) window.chrome.webview.postMessage({ type: 'gpokefarm:launcher-start' })
  else window.location.replace(window.location.pathname)
}
createRoot(document.getElementById('root')).render(<React.StrictMode><AppErrorBoundary>{launcher ? <div className="app copper-theme dark launcher-window"><TrainerWelcome onStart={start}/></div> : <App />}</AppErrorBoundary></React.StrictMode>)
import './BlueTheme.css'
import './CompactHub.css'

import './CopperTheme.css'
import './UnifiedPanels.css'

import './components/HubNavigation.css'
import './PanelPresentation.css'
import './Typography.css'
