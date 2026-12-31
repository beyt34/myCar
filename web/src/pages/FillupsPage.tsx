import { useState } from 'react'
import { Link } from 'react-router'
import { useLoad, type Fillup, type History, type MonthSummary, type ServiceHistory, type Vehicle } from '../api'
import { dayMonth, dec2, dec3, int, isoDay, longDate, monthYear, price, money, weekday } from '../format'
import { DueReminders } from './ServicesPage'

export function FillupsPage({ vehicle }: { vehicle: Vehicle }) {
  const fuel = useLoad<History>(`/vehicles/${vehicle.id}/fillups`)
  const care = useLoad<ServiceHistory>(`/vehicles/${vehicle.id}/services`)
  const error = fuel.error ?? care.error
  if (error) return <p className="page notice error" role="alert">{error}</p>
  if (!fuel.data || !care.data) return null

  const fillups = fuel.data.items
  if (fillups.length === 0)
    return (
      <div className="page empty">
        {vehicle.isActive && <DueReminders reminders={care.data.reminders} />}
        <h1>{vehicle.name} için dolum yok</h1>
        <p>İlk dolumu ekle ya da geçmiş dolumlarını bir CSV dosyasından aktar.</p>
        <div className="actions">
          {vehicle.isActive && <Link className="button primary" to="/fillups/new">Dolum ekle</Link>}
          <Link className="button" to="/data">Geçmişi aktar</Link>
        </div>
      </div>
    )

  const byMonth = Map.groupBy(fillups, (f) => f.date.slice(0, 7))
  const summaries = new Map(fuel.data.months.map((m) => [`${m.year}-${String(m.month).padStart(2, '0')}`, m]))

  // Son tam dolumdan beri açık olan aralık sonraki tam dolumda hesaplanır; kalan boşluklar hesaplanamaz.
  const lastFull = fillups.findIndex((f) => f.isFullTank)
  const isOpen = !fillups.slice(0, lastFull).some((f) => f.missedPrevious && f.odometer !== fillups[lastFull]?.odometer)
  const pending = new Set(isOpen ? fillups.slice(0, lastFull + 1) : [])
  return (
    <div className="page">
      <h1 className="visually-hidden">Yakıt</h1>
      {vehicle.isActive && <DueReminders reminders={care.data.reminders} />}
      {vehicle.isActive && fuel.data.next && <Next {...fuel.data.next} />}
      {[...byMonth].map(([month, items]) => (
        <Month key={month} summary={summaries.get(month)!} fillups={items} pending={pending} />
      ))}
    </div>
  )
}

function Next({ date, odometer }: { date: string; odometer: number }) {
  const [today] = useState(() => isoDay(new Date()))
  const late = date.slice(0, 10) < today
  return (
    <p className="next">
      {late ? 'Beklenen dolum' : 'Sonraki dolum'} <strong>{longDate(date)}</strong> civarı, yaklaşık <strong>{int(odometer)} km</strong>
      <small>{late ? 'Tarih geçti. Yakıt aldıysan dolumu ekle.' : 'Son aldığın litreye ve son 90 günün tüketimine göre.'}</small>
    </p>
  )
}

function Month({ summary: m, fillups, pending }: { summary: MonthSummary; fillups: Fillup[]; pending: Set<Fillup> }) {
  return (
    <section className="month">
      <header>
        <h2>{monthYear(new Date(m.year, m.month - 1))}</h2>
        <p>
          {m.km > 0 && <span>{int(m.km)} km</span>}
          {m.consumption !== null && <span>{dec2(m.consumption)} L/100 km</span>}
          <strong>{money(m.totalCost)}</strong>
        </p>
      </header>
      <ul>{fillups.map((f) => <li key={f.id}><FillupRow fillup={f} pending={pending.has(f)} /></li>)}</ul>
    </section>
  )
}

function FillupRow({ fillup: f, pending }: { fillup: Fillup; pending: boolean }) {
  return (
    <Link to={`/fillups/${f.id}`} className="fill">
      <span className="day">
        {dayMonth(f.date)}
        <small>{weekday(f.date)}</small>
      </span>
      <span className="where">
        {f.station ?? f.fuelType}
        {!f.isFullTank && <em>Kısmi</em>}
        {f.missedPrevious && <em>Önceki eksik</em>}
        <small>
          {int(f.odometer)} km{f.distance !== null && ` (+${int(f.distance)})`}
        </small>
      </span>
      <span className="amount">
        {dec3(f.liters)} L<small>{price(f.unitPrice)}/L</small>
      </span>
      <span className="use">
        {f.consumption === null ? (
          <span title={pending ? 'Sonraki tam dolumda hesaplanır' : 'Bu aralığın tüketimi hesaplanamıyor'}>–</span>
        ) : (
          <>{dec2(f.consumption)}<small>L/100 km</small></>
        )}
      </span>
      <span className="cost">{money(f.totalCost)}</span>
    </Link>
  )
}
