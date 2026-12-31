import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import { App } from './App'
import './styles.css'
import { ToastProvider } from './ui'
import { VehicleProvider } from './vehicle'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <BrowserRouter>
      <ToastProvider>
        <VehicleProvider>
          <App />
        </VehicleProvider>
      </ToastProvider>
    </BrowserRouter>
  </StrictMode>,
)
