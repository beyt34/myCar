import { useState, type ChangeEvent } from 'react'
import { api, useLoad, type ImportResult, type Vehicle } from '../api'
import { dec3, int, isoTime, longDate, price, shortDate, money } from '../format'
import { useToast } from '../ui'

/** Excel, CSV'yi Türkçe Windows kodlamasıyla kaydedebilir. */
function decode(buffer: ArrayBuffer): string {
  try {
    return new TextDecoder('utf-8', { fatal: true }).decode(buffer)
  } catch {
    return new TextDecoder('windows-1254').decode(buffer)
  }
}

export function DataPage({ vehicle }: { vehicle: Vehicle }) {
  const latest = useLoad<{ date: string | null }>('/backup/latest').data
  return (
    <div className="page narrow">
      <h1>Veri</h1>
      <section className="block">
        <h2>Dışa aktar</h2>
        <p>{vehicle.name} aracının bütün dolumları, Excel'de açılan CSV dosyası olarak iner. Bakım kayıtları ve hatırlatmalar yalnız yedekte bulunur.</p>
        <a className="button" href={`/api/vehicles/${vehicle.id}/export.csv`} download>CSV indir</a>
      </section>
      <ImportSection vehicle={vehicle} />
      <section className="block">
        <h2>Yedek</h2>
        <p>Bütün araçların yakıt ve bakım kayıtları her gün saat 20.00'de ve uygulama güncellenmeden önce kendiliğinden yedeklenir. Son 30 günün yedekleri saklanır.</p>
        {latest && <p>Son yedek: <strong>{latest.date ? `${longDate(latest.date)}, ${isoTime(new Date(latest.date))}` : 'henüz alınmadı'}</strong></p>}
        <a className="button" href="/api/backup" download>Yedeği indir</a>
      </section>
    </div>
  )
}

function ImportSection({ vehicle }: { vehicle: Vehicle }) {
  const toast = useToast()
  const [file, setFile] = useState<{ name: string; csv: string } | null>(null)
  const [result, setResult] = useState<ImportResult | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function send(csv: string, commit: boolean) {
    setBusy(true)
    setError(null)
    try {
      const response = await api<ImportResult>(`/vehicles/${vehicle.id}/import`, 'POST', { csv, commit })
      setResult(response)
      if (response.committed) toast(`${response.newCount} dolum aktarıldı`)
    } catch (e) {
      setError((e as Error).message)
    } finally {
      setBusy(false)
    }
  }

  async function pick(e: ChangeEvent<HTMLInputElement>) {
    const picked = e.target.files?.[0]
    // Aynı dosya düzeltilip yeniden seçilebilsin.
    e.target.value = ''
    if (!picked) return
    const csv = decode(await picked.arrayBuffer())
    setFile({ name: picked.name, csv })
    setResult(null)
    await send(csv, false)
  }

  return (
    <section className="block">
      <h2>İçe aktar</h2>
      <p>
        Dosyanın ilk satırında sütun adları olmalı: Tarih, Km, Litre ve Tutar. Saat, Yakıt, Fiyat/L, Tam Depo, Önceki Dolum Eksik, İstasyon ve Not isteğe bağlı.
        Tam Depo sütunu yoksa bütün dolumlar tam depo sayılır. Kayıtlar yazılmadan önce sonucu görürsün.
      </p>
      <label className="button file">
        CSV dosyası seç
        <input type="file" accept=".csv,text/csv,text/plain" onChange={pick} disabled={busy} />
      </label>
      {error && <p className="notice error" role="alert">{error}</p>}
      {file && result && <Preview fileName={file.name} result={result} busy={busy} vehicle={vehicle} onCommit={() => send(file.csv, true)} />}
    </section>
  )
}

function Preview({ fileName, result, busy, vehicle, onCommit }: { fileName: string; result: ImportResult; busy: boolean; vehicle: Vehicle; onCommit: () => void }) {
  const problems = result.rows.filter((r) => r.status === 'error')
  const after = result.after
  const totals: [string, string][] = after
    ? [
        ['Kayıt', int(after.count)],
        ['Tam depo dolum', int(after.fullCount)],
        ['İlk ve son dolum', after.firstDate && after.lastDate ? `${shortDate(after.firstDate)} – ${shortDate(after.lastDate)}` : '–'],
        ['Tutar', money(after.totalCost)],
        ['Hacim', `${dec3(after.liters)} L`],
        ['Mesafe', `${int(after.km)} km`],
        ['Litre fiyatı, en düşük ve en yüksek', after.minPrice !== null && after.maxPrice !== null ? `${price(after.minPrice)} – ${price(after.maxPrice)}` : '–'],
        ['Ortalama tüketim', after.consumption !== null ? `${dec3(after.consumption)} L/100 km` : '–'],
        ['Tüketim, en düşük ve en yüksek', after.minConsumption !== null && after.maxConsumption !== null ? `${dec3(after.minConsumption)} – ${dec3(after.maxConsumption)}` : '–'],
      ]
    : []

  return (
    <div className="preview" aria-live="polite">
      <h3>{fileName}</h3>
      <p>
        {result.committed
          ? `${int(result.newCount)} dolum ${vehicle.name} aracına aktarıldı.`
          : [
              `${int(result.newCount)} yeni dolum`,
              result.duplicateCount > 0 && `${int(result.duplicateCount)} zaten kayıtlı`,
              result.errorCount > 0 && `${int(result.errorCount)} hatalı satır`,
            ].filter(Boolean).join(', ') + '.'}
      </p>
      {problems.length > 0 && (
        <>
          <p className="notice error">Hatalı satır varken hiçbir kayıt aktarılmaz. Satırları düzeltip dosyayı yeniden seç.</p>
          <ul className="problems">
            {problems.map((r) => <li key={r.line}><strong>Satır {r.line}:</strong> {r.message}</li>)}
          </ul>
        </>
      )}
      {after && (
        <table>
          <caption>{result.committed ? 'Aracın toplamları' : 'Aktarımdan sonra aracın toplamları'}</caption>
          <tbody>
            {totals.map(([label, value]) => <tr key={label}><th scope="row">{label}</th><td>{value}</td></tr>)}
          </tbody>
        </table>
      )}
      {!result.committed && result.errorCount === 0 && result.newCount > 0 && (
        <button type="button" className="button primary" disabled={busy} onClick={onCommit}>{int(result.newCount)} dolumu aktar</button>
      )}
    </div>
  )
}
