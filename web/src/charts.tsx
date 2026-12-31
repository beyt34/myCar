import { useLayoutEffect, useRef, useState, type KeyboardEvent, type PointerEvent } from 'react'

export interface Point {
  at: Date
  value: number
  label: string
}

interface ChartProps {
  title: string
  kind: 'bar' | 'line'
  points: Point[]
  format: (n: number) => string
  axisFormat: (n: number) => string
}

const HEIGHT = 208
const TOP = 22
const BOTTOM = 24
const RIGHT = 14

function niceTicks(min: number, max: number): number[] {
  const span = max - min || Math.abs(max) || 1
  const raw = span / 4
  const magnitude = 10 ** Math.floor(Math.log10(raw))
  const step = [1, 2, 2.5, 5, 10].map((m) => m * magnitude).find((s) => s >= raw)!
  const start = Math.floor(min / step)
  const end = Math.max(Math.ceil(max / step), start + 1)
  return Array.from({ length: end - start + 1 }, (_, i) => (start + i) * step)
}

const monthName = new Intl.DateTimeFormat('tr-TR', { month: 'short' })
const monthIndex = (d: Date) => d.getFullYear() * 12 + d.getMonth()

/** 18 aydan uzun aralıkta yıl başları, kısa aralıkta sığdığı kadar ay. */
function dateTicks(first: Date, last: Date, width: number): { at: Date; text: string }[] {
  const from = monthIndex(first)
  const count = monthIndex(last) - from + 1
  const months = Array.from({ length: count }, (_, i) => new Date(0, from - 1900 * 12 + i))
  if (count > 18) return months.filter((m) => m.getMonth() === 0).map((at) => ({ at, text: String(at.getFullYear()) }))
  const stride = Math.max(1, Math.ceil((count * 44) / width))
  return months.filter((_, i) => i % stride === 0).map((at) => ({ at, text: monthName.format(at) }))
}

export function Chart({ title, kind, points, format, axisFormat }: ChartProps) {
  const box = useRef<HTMLDivElement>(null)
  const [width, setWidth] = useState(0)
  const [active, setActive] = useState<number | null>(null)

  useLayoutEffect(() => {
    setWidth(box.current!.clientWidth)
    const observer = new ResizeObserver(([entry]) => setWidth(entry.contentRect.width))
    observer.observe(box.current!)
    return () => observer.disconnect()
  }, [])

  const enough = points.length >= 2
  return (
    <figure className="chart">
      <figcaption>{title}</figcaption>
      <div ref={box} className="plot">
        {!enough && <p className="muted">Grafik için en az iki değer gerekir.</p>}
        {enough && width > 0 && (
          <Plot {...{ title, kind, points, format, axisFormat, width }} active={active !== null && active < points.length ? active : null} setActive={setActive} />
        )}
      </div>
    </figure>
  )
}

function Plot({ title, kind, points, format, axisFormat, width, active, setActive }: ChartProps & { width: number; active: number | null; setActive: (i: number | null) => void }) {
  const values = points.map((p) => p.value)
  const ticks = niceTicks(kind === 'bar' ? 0 : Math.min(...values), Math.max(...values))
  const left = 10 + Math.max(...ticks.map((t) => axisFormat(t).length)) * 7
  const plotWidth = width - left - RIGHT
  const base = HEIGHT - BOTTOM
  const [low, high] = [ticks[0], ticks[ticks.length - 1]]
  const y = (v: number) => base - ((v - low) / (high - low)) * (base - TOP)

  const first = points[0].at
  const last = points[points.length - 1].at
  const firstMonth = monthIndex(first)
  const band = plotWidth / (monthIndex(last) - firstMonth + 1)
  const x = kind === 'bar'
    ? (d: Date) => left + (monthIndex(d) - firstMonth + 0.5) * band
    : (d: Date) => left + ((d.getTime() - first.getTime()) / (last.getTime() - first.getTime() || 1)) * plotWidth

  const barWidth = Math.min(24, Math.max(2, band - 2))
  const labelled = kind === 'bar' ? values.indexOf(Math.max(...values)) : points.length - 1
  const shown = active ?? labelled

  function track(e: PointerEvent<SVGSVGElement>) {
    const px = e.clientX - e.currentTarget.getBoundingClientRect().left
    let nearest = 0
    points.forEach((p, i) => {
      if (Math.abs(x(p.at) - px) < Math.abs(x(points[nearest].at) - px)) nearest = i
    })
    setActive(nearest)
  }

  function step(e: KeyboardEvent) {
    const delta = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0
    if (!delta) return
    e.preventDefault()
    setActive(Math.min(points.length - 1, Math.max(0, (active ?? points.length - 1) + delta)))
  }

  const labelX = Math.min(width - RIGHT, Math.max(left, x(points[labelled].at)))
  // Etiket, altından geçen çizgiye değmesin diye o aralığın en üst noktasının üstünde durur.
  const labelY = Math.min(...points.filter((p, i) => i === labelled || (kind === 'line' && Math.abs(x(p.at) - labelX) < 64)).map((p) => y(p.value))) - 9
  return (
    <>
      <svg
        width={width} height={HEIGHT} role="img" tabIndex={0}
        aria-label={`${title}. ${points.length} değer, en düşük ${format(Math.min(...values))}, en yüksek ${format(Math.max(...values))}. Değerler aylık tabloda.`}
        onPointerMove={track} onPointerDown={track} onPointerLeave={() => setActive(null)}
        onKeyDown={step} onBlur={() => setActive(null)}
      >
        {ticks.map((t) => (
          <g key={t}>
            <line x1={left} x2={width - RIGHT} y1={y(t)} y2={y(t)} className={t === ticks[0] ? 'baseline' : 'grid'} />
            <text x={left - 6} y={y(t) + 4} textAnchor="end">{axisFormat(t)}</text>
          </g>
        ))}
        {dateTicks(first, last, plotWidth).map(({ at, text }) => {
          const tx = kind === 'line' && at < first ? left : x(at)
          return <text key={+at} x={tx} y={HEIGHT - 6} textAnchor="middle">{text}</text>
        })}
        {active !== null && kind === 'line' && <line x1={x(points[active].at)} x2={x(points[active].at)} y1={TOP} y2={base} className="crosshair" />}
        {kind === 'bar'
          ? points.map((p, i) => {
              if (p.value === 0) return null
              const [bx, by, r] = [x(p.at) - barWidth / 2, y(p.value), Math.min(4, barWidth / 2, base - y(p.value))]
              return (
                <path
                  key={+p.at} className={active === i ? 'mark lifted' : 'mark'}
                  d={`M${bx},${base}V${by + r}q0,${-r} ${r},${-r}h${barWidth - 2 * r}q${r},0 ${r},${r}V${base}Z`}
                />
              )
            })
          : <polyline className="line" points={points.map((p) => `${x(p.at)},${y(p.value)}`).join(' ')} />}
        {kind === 'line' && <circle className="dot" cx={x(points[shown].at)} cy={y(points[shown].value)} r={5} />}
        {active === null && (
          <text
            className="value" x={labelX} y={labelY}
            textAnchor={labelX > width - 60 ? 'end' : labelX < left + 40 ? 'start' : 'middle'}
          >
            {format(points[labelled].value)}
          </text>
        )}
      </svg>
      {active !== null && (
        <div className="tooltip" style={{ left: Math.min(width - 70, Math.max(70, x(points[active].at))) }}>
          <strong>{format(points[active].value)}</strong>
          {points[active].label}
        </div>
      )}
    </>
  )
}
