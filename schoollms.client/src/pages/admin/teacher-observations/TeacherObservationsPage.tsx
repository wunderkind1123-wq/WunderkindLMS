import { useCallback, useEffect, useMemo, useState } from 'react'
import { Eye, Plus, X } from 'lucide-react'
import type { Teacher } from '@/types'
import {
  getObservationCategories,
  getObservations,
  type ObservationCategory,
  type ObservationKind,
  type ObservationList as ObservationListData,
  type TeacherObservation,
} from '@/api/services/teacherObservations'
import { getTeachers } from '@/api/services/teachers'
import { apiError } from '@/api/services/blocks'
import { useAuth } from '@/context/auth-context'
import { Button } from '@/components/ui/Button'
import { Select } from '@/components/ui/Input'
import { DatePicker } from '@/components/ui/DatePicker'
import { Loader } from '@/components/ui/Loader'
import { cn, formatDate } from '@/lib/utils'
import { ObservationFormModal } from './ObservationFormModal'
import { KIND_GROUPS, canWriteObservations, isoDay as iso, todayIso } from './shared'
import { ObservationList } from './ObservationList'
import { TeacherPicker } from './TeacherPicker'

const BOX = 'rounded-2xl border border-slate-200/80 bg-white shadow-sm'


type Preset = 'today' | 'week' | 'month' | 'lastMonth' | 'custom'

function presetRange(p: Preset): { from: string; to: string } | null {
  const now = new Date()
  if (p === 'today') return { from: todayIso(), to: todayIso() }
  if (p === 'week') {
    const d = new Date(now)
    d.setDate(d.getDate() - ((d.getDay() + 6) % 7)) // dushanbadan
    return { from: iso(d), to: todayIso() }
  }
  if (p === 'month') return { from: iso(new Date(now.getFullYear(), now.getMonth(), 1)), to: todayIso() }
  if (p === 'lastMonth')
    return {
      from: iso(new Date(now.getFullYear(), now.getMonth() - 1, 1)),
      to: iso(new Date(now.getFullYear(), now.getMonth(), 0)),
    }
  return null
}

const PRESETS: { key: Preset; label: string }[] = [
  { key: 'today', label: 'Bugun' },
  { key: 'week', label: 'Shu hafta' },
  { key: 'month', label: 'Shu oy' },
  { key: 'lastMonth', label: "O'tgan oy" },
  { key: 'custom', label: 'Davr' },
]

/**
 * Boshqaruv → Rahbariyat kuzatuvi (mijoz, 2026-12-24). Rahbariyat kamerani o'z qurilmasida
 * ko'rib, natijani shu yerga yozadi. O'qituvchiga ko'rinmaydi (docs/modules/teacher-observations.md).
 */
export function TeacherObservationsPage() {
  const { user } = useAuth()
  const canWrite = canWriteObservations(user)

  const [categories, setCategories] = useState<ObservationCategory[]>([])
  const [teachers, setTeachers] = useState<Teacher[]>([])
  const [preset, setPreset] = useState<Preset>('month')
  const [from, setFrom] = useState(presetRange('month')!.from)
  const [to, setTo] = useState(presetRange('month')!.to)
  const [teacherId, setTeacherId] = useState('')
  const [kind, setKind] = useState<ObservationKind | ''>('')
  const [category, setCategory] = useState('')
  const [data, setData] = useState<ObservationListData | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<TeacherObservation | null>(null)

  useEffect(() => {
    getObservationCategories().then(setCategories).catch(() => setCategories([]))
    getTeachers().then(setTeachers).catch(() => setTeachers([]))
  }, [])

  const load = useCallback(() => {
    setLoading(true)
    setError(null)
    getObservations({ from, to, teacherId, kind, category })
      .then(setData)
      .catch((e: unknown) => setError(apiError(e, "Ma'lumotni yuklab bo'lmadi")))
      .finally(() => setLoading(false))
  }, [from, to, teacherId, kind, category])

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- filtr o'zgardi: qayta yuklaymiz (maqsadli)
    load()
  }, [load])

  const choosePreset = (p: Preset) => {
    setPreset(p)
    const r = presetRange(p)
    if (r) {
      setFrom(r.from)
      setTo(r.to)
    }
  }

  const teacherName = useMemo(
    () => teachers.find((t) => t.id === teacherId)?.fullName ?? data?.teachers.find((t) => t.teacherId === teacherId)?.teacherName,
    [teachers, teacherId, data],
  )

  const totals = useMemo(() => {
    const s = data?.teachers ?? []
    return {
      total: data?.total ?? 0,
      negative: s.reduce((a, t) => a + t.negative, 0),
      positive: s.reduce((a, t) => a + t.positive, 0),
      teachers: s.length,
    }
  }, [data])

  const categoriesOfKind = kind ? categories.filter((c) => c.kind === kind) : categories

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-xl font-semibold text-slate-800">Rahbariyat kuzatuvi</h1>
          <p className="mt-0.5 flex items-center gap-1.5 text-sm text-slate-500">
            <Eye className="h-4 w-4" /> Kamera orqali kuzatuv natijalari — o'qituvchilarga ko'rinmaydi
          </p>
        </div>
        {canWrite && (
          <Button
            onClick={() => {
              setEditing(null)
              setFormOpen(true)
            }}
            className="flex items-center gap-1.5"
          >
            <Plus className="h-4 w-4" /> Kuzatuv yozish
          </Button>
        )}
      </div>

      <div className={cn(BOX, 'space-y-3 p-4')}>
        <div className="flex flex-wrap gap-1 rounded-lg bg-slate-100 p-1">
          {PRESETS.map((p) => (
            <button
              key={p.key}
              type="button"
              onClick={() => choosePreset(p.key)}
              className={cn(
                'rounded-md px-3 py-1.5 text-sm font-medium transition-colors',
                preset === p.key ? 'bg-white text-brand-700 shadow-sm' : 'text-slate-500 hover:text-slate-700',
              )}
            >
              {p.label}
            </button>
          ))}
        </div>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
          {preset === 'custom' && (
            <>
              <DatePicker label="Dan" value={from} onChange={setFrom} max={to || undefined} clearable />
              <DatePicker label="Gacha" value={to} onChange={setTo} min={from || undefined} clearable />
            </>
          )}
          <TeacherPicker label="O'qituvchi" teachers={teachers} value={teacherId} onChange={setTeacherId} placeholder="Hammasi — ismini yozing…" />
          <Select
            label="Turi"
            value={kind}
            onChange={(e) => {
              setKind(e.target.value as ObservationKind | '')
              setCategory('')
            }}
          >
            <option value="">Hammasi</option>
            {KIND_GROUPS.map((g) => (
              <option key={g.kind} value={g.kind}>
                {g.label}
              </option>
            ))}
          </Select>
          <Select label="Toifa" value={category} onChange={(e) => setCategory(e.target.value)}>
            <option value="">Hammasi</option>
            {categoriesOfKind.map((c) => (
              <option key={c.key} value={c.key}>
                {c.label}
              </option>
            ))}
          </Select>
        </div>
      </div>

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {[
          ['Jami yozuv', totals.total, 'text-slate-800'],
          ['Kamchilik', totals.negative, 'text-red-600'],
          ['Ijobiy', totals.positive, 'text-emerald-600'],
          ["O'qituvchilar", totals.teachers, 'text-slate-800'],
        ].map(([label, value, color]) => (
          <div key={label as string} className={cn(BOX, 'p-4')}>
            <div className="text-xs text-slate-400">{label}</div>
            <div className={cn('mt-1 text-2xl font-semibold', color as string)}>{value}</div>
          </div>
        ))}
      </div>

      {error && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-600">{error}</p>}

      {loading && !data ? (
        <Loader />
      ) : data ? (
        <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]">
          <div className={cn(BOX, 'h-fit')}>
            <div className="border-b border-slate-100 px-4 py-3 text-sm font-semibold text-slate-700">
              O'qituvchilar bo'yicha
            </div>
            {data.teachers.length === 0 ? (
              <p className="px-4 py-6 text-center text-sm text-slate-400">Bu davrda yozuv yo'q</p>
            ) : (
              <ul className="divide-y divide-slate-100">
                {data.teachers.map((t) => (
                  <li key={t.teacherId}>
                    <button
                      type="button"
                      onClick={() => setTeacherId(teacherId === t.teacherId ? '' : t.teacherId)}
                      className={cn(
                        'flex w-full items-center justify-between gap-3 px-4 py-2.5 text-left hover:bg-slate-50',
                        teacherId === t.teacherId && 'bg-brand-50',
                      )}
                    >
                      <span className="min-w-0">
                        <span className="block truncate text-sm font-medium text-slate-800">{t.teacherName}</span>
                        <span className="text-xs text-slate-400">Oxirgisi: {formatDate(t.lastObservedOn)}</span>
                      </span>
                      <span className="flex shrink-0 items-center gap-1.5 text-xs font-medium">
                        {t.negative > 0 && <span className="rounded-full bg-red-50 px-2 py-0.5 text-red-700">−{t.negative}</span>}
                        {t.positive > 0 && (
                          <span className="rounded-full bg-emerald-50 px-2 py-0.5 text-emerald-700">+{t.positive}</span>
                        )}
                        <span className="rounded-full bg-slate-100 px-2 py-0.5 text-slate-600">{t.total}</span>
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>

          <div className="space-y-2">
            {teacherId && (
              <div className="flex items-center gap-2 text-sm text-slate-600">
                Faqat: <span className="font-medium text-slate-800">{teacherName}</span>
                <button
                  type="button"
                  onClick={() => setTeacherId('')}
                  className="rounded-md p-1 text-slate-400 hover:bg-slate-100"
                  aria-label="Filtrni olib tashlash"
                >
                  <X className="h-4 w-4" />
                </button>
              </div>
            )}
            {data.truncated && (
              <p className="rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-700">
                Oxirgi {data.items.length} ta yozuv ko'rsatilmoqda (jami {data.total}) — davrni toraytiring.
              </p>
            )}
            <ObservationList
              items={data.items}
              showTeacher
              onTeacherClick={setTeacherId}
              onEdit={(row) => {
                setEditing(row)
                setFormOpen(true)
              }}
              onDeleted={() => load()}
            />
          </div>
        </div>
      ) : null}

      <ObservationFormModal
        open={formOpen}
        onClose={() => setFormOpen(false)}
        onSaved={() => load()}
        categories={categories}
        teachers={teachers}
        editing={editing}
      />
    </div>
  )
}
