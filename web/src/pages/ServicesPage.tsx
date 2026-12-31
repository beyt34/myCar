import { Link } from 'react-router'
import { useLoad, type Reminder, type Service, type ServiceHistory, type Vehicle } from '../api'
import { dayMonth, int, longDate, monthYear, money } from '../format'

export function ServicesPage({ vehicle }: { vehicle: Vehicle }) {
  const { data, error } = useLoad<ServiceHistory>(`/vehicles/${vehicle.id}/services`)
  if (error) return <p className="page notice error" role="alert">{error}</p>
  if (!data) return null

  return (
    <div className="page">
      <h1>Bakım</h1>
      {vehicle.isActive && (
        <section className="group">
          <div className="heading">
            <h2>Hatırlatmalar</h2>
            <Link className="button" to="/services/reminders/new">Hatırlatma ekle</Link>
          </div>
          {data.reminders.length === 0 ? (
            <p className="muted">Yağ değişimi ya da muayene gibi tekrarlayan işleri ekle; km'si ya da tarihi yaklaşınca Yakıt sayfasının üstünde görünür.</p>
          ) : (
            <ul className="list">{data.reminders.map((r) => <li key={r.id}><ReminderRow reminder={r} /></li>)}</ul>
          )}
        </section>
      )}
      <section className="group">
        <h2>Kayıtlar</h2>
        {data.items.length === 0 ? (
          <p className="muted">{vehicle.name} için bakım kaydı yok.</p>
        ) : (
          <ul className="list">{data.items.map((s) => <li key={s.id}><ServiceRow service={s} /></li>)}</ul>
        )}
      </section>
    </div>
  )
}

function ServiceRow({ service: s }: { service: Service }) {
  return (
    <Link to={`/services/${s.id}`} className="fill service">
      <span className="day">
        {dayMonth(s.date)}
        <small>{s.date.slice(0, 4)}</small>
      </span>
      <span className="where">
        {s.items.map((i) => i.name).join(', ')}
        <small>{int(s.odometer)} km{s.place && `, ${s.place}`}</small>
      </span>
      <span className="cost">{money(s.totalCost)}</span>
    </Link>
  )
}

function limits(r: Reminder) {
  return [r.dueOdometer !== null && `${int(r.dueOdometer)} km`, r.dueDate !== null && longDate(r.dueDate)].filter(Boolean).join(' ya da ')
}

function ReminderRow({ reminder: r }: { reminder: Reminder }) {
  const interval = [r.everyKm !== null && `${int(r.everyKm)} km`, r.everyMonths !== null && `${int(r.everyMonths)} ay`].filter(Boolean).join(' ya da ')
  return (
    <Link to={`/services/reminders/${r.id}`}>
      <span>
        {r.itemName}
        <StatusTag status={r.status} />
        <small>{r.status === 'unknown' ? 'Son yapılışı bilinmiyor; tarihini ve km\'sini gir.' : limits(r)}</small>
        <small>Her {interval}</small>
      </span>
      <span className="left">
        {r.remainingKm !== null && (r.remainingKm > 0 ? `${int(r.remainingKm)} km kaldı` : r.remainingKm < 0 ? `${int(-r.remainingKm)} km geçti` : 'Km doldu')}
        {r.expectedDate !== null && r.status !== 'due' && <small>{monthYear(r.expectedDate)} civarı</small>}
      </span>
    </Link>
  )
}

function StatusTag({ status }: { status: Reminder['status'] }) {
  if (status === 'due') return <em className="due">Zamanı geldi</em>
  if (status === 'soon') return <em>Yaklaşıyor</em>
  return null
}

/** Yakıt sayfasının üstünde yalnız zamanı gelen ve yaklaşan işler görünür. */
export function DueReminders({ reminders }: { reminders: Reminder[] }) {
  const due = reminders.filter((r) => r.status === 'due' || r.status === 'soon')
  if (due.length === 0) return null
  return (
    <ul className="list">
      {due.map((r) => (
        <li key={r.id}>
          <Link to="/services">
            <span>
              {r.itemName}
              <StatusTag status={r.status} />
              <small>{limits(r)}</small>
            </span>
          </Link>
        </li>
      ))}
    </ul>
  )
}
