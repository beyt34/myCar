import { createContext, use, useCallback, useMemo, useState, type ReactNode } from 'react'
import { useLoad, type Vehicle } from './api'

interface VehicleState {
  vehicles: Vehicle[]
  vehicle: Vehicle | null
  select: (id: number) => void
  reload: () => void
}

const Context = createContext<VehicleState | null>(null)
const STORAGE_KEY = 'vehicle'

export function VehicleProvider({ children }: { children: ReactNode }) {
  const { data: vehicles, error, reload } = useLoad<Vehicle[]>('/vehicles')
  const [selectedId, setSelectedId] = useState(() => Number(localStorage.getItem(STORAGE_KEY)))

  const select = useCallback((id: number) => {
    localStorage.setItem(STORAGE_KEY, String(id))
    setSelectedId(id)
  }, [])

  const state = useMemo<VehicleState | null>(() => {
    if (!vehicles) return null
    // Liste aktif araçlarla başlar; seçim yoksa ilk aktif araç açılır.
    return { vehicles, vehicle: vehicles.find((v) => v.id === selectedId) ?? vehicles[0] ?? null, select, reload }
  }, [vehicles, selectedId, select, reload])

  if (error) return <p className="page notice error" role="alert">{error}</p>
  return state && <Context value={state}>{children}</Context>
}

// eslint-disable-next-line react/only-export-components
export function useVehicle() {
  const state = use(Context)
  if (!state) throw new Error('VehicleProvider eksik')
  return state
}
