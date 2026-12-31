import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { api, ApiError, type Vehicle } from '../api'
import { inputNumber, parseNumber } from '../format'
import { ConfirmButton, Field, Switch, useToast } from '../ui'
import { useVehicle } from '../vehicle'

export function VehiclesPage() {
  const { vehicles } = useVehicle()
  return (
    <div className="page narrow">
      <div className="heading">
        <h1>Araçlar</h1>
        <Link className="button" to="/vehicles/new">Araç ekle</Link>
      </div>
      <ul className="list">
        {vehicles.map((v) => (
          <li key={v.id}>
            <Link to={`/vehicles/${v.id}`}>
              <span>
                {v.name}
                <small>{[v.make, v.model, v.year, v.plate].filter(Boolean).join(' · ')}</small>
              </span>
              {!v.isActive && <em>Pasif</em>}
            </Link>
          </li>
        ))}
      </ul>
    </div>
  )
}

export function VehiclePage() {
  return <VehicleForm key={useParams().id} />
}

export function VehicleForm() {
  const { id } = useParams()
  const { vehicles, select, reload } = useVehicle()
  const navigate = useNavigate()
  const toast = useToast()
  const existing = vehicles.find((v) => v.id === Number(id))
  const [form, setForm] = useState({
    name: existing?.name ?? '',
    make: existing?.make ?? '',
    model: existing?.model ?? '',
    year: existing?.year ? String(existing.year) : '',
    plate: existing?.plate ?? '',
    tankCapacity: existing?.tankCapacity ? inputNumber(existing.tankCapacity, 3) : '',
    fuelType: existing?.fuelType ?? 'Benzin',
    isActive: existing?.isActive ?? true,
  })
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [message, setMessage] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  const bind = (key: Exclude<keyof typeof form, 'isActive'>) => ({
    value: form[key],
    error: errors[key],
    onChange: (e: { target: { value: string } }) => setForm((f) => ({ ...f, [key]: e.target.value })),
  })

  async function submit(e: FormEvent) {
    e.preventDefault()
    const year = form.year.trim() ? parseNumber(form.year, 0) : null
    const tankCapacity = form.tankCapacity.trim() ? parseNumber(form.tankCapacity, 3) : null
    const found: Record<string, string> = {}
    if (form.year.trim() && !Number.isInteger(year)) found.year = 'Yılı sayı olarak gir.'
    if (form.tankCapacity.trim() && tankCapacity === null) found.tankCapacity = 'Kapasiteyi sayı olarak gir.'
    setErrors(found)
    setMessage(Object.keys(found).length > 0 ? 'İşaretli alanları düzelt.' : null)
    if (Object.keys(found).length > 0) return
    setSaving(true)
    try {
      const body = { ...form, year, tankCapacity }
      const saved = await (existing ? api<Vehicle>(`/vehicles/${existing.id}`, 'PUT', body) : api<Vehicle>('/vehicles', 'POST', body))
      if (!existing) select(saved.id)
      reload()
      toast(existing ? 'Araç güncellendi' : 'Araç eklendi')
      navigate(existing ? '/vehicles' : '/')
    } catch (error) {
      if (error instanceof ApiError) setErrors(error.fields)
      setMessage((error as Error).message)
      setSaving(false)
    }
  }

  async function remove() {
    try {
      await api(`/vehicles/${existing!.id}`, 'DELETE')
      reload()
      toast('Araç silindi')
      navigate('/vehicles')
    } catch (error) {
      setMessage((error as Error).message)
    }
  }

  return (
    <form className="page narrow" onSubmit={submit} noValidate>
      <h1>{existing ? existing.name : vehicles.length === 0 ? 'İlk aracını ekle' : 'Yeni araç'}</h1>
      <Field label="Araç adı" autoFocus={!existing} {...bind('name')} />
      <div className="row">
        <Field label="Marka" {...bind('make')} />
        <Field label="Model" {...bind('model')} />
      </div>
      <div className="row">
        <Field label="Yıl" inputMode="numeric" {...bind('year')} />
        <Field label="Plaka" {...bind('plate')} />
      </div>
      <div className="row">
        <Field label="Yakıt türü" {...bind('fuelType')} />
        <Field label="Depo kapasitesi" unit="L" inputMode="decimal" {...bind('tankCapacity')} />
      </div>
      <Switch
        label="Kullanımda"
        hint="Kapalıysa araç pasif olur: yeni kayıt eklenmez, geçmişi ve raporları görünür."
        checked={form.isActive}
        onChange={(isActive) => setForm((f) => ({ ...f, isActive }))}
      />
      {message && <p className="notice error" role="alert">{message}</p>}
      <div className="actions">
        <button className="button primary" disabled={saving}>{existing ? 'Değişikliği kaydet' : 'Aracı ekle'}</button>
        {vehicles.length > 0 && <Link className="button" to="/vehicles">Vazgeç</Link>}
        {existing && <ConfirmButton label="Aracı sil" question={`${existing.name} silinsin mi? Yalnız yakıt ve bakım kaydı olmayan araç silinebilir.`} onConfirm={remove} />}
      </div>
    </form>
  )
}
