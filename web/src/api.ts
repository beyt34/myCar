import { useCallback, useEffect, useRef, useState } from 'react'

export interface Vehicle {
  id: number
  name: string
  make: string | null
  model: string | null
  year: number | null
  plate: string | null
  tankCapacity: number | null
  fuelType: string
  isActive: boolean
}

export interface FillupInput {
  date: string
  odometer: number
  fuelType: string
  unitPrice: number
  totalCost: number
  liters: number
  isFullTank: boolean
  missedPrevious: boolean
  station: string | null
  note: string | null
}

export interface Fillup extends FillupInput {
  id: number
  distance: number | null
  consumption: number | null
}

export interface MonthSummary {
  year: number
  month: number
  count: number
  totalCost: number
  liters: number
  km: number
  consumption: number | null
  averagePrice: number | null
}

export interface History {
  items: Fillup[]
  months: MonthSummary[]
  next: { date: string; odometer: number } | null
}

export interface Service {
  id: number
  date: string
  odometer: number
  items: { name: string; cost: number }[]
  totalCost: number
  place: string | null
  note: string | null
}

export interface Reminder {
  id: number
  itemName: string
  everyKm: number | null
  everyMonths: number | null
  baseDate: string | null
  baseOdometer: number | null
  lastDate: string | null
  lastOdometer: number | null
  dueDate: string | null
  dueOdometer: number | null
  remainingKm: number | null
  expectedDate: string | null
  status: 'due' | 'soon' | 'ok' | 'unknown'
}

export interface ServiceHistory {
  items: Service[]
  reminders: Reminder[]
  itemNames: string[]
  current: { date: string; odometer: number } | null
}

export interface StationSummary {
  station: string | null
  count: number
  totalCost: number
  liters: number
  averagePrice: number
  consumption: number | null
  priceDifference: number | null
  comparedMonths: number
}

export interface Report {
  count: number
  fullCount: number
  firstDate: string | null
  lastDate: string | null
  totalCost: number
  liters: number
  km: number
  days: number
  averagePrice: number | null
  minPrice: number | null
  maxPrice: number | null
  lastPrice: number | null
  consumption: number | null
  minConsumption: number | null
  maxConsumption: number | null
  costPerKm: number | null
  costPerDay: number | null
  costDays: number
  kmPerDay: number | null
  costPerKmAtLastPrice: number | null
  routine: { kmBetweenFillups: number; daysBetweenFillups: number; range: number | null; monthlyCost: number | null } | null
  serviceCount: number
  serviceCost: number
  costPerKmWithService: number | null
  months: MonthSummary[]
  stations: StationSummary[]
  prices: { date: string; unitPrice: number }[]
}

export interface ImportRow {
  line: number
  status: 'new' | 'duplicate' | 'error'
  message: string | null
  date: string | null
  odometer: number | null
  unitPrice: number | null
  totalCost: number | null
  liters: number | null
}

export interface ImportResult {
  committed: boolean
  newCount: number
  duplicateCount: number
  errorCount: number
  rows: ImportRow[]
  after: Report | null
}

export class ApiError extends Error {
  readonly fields: Record<string, string>

  constructor(message: string, fields: Record<string, string> = {}) {
    super(message)
    this.fields = fields
  }
}

export async function api<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError("Uygulamaya ulaşılamıyor. IIS'in çalıştığını kontrol et.")
  }
  if (response.ok) return (response.status === 204 ? undefined : await response.json()) as T

  const problem = await response.json().catch(() => null)
  if (problem?.errors) {
    const fields = Object.fromEntries(Object.entries<string[]>(problem.errors).map(([k, v]) => [k, v[0]]))
    throw new ApiError('İşaretli alanları düzelt.', fields)
  }
  if (response.status === 404) throw new ApiError('Kayıt bulunamadı. Silinmiş olabilir.')
  throw new ApiError(problem?.detail ?? `İşlem tamamlanamadı (hata ${response.status}).`)
}

/** Yeni yanıt gelene kadar önceki veriyi korur; ekran titremez. */
export function useLoad<T>(path: string | null) {
  const [state, setState] = useState<{ path: string | null; data: T | null; error: string | null }>({ path: null, data: null, error: null })
  const [version, setVersion] = useState(0)
  const request = useRef(0)

  useEffect(() => {
    if (path === null) return
    const current = ++request.current
    api<T>(path).then(
      (data) => current === request.current && setState({ path, data, error: null }),
      (e: Error) => current === request.current && setState({ path, data: null, error: e.message }),
    )
  }, [path, version])

  const reload = useCallback(() => setVersion((v) => v + 1), [])
  return { data: state.data, error: state.error, loading: path !== state.path, reload }
}
