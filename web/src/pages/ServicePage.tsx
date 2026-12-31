import { useRef, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { api, ApiError, useLoad, type Service, type ServiceHistory, type Vehicle } from '../api'
import { inputNumber, int, isoDay, longDate, parseNumber, money } from '../format'
import { ConfirmButton, Field, useToast } from '../ui'

export function ServicePage({ vehicle }: { vehicle: Vehicle }) {
  const { id } = useParams()
  const { data, error } = useLoad<ServiceHistory>(`/vehicles/${vehicle.id}/services`)
  if (error) return <p className="page notice error" role="alert">{error}</p>
  if (!data) return null

  const existing = id ? data.items.find((s) => s.id === Number(id)) : undefined
  if (id && !existing)
    return (
      <div className="page empty">
        <h1>Bu bakım {vehicle.name} kayıtlarında yok</h1>
        <p>Silinmiş ya da başka bir araca ait olabilir.</p>
        <Link className="button" to="/services">Bakıma dön</Link>
      </div>
    )
  return <ServiceForm key={existing?.id ?? 'new'} vehicle={vehicle} existing={existing} history={data} />
}

interface Line {
  key: number
  name: string
  cost: string
}

function ServiceForm({ vehicle, existing, history }: { vehicle: Vehicle; existing?: Service; history: ServiceHistory }) {
  const navigate = useNavigate()
  const toast = useToast()
  const [today] = useState(() => isoDay(new Date()))
  const [form, setForm] = useState({
    day: existing?.date.slice(0, 10) ?? today,
    odometer: existing ? String(existing.odometer) : '',
    place: existing?.place ?? '',
    note: existing?.note ?? '',
  })
  const [lines, setLines] = useState<Line[]>(
    () => existing?.items.map((i, key) => ({ key, name: i.name, cost: inputNumber(i.cost, 2) })) ?? [{ key: 0, name: '', cost: '' }],
  )
  // Çıkarılan satırın numarası yeniden kullanılmaz; hatası yeni satıra geçmez.
  const nextKey = useRef(lines.length)
  const [added, setAdded] = useState<number | null>(null)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [message, setMessage] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }))
  const setLine = (key: number, patch: Partial<Line>) => setLines((old) => old.map((l) => (l.key === key ? { ...l, ...patch } : l)))
  const total = lines.reduce((sum, l) => sum + (parseNumber(l.cost, 2) ?? 0), 0)
  const places = [...new Set(history.items.map((s) => s.place).filter((p) => p !== null))]

  function addLine() {
    const key = nextKey.current++
    setLines([...lines, { key, name: '', cost: '' }])
    setAdded(key)
  }

  async function submit(e: FormEvent) {
    e.preventDefault()
    const odometer = parseNumber(form.odometer, 0)
    const filled = lines.filter((l) => l.name.trim() || l.cost.trim())
    const found: Record<string, string> = {}
    if (!form.day) found.date = 'Tarih gir.'
    if (!odometer) found.odometer = 'Kilometreyi gir.'
    else if (!Number.isInteger(odometer)) found.odometer = 'Kilometreyi ondalıksız gir.'
    if (filled.length === 0) found.items = 'En az bir kalem ekle.'
    for (const l of filled) {
      if (!l.name.trim()) found[`name${l.key}`] = 'Kalemin adını gir.'
      if (l.cost.trim() && parseNumber(l.cost, 2) === null) found[`cost${l.key}`] = 'Sayı olarak gir.'
    }
    setErrors(found)
    setMessage(Object.keys(found).length > 0 ? 'İşaretli alanları düzelt.' : null)
    if (Object.keys(found).length > 0) return

    const body = {
      date: form.day,
      odometer,
      place: form.place,
      note: form.note,
      items: filled.map((l) => ({ name: l.name, cost: parseNumber(l.cost, 2) ?? 0 })),
    }
    setSaving(true)
    try {
      await (existing ? api(`/services/${existing.id}`, 'PUT', body) : api(`/vehicles/${vehicle.id}/services`, 'POST', body))
      toast(existing ? 'Bakım güncellendi' : 'Bakım kaydedildi')
      navigate('/services')
    } catch (error) {
      if (error instanceof ApiError) setErrors(error.fields)
      setMessage((error as Error).message)
      setSaving(false)
    }
  }

  async function remove() {
    try {
      await api(`/services/${existing!.id}`, 'DELETE')
      toast('Bakım silindi')
      navigate('/services')
    } catch (error) {
      setMessage((error as Error).message)
    }
  }

  return (
    <form className="page narrow" onSubmit={submit} noValidate>
      <h1>{existing ? 'Bakımı düzenle' : 'Yeni bakım'}</h1>
      <div className="row">
        <Field label="Tarih" type="date" max={today} value={form.day} onChange={(e) => set({ day: e.target.value })} error={errors.date} />
        <Field
          label="Kilometre sayacı" unit="km" inputMode="numeric" value={form.odometer}
          onChange={(e) => set({ odometer: e.target.value })}
          error={errors.odometer}
          hint={!existing && history.current ? `Son kayıt ${int(history.current.odometer)} km, ${longDate(history.current.date)}` : undefined}
        />
      </div>
      <fieldset>
        <legend>Yapılan işler</legend>
        <div className="lines">
          <div className="line head" aria-hidden="true"><span>Kalem</span><span>Tutar</span></div>
          {lines.map((l, i) => (
            <div className="line" key={l.key}>
              <Field
                label={`${i + 1}. kalem`} list="item-names" autoFocus={l.key === added} value={l.name}
                onChange={(e) => setLine(l.key, { name: e.target.value })} error={errors[`name${l.key}`]}
              />
              <Field
                label={`${i + 1}. kalemin tutarı`} unit="₺" inputMode="decimal" value={l.cost}
                onChange={(e) => setLine(l.key, { cost: e.target.value })} error={errors[`cost${l.key}`]}
              />
              {lines.length > 1 && (
                <button type="button" className="button remove" aria-label={`${i + 1}. kalemi çıkar`} onClick={() => setLines(lines.filter((x) => x !== l))}>×</button>
              )}
            </div>
          ))}
          <datalist id="item-names">{history.itemNames.map((n) => <option key={n} value={n} />)}</datalist>
        </div>
        {errors.items && <p className="help error" role="alert">{errors.items}</p>}
        <div className="heading">
          <button type="button" className="button" onClick={addLine}>Kalem ekle</button>
          <p>Toplam <strong>{money(total)}</strong></p>
        </div>
        <p className="help">Kalemlerin tutarını ayrı bilmiyorsan toplamı birine yaz, diğerlerini boş bırak.</p>
      </fieldset>
      <Field label="Servis yeri" list="places" value={form.place} onChange={(e) => set({ place: e.target.value })} />
      <datalist id="places">{places.map((p) => <option key={p} value={p} />)}</datalist>
      <Field label="Not" value={form.note} onChange={(e) => set({ note: e.target.value })} />
      {message && <p className="notice error" role="alert">{message}</p>}
      <div className="actions">
        <button className="button primary" disabled={saving}>{existing ? 'Değişikliği kaydet' : 'Bakımı kaydet'}</button>
        <Link className="button" to="/services">Vazgeç</Link>
        {existing && <ConfirmButton label="Bakımı sil" question="Bu bakım kaydı silinsin mi? Geri alınamaz." onConfirm={remove} />}
      </div>
    </form>
  )
}
