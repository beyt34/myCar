import { Link, useSearchParams } from 'react-router'
import { useLoad, type Report, type StationSummary, type Vehicle } from '../api'
import { Chart } from '../charts'
import { axis, dec1, dec2, int, isoDay, longDate, monthShort, price, shortDate, money, money0 } from '../format'

const PERIODS = { year: 'Bu yıl', '12m': 'Son 12 ay', all: 'Tümü', custom: 'Özel' } as const
type Period = keyof typeof PERIODS

function range(period: Period, params: URLSearchParams): { from?: string; to?: string } {
  const now = new Date()
  if (period === 'year') return { from: `${now.getFullYear()}-01-01` }
  if (period === '12m') return { from: isoDay(new Date(now.getFullYear() - 1, now.getMonth(), now.getDate() + 1)) }
  if (period === 'custom') return { from: params.get('from') ?? undefined, to: params.get('to') ?? undefined }
  return {}
}

export function ReportsPage({ vehicle }: { vehicle: Vehicle }) {
  const [params, setParams] = useSearchParams()
  const requested = params.get('period') as Period
  const period: Period = requested in PERIODS ? requested : '12m'
  const { from, to } = range(period, params)
  const query = new URLSearchParams({ ...(from && { from }), ...(to && { to }) })
  const { data, error, loading } = useLoad<Report>(`/vehicles/${vehicle.id}/report?${query}`)

  const update = (patch: Record<string, string>) =>
    setParams((old) => {
      const next = new URLSearchParams(old)
      for (const [k, v] of Object.entries(patch)) if (v) next.set(k, v); else next.delete(k)
      return next
    }, { replace: true })

  return (
    <div className="page">
      <h1>Raporlar</h1>
      <div className="filters">
        <div className="segments" role="radiogroup" aria-label="Dönem">
          {(Object.keys(PERIODS) as Period[]).map((p) => (
            <label key={p}>
              <input type="radio" name="period" checked={p === period} onChange={() => update({ period: p })} />
              <span>{PERIODS[p]}</span>
            </label>
          ))}
        </div>
        {/* value verilirse URL her güncellendiğinde alan yeniden yazılır ve yarım kalan yıl silinir. */}
        {period === 'custom' && (
          <div className="range">
            <label>Başlangıç <input type="date" defaultValue={from} max={to} onChange={(e) => update({ from: e.target.value })} /></label>
            <label>Bitiş <input type="date" defaultValue={to} min={from} onChange={(e) => update({ to: e.target.value })} /></label>
          </div>
        )}
      </div>
      {error && <p className="notice error" role="alert">{error}</p>}
      {data && (
        <div className={loading ? 'stale' : undefined} aria-busy={loading}>
          {data.count > 0 ? <Content report={data} vehicle={vehicle} />
            : data.serviceCount > 0 ? <Expenses report={data} /> : <Empty vehicle={vehicle} />}
        </div>
      )}
    </div>
  )
}

function Empty({ vehicle }: { vehicle: Vehicle }) {
  return (
    <div className="empty">
      <h2>Bu dönemde kayıt yok</h2>
      <p>Başka bir dönem seç ya da {vehicle.name} için kayıt ekle.</p>
      <Link className="button" to="/data">Geçmişi aktar</Link>
    </div>
  )
}

function Stat({ label, value, unit, note }: { label: string; value: string; unit?: string; note?: string }) {
  return (
    <div>
      <dt>{label}</dt>
      <dd>{value}{unit && <span> {unit}</span>}</dd>
      {note && <dd className="note">{note}</dd>}
    </div>
  )
}

function Expenses({ report: r }: { report: Report }) {
  const total = r.totalCost + r.serviceCost
  const share = (cost: number) => (total === 0 ? undefined : `Payı %${int((cost / total) * 100)}`)
  return (
    <section className="group">
      <h2>Yakıt ve bakım</h2>
      <dl className="stats four">
        <Stat label="Yakıt" value={money0(r.totalCost)} note={share(r.totalCost)} />
        <Stat label="Bakım" value={money0(r.serviceCost)} note={share(r.serviceCost)} />
        <Stat label="Toplam" value={money0(total)} note={`${int(r.count)} dolum, ${int(r.serviceCount)} bakım`} />
        <Stat label="Bakım dahil km başına" value={r.costPerKmWithService === null ? '–' : money(r.costPerKmWithService)} note={r.costPerKm === null ? undefined : `Yalnız yakıt ${money(r.costPerKm)}`} />
      </dl>
    </section>
  )
}

function priceDifference({ priceDifference: d }: StationSummary) {
  if (d === null) return '–'
  const percent = dec1(Math.abs(d) * 100)
  return percent === dec1(0) ? 'Aynı' : `%${percent} ${d < 0 ? 'ucuz' : 'pahalı'}`
}

function Content({ report: r, vehicle }: { report: Report; vehicle: Vehicle }) {
  const show = (n: number | null, format: (n: number) => string) => (n === null ? '–' : format(n))
  const between = (a: number | null, b: number | null, format: (n: number) => string) =>
    a === null || b === null ? undefined : `En düşük ${format(a)}, en yüksek ${format(b)}`
  const monthPoint = (m: Report['months'][number], value: number) => {
    const at = new Date(m.year, m.month - 1)
    return { at, value, label: monthShort(at) }
  }

  return (
    <>
      <p className="muted">
        {r.firstDate && r.lastDate && `${shortDate(r.firstDate)} – ${shortDate(r.lastDate)}, `}{int(r.count)} dolum
      </p>
      <dl className="stats">
        <Stat label="Yakıt gideri" value={money0(r.totalCost)} note={`${int(r.liters)} litre`} />
        <Stat
          label="Km başına" value={show(r.costPerKm, money)}
          note={r.costPerKmAtLastPrice === null ? undefined : `Son litre fiyatıyla ${money(r.costPerKmAtLastPrice)}`}
        />
        <Stat label="Ortalama tüketim" value={show(r.consumption, dec2)} unit="L/100 km" note={between(r.minConsumption, r.maxConsumption, dec2)} />
        <Stat label="Ortalama litre fiyatı" value={show(r.averagePrice, money)} note={between(r.minPrice, r.maxPrice, money)} />
        <Stat label="Mesafe" value={int(r.km)} unit="km" note={r.kmPerDay === null ? undefined : `Günde ${int(r.kmPerDay)} km`} />
        <Stat label="Günlük maliyet" value={show(r.costPerDay, money)} note={r.costDays > 0 ? `${int(r.costDays)} gün` : undefined} />
      </dl>
      <p className="muted small">
        Km başına ve günlük maliyet son dolumu saymaz; o yakıt henüz harcanmadı.
        {r.costDays < r.days && ' Arada girilmemiş dolum olan yol da sayılmaz.'}
      </p>

      {r.serviceCount > 0 && <Expenses report={r} />}

      {r.routine && (
        <section className="group">
          <h2>Yakıt alma rutini</h2>
          <dl className="stats four">
            <Stat label="İki dolum arası" value={int(r.routine.kmBetweenFillups)} unit="km" />
            <Stat label="Dolum sıklığı" value={int(r.routine.daysBetweenFillups)} unit="günde bir" />
            <Stat
              label="Tam depoyla menzil" value={show(r.routine.range, int)} unit={r.routine.range === null ? undefined : 'km'}
              note={vehicle.tankCapacity === null ? 'Araçta depo kapasitesi girilmemiş' : `${axis(vehicle.tankCapacity)} litre depo`}
            />
            <Stat label="Aylık gider tahmini" value={show(r.routine.monthlyCost, money0)} note={r.kmPerDay === null ? undefined : `Günde ${int(r.kmPerDay)} km, son litre fiyatı`} />
          </dl>
        </section>
      )}

      <div className="charts">
        <Chart title="Aylık yakıt gideri" kind="bar" points={r.months.map((m) => monthPoint(m, m.totalCost))} format={money0} axisFormat={int} />
        <Chart
          title="Litre fiyatı" kind="line" format={price} axisFormat={axis}
          points={r.prices.map((p) => ({ at: new Date(p.date), value: p.unitPrice, label: longDate(p.date) }))}
        />
        <Chart
          title="Aylık ortalama tüketim, L/100 km" kind="line" format={dec2} axisFormat={axis}
          points={r.months.filter((m) => m.consumption !== null).map((m) => monthPoint(m, m.consumption!))}
        />
      </div>

      {r.stations.some((s) => s.station !== null) && <section className="block">
        <h2>İstasyonlar</h2>
        <p className="muted small">Fiyat farkı, aynı ayda diğer istasyonlarda ödediğin litre fiyatına göredir. Tüketim, istasyonun yakıtının harcandığı yolların ortalamasıdır.</p>
        <div className="scroll">
          <table>
            <thead><tr><th scope="col">İstasyon</th><th scope="col">Dolum</th><th scope="col">Ort. litre fiyatı</th><th scope="col">Fiyat farkı</th><th scope="col">L/100 km</th><th scope="col">Tutar</th></tr></thead>
            <tbody>
              {r.stations.map((s) => (
                <tr key={s.station ?? ''}>
                  <th scope="row">{s.station ?? 'Belirtilmemiş'}</th>
                  <td>{int(s.count)}</td><td>{money(s.averagePrice)}</td>
                  <td>{priceDifference(s)}{s.comparedMonths > 0 && <small> {int(s.comparedMonths)} ayda</small>}</td>
                  <td>{show(s.consumption, dec2)}</td><td>{money(s.totalCost)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>}

      <details className="block">
        <summary>Aylık tablo</summary>
        <div className="scroll">
          <table>
            <thead><tr><th scope="col">Ay</th><th scope="col">Dolum</th><th scope="col">Km</th><th scope="col">Litre</th><th scope="col">Ort. litre fiyatı</th><th scope="col">L/100 km</th><th scope="col">Tutar</th></tr></thead>
            <tbody>
              {[...r.months].reverse().map((m) => (
                <tr key={`${m.year}-${m.month}`}>
                  <th scope="row">{monthShort(new Date(m.year, m.month - 1))}</th>
                  <td>{int(m.count)}</td><td>{int(m.km)}</td><td>{dec2(m.liters)}</td>
                  <td>{show(m.averagePrice, money)}</td><td>{show(m.consumption, dec2)}</td><td>{money(m.totalCost)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </>
  )
}
