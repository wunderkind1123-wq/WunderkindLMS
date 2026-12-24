import { useMemo, useRef, useState } from 'react'
import { Check, Search, X } from 'lucide-react'
import type { Teacher } from '@/types'
import { cn } from '@/lib/utils'

/** Qidiruv uchun: kichik harf, apostrof turlari bir xil (o' / o‘ / oʻ / o`). */
const norm = (s: string) => s.toLowerCase().replace(/[‘’ʻʼ`´]/g, "'").trim()

const MAX_SHOWN = 8

interface Props {
  teachers: Teacher[]
  value: string
  onChange: (teacherId: string) => void
  label?: string
  required?: boolean
  placeholder?: string
}

/**
 * O'qituvchini yozib topish (mijoz, 2026-12-24: «yusu.. deb yozilganda mavjud variantlar chiqib tursin»).
 * Bitta maydon: yozish bilan mos ismlar pastda chiqadi (ismning istalgan qismi bo'yicha), bosib yoki
 * ↑/↓ + Enter bilan tanlanadi. Tanlangach maydonda to'liq ism turadi; × — tozalash.
 */
export function TeacherPicker({ teachers, value, onChange, label, required, placeholder }: Props) {
  const selected = teachers.find((t) => t.id === value) ?? null
  const [query, setQuery] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)
  const inputRef = useRef<HTMLInputElement>(null)

  const sorted = useMemo(() => teachers.slice().sort((a, b) => a.fullName.localeCompare(b.fullName)), [teachers])

  const matches = useMemo(() => {
    const q = norm(query)
    if (!q) return sorted
    const words = q.split(/\s+/)
    // Har bir so'z ismning qaysidir qismida bo'lsin; ism boshidan mos kelganlar oldinda.
    return sorted
      .filter((t) => {
        const name = norm(t.fullName)
        return words.every((w) => name.includes(w))
      })
      .sort((a, b) => Number(!norm(a.fullName).startsWith(q)) - Number(!norm(b.fullName).startsWith(q)))
  }, [sorted, query])

  const shown = matches.slice(0, MAX_SHOWN)

  const pick = (t: Teacher) => {
    onChange(t.id)
    setQuery('')
    setOpen(false)
    inputRef.current?.blur()
  }

  const clear = () => {
    onChange('')
    setQuery('')
    setOpen(true)
    inputRef.current?.focus()
  }

  // Tanlangan va yozilmayapti — maydonda to'liq ism.
  const text = open || !selected ? query : selected.fullName

  return (
    <div className="relative">
      {label && (
        <span className="mb-1 block text-sm font-medium text-slate-600">
          {label}
          {required && <span className="text-red-500"> *</span>}
        </span>
      )}
      <div className="relative">
        <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
        <input
          ref={inputRef}
          value={text}
          placeholder={placeholder ?? "Ismini yozing…"}
          onFocus={() => {
            setOpen(true)
            setActive(0)
          }}
          onBlur={() => setTimeout(() => setOpen(false), 150)}
          onChange={(e) => {
            setQuery(e.target.value)
            setOpen(true)
            setActive(0)
            if (value) onChange('')
          }}
          onKeyDown={(e) => {
            if (e.key === 'ArrowDown') {
              e.preventDefault()
              setOpen(true)
              setActive((i) => Math.min(i + 1, shown.length - 1))
            } else if (e.key === 'ArrowUp') {
              e.preventDefault()
              setActive((i) => Math.max(i - 1, 0))
            } else if (e.key === 'Enter' && open && shown[active]) {
              e.preventDefault()
              pick(shown[active])
            } else if (e.key === 'Escape' && open) {
              e.stopPropagation()
              setOpen(false)
            }
          }}
          role="combobox"
          aria-expanded={open}
          aria-label={label ?? "O'qituvchi"}
          className={cn(
            'w-full rounded-lg border px-3 py-2 pl-9 pr-9 text-sm text-slate-800 outline-none transition-colors focus:border-brand-400 focus:ring-2 focus:ring-brand-100',
            selected && !open ? 'border-brand-200 bg-brand-50/40 font-medium' : 'border-slate-200',
          )}
        />
        {(selected || query) && (
          <button
            type="button"
            onMouseDown={(e) => e.preventDefault()}
            onClick={clear}
            aria-label="Tozalash"
            className="absolute right-2 top-1/2 -translate-y-1/2 rounded-md p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-600"
          >
            <X className="h-4 w-4" />
          </button>
        )}
      </div>

      {open && (
        <ul
          role="listbox"
          className="absolute z-20 mt-1 max-h-72 w-full overflow-y-auto rounded-lg border border-slate-200 bg-white py-1 shadow-lg"
        >
          {shown.length === 0 ? (
            <li className="px-3 py-2 text-sm text-slate-400">Bunday o'qituvchi topilmadi</li>
          ) : (
            shown.map((t, i) => (
              <li key={t.id} role="option" aria-selected={t.id === value}>
                <button
                  type="button"
                  onMouseDown={(e) => e.preventDefault()}
                  onMouseEnter={() => setActive(i)}
                  onClick={() => pick(t)}
                  className={cn(
                    'flex w-full items-center justify-between gap-2 px-3 py-2 text-left text-sm',
                    i === active ? 'bg-brand-50 text-brand-700' : 'text-slate-700',
                  )}
                >
                  <span className="truncate">{t.fullName}</span>
                  {t.id === value && <Check className="h-4 w-4 shrink-0" />}
                </button>
              </li>
            ))
          )}
          {matches.length > MAX_SHOWN && (
            <li className="px-3 py-1.5 text-xs text-slate-400">
              Yana {matches.length - MAX_SHOWN} ta — aniqroq yozing
            </li>
          )}
        </ul>
      )}
    </div>
  )
}
