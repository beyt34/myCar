import { useMemo, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { api, ApiError, useLoad, type Fillup, type FillupInput, type History, type Vehicle } from '../api'
import { dec3, inputNumber, int, isoDay, isoTime, parseNumber } from '../format'
import { ConfirmButton, Field, Switch, useToast } from '../ui'

export function FillupPage({ vehicle }: { vehicle: Vehicle }) {
  const { id } = useParams()
  const { data, error } = useLoad<History>(`/vehicles/${vehicle.id}/fillups`)
  if (error) return <p className="page notice error" role="alert">{error}</p>
  if (!data) return null

  const existing = id ? data.items.find((f) => f.id === Number(id)) : undefined
  if (id && !existing)
    return (
      <div className="page empty">
        <h1>Bu dolum {vehicle.name} kayıtlarında yok</h1>
        <p>Silinmiş ya da başka bir araca ait olabilir.</p>
        <Link className="button" to="/">Yakıta dön</Link>
      </div>
    )
  return <FillupForm key={existing?.id ?? 'new'} vehicle={vehicle} existing={existing} history={data.items} />
}

type Amount = 'unitPrice' | 'totalCost' | 'liters'
const DECIMALS: Record<Amount, number> = { unitPrice: 3, totalCost: 2, liters: 3 }

/** İki değerden üçüncüsünü hesaplar. */
function solve(target: Amount, v: Record<Amount, number | null>): number | null {
  const { unitPrice: p, totalCost: t, liters: l } = v
  if (target === 'unitPrice') return t && l ? t / l : null
  if (target === 'totalCost') return p && l ? p * l : null
  return t && p ? t / p : null
}

function useAmounts(initial: Partial<Record<Amount, number>>, isNew: boolean) {
  const text = (a: Amount) => (initial[a] === undefined ? '' : inputNumber(initial[a], DECIMALS[a]))
  const [values, setValues] = useState({ unitPrice: text('unitPrice'), totalCost: text('totalCost'), liters: text('liters') })
  // En son yazılan başta. Boş alan varsa o, yoksa sondaki hesaplanır.
  const [order, setOrder] = useState<Amount[]>(isNew ? ['unitPrice', 'totalCost', 'liters'] : ['totalCost', 'liters', 'unitPrice'])
  const [computed, setComputed] = useState<Amount | null>(null)

  const parsed = Object.fromEntries((Object.keys(values) as Amount[]).map((a) => [a, parseNumber(values[a], DECIMALS[a])])) as Record<Amount, number | null>

  function edit(field: Amount, value: string) {
    const others = order.filter((a) => a !== field)
    const target = others.find((a) => values[a].trim() === '') ?? others[1]
    const nextOrder = [field, ...others.filter((a) => a !== target), target]
    const result = solve(target, { ...parsed, [field]: parseNumber(value, DECIMALS[field]) })
    setOrder(nextOrder)
    setComputed(result === null ? null : target)
    setValues({ ...values, [field]: value, ...(result !== null && { [target]: inputNumber(result, DECIMALS[target]) }) })
  }
  return { values, parsed, computed, edit }
}

function FillupForm({ vehicle, existing, history }: { vehicle: Vehicle; existing?: Fillup; history: Fillup[] }) {
  const navigate = useNavigate()
  const toast = useToast()
  const last = history[0] as Fillup | undefined
  const [now] = useState(() => new Date())
  const [form, setForm] = useState({
    day: existing?.date.slice(0, 10) ?? isoDay(now),
    time: existing?.date.slice(11, 16) ?? isoTime(now),
    odometer: existing ? String(existing.odometer) : '',
    fuelType: existing?.fuelType ?? last?.fuelType ?? vehicle.fuelType,
    // Unutulan "tam" işareti yalnız aralığı uzatır, yanlış işaret ise tüketimi bozar; o yüzden kapalı başlar.
    isFullTank: existing?.isFullTank ?? false,
    missedPrevious: existing?.missedPrevious ?? false,
    station: existing ? (existing.station ?? '') : (last?.station ?? ''),
    note: existing?.note ?? '',
  })
  const amounts = useAmounts(existing ?? { unitPrice: last?.unitPrice }, !existing)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [message, setMessage] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const stations = useMemo(() => [...new Set(history.map((f) => f.station).filter((s) => s !== null))], [history])
  const fuelTypes = useMemo(() => [...new Set([vehicle.fuelType, ...history.map((f) => f.fuelType)])], [vehicle, history])

  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }))

  async function submit(e: FormEvent) {
    e.preventDefault()
    const odometer = parseNumber(form.odometer, 0)
    const { unitPrice, totalCost, liters } = amounts.parsed
    const found: Record<string, string> = {}
    if (!form.day) found.date = 'Tarih gir.'
    if (!odometer) found.odometer = 'Kilometreyi gir.'
    else if (!Number.isInteger(odometer)) found.odometer = 'Kilometreyi ondalıksız gir.'
    if (!unitPrice) found.unitPrice = 'Litre fiyatını gir.'
    if (!totalCost) found.totalCost = 'Toplam tutarı gir.'
    if (!liters) found.liters = 'Litreyi gir.'
    setErrors(found)
    setMessage(Object.keys(found).length > 0 ? 'İşaretli alanları düzelt.' : null)
    if (!odometer || !unitPrice || !totalCost || !liters || Object.keys(found).length > 0) return

    const input: FillupInput = {
      date: `${form.day}T${form.time || '00:00'}:00`,
      odometer, unitPrice, totalCost, liters,
      fuelType: form.fuelType,
      isFullTank: form.isFullTank,
      missedPrevious: form.missedPrevious,
      station: form.station,
      note: form.note,
    }
    setSaving(true)
    try {
      await (existing ? api(`/fillups/${existing.id}`, 'PUT', input) : api(`/vehicles/${vehicle.id}/fillups`, 'POST', input))
      toast(existing ? 'Dolum güncellendi' : 'Dolum kaydedildi')
      navigate('/')
    } catch (error) {
      if (error instanceof ApiError) setErrors(error.fields)
      setMessage((error as Error).message)
      setSaving(false)
    }
  }

  async function remove() {
    try {
      await api(`/fillups/${existing!.id}`, 'DELETE')
      toast('Dolum silindi')
      navigate('/')
    } catch (error) {
      setMessage((error as Error).message)
    }
  }

  const amountField = (field: Amount, label: string, unit: string) => (
    <Field
      label={label}
      unit={unit}
      inputMode="decimal"
      value={amounts.values[field]}
      onChange={(e) => amounts.edit(field, e.target.value)}
      error={errors[field]}
      hint={amounts.computed === field ? 'Hesaplandı' : undefined}
    />
  )

  const { liters } = amounts.parsed
  const overCapacity = vehicle.tankCapacity !== null && liters !== null && liters > vehicle.tankCapacity

  return (
    <form className="page narrow" onSubmit={submit} noValidate>
      <h1>{existing ? 'Dolumu düzenle' : 'Yeni dolum'}</h1>
      <div className="row">
        <Field label="Tarih" type="date" max={isoDay(now)} value={form.day} onChange={(e) => set({ day: e.target.value })} error={errors.date} />
        <Field label="Saat" type="time" value={form.time} onChange={(e) => set({ time: e.target.value })} />
      </div>
      <Field
        label="Kilometre sayacı"
        unit="km"
        inputMode="numeric"
        autoFocus={!existing}
        value={form.odometer}
        onChange={(e) => set({ odometer: e.target.value })}
        error={errors.odometer}
        hint={!existing && last ? `Son dolumda ${int(last.odometer)} km` : undefined}
      />
      <fieldset>
        <legend>Tutar <small>İkisini gir, üçüncüsü hesaplanır.</small></legend>
        <div className="row three">
          {amountField('unitPrice', 'Litre fiyatı', '₺')}
          {amountField('totalCost', 'Toplam', '₺')}
          {amountField('liters', 'Litre', 'L')}
        </div>
        {overCapacity && (
          <p className="notice warning">Depo kapasitesi {dec3(vehicle.tankCapacity!).replace(/,?0+$/, '')} L girilmiş. Litre doğruysa kaydedebilirsin.</p>
        )}
      </fieldset>
      <Switch
        label="Depo tam doldu"
        hint="Tüketim, tam dolumdan tam doluma hesaplanır."
        checked={form.isFullTank}
        onChange={(isFullTank) => set({ isFullTank })}
      />
      {(existing ? existing.distance !== null : last) && (
        <Switch
          label="Arada girmediğim dolum var"
          hint="Önceki kayıttan sonra yakıt alıp girmediysen aç. O aralık tüketim ve maliyet ortalamasına katılmaz."
          checked={form.missedPrevious}
          onChange={(missedPrevious) => set({ missedPrevious })}
        />
      )}
      <div className="row">
        <Field label="İstasyon" list="stations" value={form.station} onChange={(e) => set({ station: e.target.value })} />
        <Field label="Yakıt türü" list="fuel-types" value={form.fuelType} onChange={(e) => set({ fuelType: e.target.value })} error={errors.fuelType} />
        <datalist id="stations">{stations.map((s) => <option key={s} value={s} />)}</datalist>
        <datalist id="fuel-types">{fuelTypes.map((s) => <option key={s} value={s} />)}</datalist>
      </div>
      <Field label="Not" value={form.note} onChange={(e) => set({ note: e.target.value })} />
      {message && <p className="notice error" role="alert">{message}</p>}
      <div className="actions">
        <button className="button primary" disabled={saving}>{existing ? 'Değişikliği kaydet' : 'Dolumu kaydet'}</button>
        <Link className="button" to="/">Vazgeç</Link>
        {existing && <ConfirmButton label="Dolumu sil" question="Bu dolum silinsin mi? Geri alınamaz." onConfirm={remove} />}
      </div>
    </form>
  )
}
