import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { api, ApiError, useLoad, type Reminder, type ServiceHistory, type Vehicle } from '../api'
import { int, isoDay, longDate, parseNumber } from '../format'
import { ConfirmButton, Field, useToast } from '../ui'

export function ReminderPage({ vehicle }: { vehicle: Vehicle }) {
  const { id } = useParams()
  const { data, error } = useLoad<ServiceHistory>(`/vehicles/${vehicle.id}/services`)
  if (error) return <p className="page notice error" role="alert">{error}</p>
  if (!data) return null

  const existing = id ? data.reminders.find((r) => r.id === Number(id)) : undefined
  if (id && !existing)
    return (
      <div className="page empty">
        <h1>Bu hatırlatma {vehicle.name} için yok</h1>
        <p>Silinmiş ya da başka bir araca ait olabilir.</p>
        <Link className="button" to="/services">Bakıma dön</Link>
      </div>
    )
  return <ReminderForm key={existing?.id ?? 'new'} vehicle={vehicle} existing={existing} itemNames={data.itemNames} />
}

function ReminderForm({ vehicle, existing, itemNames }: { vehicle: Vehicle; existing?: Reminder; itemNames: string[] }) {
  const navigate = useNavigate()
  const toast = useToast()
  const [today] = useState(() => isoDay(new Date()))
  const text = (n: number | null | undefined) => (n === null || n === undefined ? '' : String(n))
  const [form, setForm] = useState({
    itemName: existing?.itemName ?? '',
    everyKm: text(existing?.everyKm),
    everyMonths: text(existing?.everyMonths),
    baseDate: existing?.baseDate?.slice(0, 10) ?? '',
    baseOdometer: text(existing?.baseOdometer),
  })
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [message, setMessage] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  // Elle girilen başlangıçtan sonra bakım kaydı eklendiyse hatırlatma o kayıttan sayar.
  const fromRecord = existing && existing.lastDate !== null && existing.lastOdometer !== null
    && (existing.lastDate !== existing.baseDate || existing.lastOdometer !== existing.baseOdometer)
    ? `${longDate(existing.lastDate)}, ${int(existing.lastOdometer)} km` : null

  const bind = (key: keyof typeof form) => ({
    value: form[key],
    error: errors[key],
    onChange: (e: { target: { value: string } }) => setForm((f) => ({ ...f, [key]: e.target.value })),
  })

  async function submit(e: FormEvent) {
    e.preventDefault()
    const found: Record<string, string> = {}
    const whole = (key: 'everyKm' | 'everyMonths' | 'baseOdometer') => {
      if (!form[key].trim()) return null
      const n = parseNumber(form[key], 0)
      if (n === null || !Number.isInteger(n)) found[key] = 'Tam sayı gir.'
      return n
    }
    const body = {
      itemName: form.itemName,
      everyKm: whole('everyKm'),
      everyMonths: whole('everyMonths'),
      baseDate: form.baseDate || null,
      baseOdometer: whole('baseOdometer'),
    }
    setErrors(found)
    setMessage(Object.keys(found).length > 0 ? 'İşaretli alanları düzelt.' : null)
    if (Object.keys(found).length > 0) return
    setSaving(true)
    try {
      await (existing ? api(`/reminders/${existing.id}`, 'PUT', body) : api(`/vehicles/${vehicle.id}/reminders`, 'POST', body))
      toast(existing ? 'Hatırlatma güncellendi' : 'Hatırlatma eklendi')
      navigate('/services')
    } catch (error) {
      if (error instanceof ApiError) setErrors(error.fields)
      setMessage((error as Error).message)
      setSaving(false)
    }
  }

  async function remove() {
    try {
      await api(`/reminders/${existing!.id}`, 'DELETE')
      toast('Hatırlatma silindi')
      navigate('/services')
    } catch (error) {
      setMessage((error as Error).message)
    }
  }

  return (
    <form className="page narrow" onSubmit={submit} noValidate>
      <h1>{existing ? 'Hatırlatmayı düzenle' : 'Yeni hatırlatma'}</h1>
      <Field label="Kalem" list="item-names" autoFocus={!existing} hint="Bakım kaydında aynı kalem girilince hatırlatma kendiliğinden ilerler." {...bind('itemName')} />
      <datalist id="item-names">{itemNames.map((n) => <option key={n} value={n} />)}</datalist>
      <fieldset>
        <legend>Ne sıklıkta <small>İkisini de girersen önce gelen geçerli olur.</small></legend>
        <div className="row">
          <Field label="Her kaç km'de" unit="km" inputMode="numeric" {...bind('everyKm')} />
          <Field label="Her kaç ayda" unit="ay" inputMode="numeric" {...bind('everyMonths')} />
        </div>
      </fieldset>
      <fieldset>
        <legend>Son yapılışı</legend>
        <div className="row">
          <Field label="Tarih" type="date" max={today} {...bind('baseDate')} />
          <Field label="Kilometre" unit="km" inputMode="numeric" {...bind('baseOdometer')} />
        </div>
        <p className="help">
          {fromRecord
            ? <>Hatırlatma son bakım kaydından sayıyor: <strong>{fromRecord}</strong>. Buraya yalnız daha sonra yapılıp kaydı girilmeyen işi yaz.</>
            : "Bu kalemin bakım kaydı varsa boş bırakabilirsin. Hiç yapılmadıysa aracı aldığın tarihi ve km'yi gir."}
        </p>
      </fieldset>
      {message && <p className="notice error" role="alert">{message}</p>}
      <div className="actions">
        <button className="button primary" disabled={saving}>{existing ? 'Değişikliği kaydet' : 'Hatırlatmayı ekle'}</button>
        <Link className="button" to="/services">Vazgeç</Link>
        {existing && <ConfirmButton label="Hatırlatmayı sil" question={`${existing.itemName} hatırlatması silinsin mi?`} onConfirm={remove} />}
      </div>
    </form>
  )
}
