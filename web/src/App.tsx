import { Link, Navigate, NavLink, Route, Routes, useLocation } from 'react-router'
import { DataPage } from './pages/DataPage'
import { FillupPage } from './pages/FillupPage'
import { FillupsPage } from './pages/FillupsPage'
import { ReminderPage } from './pages/ReminderPage'
import { ReportsPage } from './pages/ReportsPage'
import { ServicePage } from './pages/ServicePage'
import { ServicesPage } from './pages/ServicesPage'
import { VehicleForm, VehiclePage, VehiclesPage } from './pages/VehiclesPage'
import { useVehicle } from './vehicle'

const PAGES = [
  ['/', 'Yakıt', 'M5 20V6a2 2 0 0 1 2-2h5a2 2 0 0 1 2 2v14M3.5 20h12M8 8.5h3M14 12h1.5a1.5 1.5 0 0 1 1.5 1.5V16a1.75 1.75 0 0 0 3.5 0V9L17 5.5'],
  ['/services', 'Bakım', 'M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.8-3.8a6 6 0 0 1-8 8l-6.9 6.9a2.1 2.1 0 0 1-3-3l6.9-6.9a6 6 0 0 1 8-8z'],
  ['/reports', 'Raporlar', 'M5 19V11M12 19V5M19 19v-6'],
  ['/vehicles', 'Araçlar', 'M4 16v-3l2-5.5A2 2 0 0 1 7.9 6h8.2A2 2 0 0 1 18 7.5l2 5.5v3M4 16h16M4 16v2.5M20 16v2.5M7.5 13h.01M16.5 13h.01'],
  ['/data', 'Veri', 'M12 4v10m0 0 4-4m-4 4-4-4M5 19h14'],
] as const

function VehiclePicker() {
  const { vehicles, vehicle, select } = useVehicle()
  const active = vehicles.filter((v) => v.isActive)
  const passive = vehicles.filter((v) => !v.isActive)
  if (!vehicle) return null
  // Tek araçta seçilecek bir şey yoktur; adı düz yazıdır.
  if (vehicles.length === 1) return <span className="picker single">{vehicle.name}</span>
  const options = (list: typeof vehicles) => list.map((v) => <option key={v.id} value={v.id}>{v.name}</option>)
  return (
    <label className="picker">
      <span className="visually-hidden">Araç</span>
      <select value={vehicle.id} onChange={(e) => select(Number(e.target.value))}>
        {options(active)}
        {passive.length > 0 && <optgroup label="Pasif">{options(passive)}</optgroup>}
      </select>
    </label>
  )
}

export function App() {
  const { vehicle } = useVehicle()
  const { pathname } = useLocation()
  // Form açıkken ekleme düğmesi gizlenir.
  const canAdd = vehicle?.isActive && !/^\/(fillups|services)\//.test(pathname)
  const [addTo, addLabel] = pathname === '/services' ? ['/services/new', 'Bakım ekle'] : ['/fillups/new', 'Dolum ekle']

  return (
    <>
      <header className="bar">
        <Link to="/" className="brand">myCar</Link>
        <nav aria-label="Sayfalar">
          {PAGES.map(([to, label, icon]) => (
            <NavLink key={to} to={to} end={to === '/'}>
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d={icon} /></svg>
              {label}
            </NavLink>
          ))}
        </nav>
        <VehiclePicker />
        {canAdd && <Link to={addTo} className="button primary add">{addLabel}</Link>}
      </header>
      <main>
        {vehicle ? (
          // Araç değişince sayfa durumu sıfırlanır; önceki aracın verisi görünmez.
          <Routes key={vehicle.id}>
            <Route path="/" element={<FillupsPage vehicle={vehicle} />} />
            <Route path="/fillups/new" element={<FillupPage key="new" vehicle={vehicle} />} />
            <Route path="/fillups/:id" element={<FillupPage vehicle={vehicle} />} />
            <Route path="/services" element={<ServicesPage vehicle={vehicle} />} />
            <Route path="/services/new" element={<ServicePage key="new" vehicle={vehicle} />} />
            <Route path="/services/:id" element={<ServicePage vehicle={vehicle} />} />
            <Route path="/services/reminders/new" element={<ReminderPage key="new" vehicle={vehicle} />} />
            <Route path="/services/reminders/:id" element={<ReminderPage vehicle={vehicle} />} />
            <Route path="/reports" element={<ReportsPage vehicle={vehicle} />} />
            <Route path="/vehicles" element={<VehiclesPage />} />
            <Route path="/vehicles/new" element={<VehicleForm key="new" />} />
            <Route path="/vehicles/:id" element={<VehiclePage />} />
            <Route path="/data" element={<DataPage vehicle={vehicle} />} />
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        ) : (
          <VehicleForm />
        )}
      </main>
    </>
  )
}
