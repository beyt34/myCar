import { createContext, use, useCallback, useEffect, useId, useRef, useState, type InputHTMLAttributes, type ReactNode } from 'react'

interface FieldProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string
  error?: string
  hint?: ReactNode
  unit?: string
}

export function Field({ label, error, hint, unit, className = '', ...input }: FieldProps) {
  const id = useId()
  return (
    <div className={`field ${className}`}>
      <label htmlFor={id}>{label}</label>
      <div className={`control ${error ? 'invalid' : ''}`}>
        <input id={id} aria-invalid={!!error} aria-describedby={error || hint ? `${id}-help` : undefined} autoComplete="off" {...input} />
        {unit && <span className="unit">{unit}</span>}
      </div>
      {(error || hint) && (
        <p id={`${id}-help`} className={error ? 'help error' : 'help'}>{error ?? hint}</p>
      )}
    </div>
  )
}

export function Switch({ label, hint, checked, onChange }: { label: string; hint: string; checked: boolean; onChange: (v: boolean) => void }) {
  return (
    <label className="switch">
      <span>
        {label}
        <small>{hint}</small>
      </span>
      <input type="checkbox" role="switch" checked={checked} onChange={(e) => onChange(e.target.checked)} />
    </label>
  )
}

export function ConfirmButton({ label, question, onConfirm }: { label: string; question: string; onConfirm: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)
  return (
    <>
      <button type="button" className="button danger" onClick={() => dialog.current?.showModal()}>{label}</button>
      <dialog ref={dialog} aria-label={question}>
        <p>{question}</p>
        <div className="actions">
          <button type="button" className="button" onClick={() => dialog.current?.close()}>Vazgeç</button>
          <button type="button" className="button danger solid" onClick={() => { dialog.current?.close(); onConfirm() }}>{label}</button>
        </div>
      </dialog>
    </>
  )
}

const ToastContext = createContext<(message: string) => void>(() => {})

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toast, setToast] = useState<{ message: string } | null>(null)
  const show = useCallback((message: string) => setToast({ message }), [])
  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast(null), 3500)
    return () => clearTimeout(timer)
  }, [toast])
  return (
    <ToastContext value={show}>
      {children}
      <div className="toast" role="status">{toast && <span>{toast.message}</span>}</div>
    </ToastContext>
  )
}

// eslint-disable-next-line react/only-export-components
export const useToast = () => use(ToastContext)
