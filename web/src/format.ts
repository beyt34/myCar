const number = (min: number, max = min) => {
  const f = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: min, maximumFractionDigits: max })
  return (n: number) => f.format(n)
}

export const int = number(0)
export const dec1 = number(1)
export const dec2 = number(2)
export const dec3 = number(3)
/** Eksen etiketi: ondalık yalnız gerekince görünür. */
export const axis = number(0, 2)
export const money = (n: number) => `₺${dec2(n)}`
export const money0 = (n: number) => `₺${int(n)}`
export const price = (n: number) => `₺${dec3(n)}`

const date = (options: Intl.DateTimeFormatOptions) => {
  const f = new Intl.DateTimeFormat('tr-TR', options)
  return (d: string | Date) => f.format(typeof d === 'string' ? new Date(d) : d)
}

export const dayMonth = date({ day: 'numeric', month: 'short' })
export const weekday = date({ weekday: 'short' })
export const longDate = date({ day: 'numeric', month: 'long', year: 'numeric' })
export const shortDate = date({ day: '2-digit', month: '2-digit', year: 'numeric' })
export const monthYear = date({ month: 'long', year: 'numeric' })
export const monthShort = date({ month: 'short', year: 'numeric' })

const pad = (n: number) => String(n).padStart(2, '0')
export const isoDay = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
export const isoTime = (d: Date) => `${pad(d.getHours())}:${pad(d.getMinutes())}`

/**
 * "1.000,50", "1000.50" ve "38,7" biçimlerini okur. Virgül yoksa nokta, yalnız üçerli gruplarda ve alan üç
 * ondalık almıyorsa binlik ayracıdır. Sunucudaki FillupCsv.ParseNumber ile aynı kural.
 */
export function parseNumber(text: string, maxDecimals: number): number | null {
  let s = text.replace(/[₺\s]/g, '')
  if (s.includes(',')) {
    s = s.lastIndexOf('.') > s.lastIndexOf(',') ? s.replaceAll(',', '') : s.replaceAll('.', '').replace(',', '.')
  } else if (/^\d{1,3}(\.\d{3})+$/.test(s) && (maxDecimals < 3 || s.split('.').length > 2)) {
    s = s.replaceAll('.', '')
  }
  return /^\d+(\.\d*)?$|^\.\d+$/.test(s) ? Number(s) : null
}

/** Giriş kutusu için: binlik ayraçsız, virgüllü ondalık. */
export const inputNumber = (n: number, decimals: number) => String(Number(n.toFixed(decimals))).replace('.', ',')
