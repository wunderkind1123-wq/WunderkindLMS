/**
 * Xabarlar → Namunali o'quvchilar (mijoz, 2026-12-10): "sinf rahbarlari o'quvchilar ro'yxatini menga
 * berishadi (bir yo'la ko'rib tasdiqlashim uchun) … men ro'yxatni kirgizsam, sen avtomatik ota-onalarga
 * (tasdig'im bilan) yuborishing kerak."
 *
 * Har sinfga bitta o'quvchi tanlanadi (qoralama — o'zgartirsa bo'ladi), har birining Faxriy yorlig'ini
 * ko'rish mumkin, «Tasdiqlash va yuborish» esa hammasini ota-onalarga yuboradi. Yuborilgan qator qulflanadi.
 */
import { useCallback, useEffect, useMemo, useState } from 'react'
import { ChevronLeft, ChevronRight, Eye, Send } from 'lucide-react'
import type { Student } from '@/types'
import { getStudents } from '@/api/services/students'
import {
  approveWeeklyBest,
  getWeeklyBest,
  setWeeklyBest,
  weeklyBestYorliqUrl,
  type WeeklyBestApproveResult,
  type WeeklyBestRow,
} from '@/api/services/weeklyBest'
import {
  approveMonthlyBest,
  getMonthlyBest,
  monthlyBestTashakkurnomaUrl,
  setMonthlyBest,
} from '@/api/services/monthlyBest'
import { apiError } from '@/api/services/blocks'
import { Button } from '@/components/ui/Button'
import { Loader } from '@/components/ui/Loader'
import { Modal } from '@/components/ui/Modal'
import { cn } from '@/lib/utils'

/** "yyyy-MM-dd" + n kun. */
function shift(day: string, days: number): string {
  const d = new Date(`${day}T00:00:00`)
  d.setDate(d.getDate() + days)
  const p = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`
}

/**
 * Qator kaliti. Yo'nalishda 3 tagacha qator bo'ladi (2026-12-16): kiritilgani — o'z id'si, bo'sh
 * «qo'shish» qatori — yo'nalish id'si; sinf qatori — sinf nomi.
 */
const rowKey = (r: WeeklyBestRow) => (r.groupId ? (r.id ?? `new:${r.groupId}`) : `class:${r.className}`)

/** "yyyy-MM-01" ± n oy. */
function shiftMonth(first: string, months: number): string {
  const [y, m] = first.split('-').map(Number)
  const d = new Date(y, m - 1 + months, 1)
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-01`
}

/** Hafta yoki oy ro'yxati — ekran bir xil, farqi davri, hujjati va matnlarida. */
interface Period {
  start: string
  label: string
  ruleEnabled: boolean
  rows: WeeklyBestRow[]
}

const PERIODS = {
  // Haftaning eng namunali o'quvchisi + Faxriy yorliq (2026-12-10).
  week: {
    load: async (start?: string): Promise<Period> => {
      const d = await getWeeklyBest(start)
      return { start: d.weekStart, label: d.weekLabel, ruleEnabled: d.ruleEnabled, rows: d.rows }
    },
    set: setWeeklyBest,
    imageUrl: weeklyBestYorliqUrl,
    approve: approveWeeklyBest as (start: string) => Promise<WeeklyBestApproveResult>,
    step: (start: string, dir: number) => shift(start, 7 * dir),
    unit: 'hafta',
    prev: 'Oldingi hafta',
    next: 'Keyingi hafta',
    rule: "Haftaning namunali o'quvchisi",
    column: "Haftaning namunali o'quvchisi",
    doc: 'Faxriy yorliq',
    docColumn: 'Yorliq',
  },
  // Oyning eng namunali o'quvchisi + Tashakkurnoma (2026-12-15).
  month: {
    load: async (start?: string): Promise<Period> => {
      const d = await getMonthlyBest(start)
      return { start: d.monthStart, label: d.monthLabel, ruleEnabled: d.ruleEnabled, rows: d.rows }
    },
    set: setMonthlyBest,
    imageUrl: monthlyBestTashakkurnomaUrl,
    approve: approveMonthlyBest,
    step: shiftMonth,
    unit: 'oy',
    prev: 'Oldingi oy',
    next: 'Keyingi oy',
    rule: "Oyning namunali o'quvchisi",
    column: "Oyning namunali o'quvchisi",
    doc: 'Tashakkurnoma',
    docColumn: 'Tashakkurnoma',
  },
} as const

export function WeeklyBestPanel({ period = 'week' }: { period?: keyof typeof PERIODS }) {
  const cfg = PERIODS[period]
  const [week, setWeek] = useState<Period | null>(null)
  const [weekStart, setWeekStart] = useState<string | undefined>(undefined)
  const [students, setStudents] = useState<Student[]>([])
  const [busyClass, setBusyClass] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [confirming, setConfirming] = useState(false)
  const [sending, setSending] = useState(false)
  const [preview, setPreview] = useState<{ url: string; title: string } | null>(null)

  const load = useCallback(async (w?: string) => {
    try {
      const data = await cfg.load(w)
      setWeek(data)
      setWeekStart(data.start)
    } catch (e) {
      setError(apiError(e, "Ro'yxat yuklanmadi"))
    }
  }, [cfg])

  useEffect(() => {
    load()
    getStudents().then((list) => setStudents(list.filter((s) => !s.isArchived)))
  }, [load])

  const byClass = useMemo(() => {
    const map = new Map<string, Student[]>()
    for (const s of students) {
      const key = (s.className ?? '').trim().toLowerCase()
      if (!key) continue
      map.set(key, [...(map.get(key) ?? []), s])
    }
    for (const list of map.values()) list.sort((a, b) => a.fullName.localeCompare(b.fullName))
    return map
  }, [students])

  const go = (dir: number) => {
    if (!weekStart) return
    setConfirming(false)
    setNotice('')
    setError('')
    load(cfg.step(weekStart, dir))
  }

  const choose = async (row: WeeklyBestRow, studentId: string) => {
    if (!weekStart) return
    setBusyClass(rowKey(row))
    setError('')
    setConfirming(false)
    try {
      await cfg.set(weekStart, row.groupId ? '' : row.className, studentId || null, row.groupId, row.groupId ? row.id : null)
      await load(weekStart)
    } catch (e) {
      setError(apiError(e, 'Saqlanmadi'))
    } finally {
      setBusyClass('')
    }
  }

  const showYorliq = async (id: string, title: string) => {
    try {
      setPreview({ url: await cfg.imageUrl(id), title })
    } catch (e) {
      setError(apiError(e, `${cfg.doc} ochilmadi`))
    }
  }

  const closePreview = () => {
    if (preview) URL.revokeObjectURL(preview.url)
    setPreview(null)
  }

  const approve = async () => {
    if (!weekStart) return
    setSending(true)
    setError('')
    try {
      const r = await cfg.approve(weekStart)
      const parts = [`${r.pupils} o'quvchi`, `${r.sent} ta chatga yuborildi`]
      if (r.failed) parts.push(`${r.failed} tasiga yetmadi`)
      if (r.noTelegram) parts.push(`${r.noTelegram} o'quvchining ota-onasi botga ulanmagan`)
      setNotice(`Tasdiqlandi: ${parts.join(', ')}.`)
      await load(weekStart)
    } catch (e) {
      setError(apiError(e, 'Yuborilmadi'))
    } finally {
      setSending(false)
      setConfirming(false)
    }
  }

  if (!week) return error ? <p className="text-sm text-red-600">{error}</p> : <Loader label="Yuklanmoqda..." />

  const drafts = week.rows.filter((r) => r.id && !r.approved)
  const sentRows = week.rows.filter((r) => r.approved)
  // Sinflar va yo'nalishlar soni (yo'nalishning bo'sh «qo'shish» qatorlari hisobga kirmaydi).
  const units = new Set(week.rows.map((r) => r.groupId ?? `class:${r.className}`)).size

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-slate-200 bg-white px-4 py-3">
        <div className="flex items-center gap-2">
          <button type="button" onClick={() => go(-1)} className="rounded-lg p-1.5 text-slate-500 hover:bg-slate-100" title={cfg.prev}>
            <ChevronLeft className="h-4 w-4" />
          </button>
          <div className="min-w-[11rem] text-center">
            <div className="text-sm font-semibold text-slate-800">{week.label}</div>
            <div className="text-xs text-slate-400">{cfg.unit}</div>
          </div>
          <button type="button" onClick={() => go(1)} className="rounded-lg p-1.5 text-slate-500 hover:bg-slate-100" title={cfg.next}>
            <ChevronRight className="h-4 w-4" />
          </button>
        </div>
        <div className="text-sm text-slate-500">
          Kiritilgan: <b className="text-slate-700">{drafts.length + sentRows.length}</b> o'quvchi · {units} ta sinf/yo'nalish
          {sentRows.length > 0 && <> · yuborilgan: <b className="text-emerald-600">{sentRows.length}</b></>}
        </div>
      </div>

      {!week.ruleEnabled && (
        <p className="rounded-xl bg-amber-50 px-4 py-2.5 text-sm text-amber-700">
          «{cfg.rule}» xabari o'chiq — ro'yxatni kiritsa bo'ladi, lekin yuborish uchun
          Avtomatik xabarlar yorlig'ida uni yoqing.
        </p>
      )}

      <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white">
        <table className="w-full text-sm">
          <thead className="bg-slate-50 text-left text-xs uppercase tracking-wide text-slate-400">
            <tr>
              <th className="px-4 py-2.5">Sinf</th>
              <th className="px-4 py-2.5">{cfg.column}</th>
              <th className="px-4 py-2.5">Holat</th>
              <th className="px-4 py-2.5 text-right">{cfg.docColumn}</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {week.rows.map((r, i) => {
              // Yo'nalish qatorida — yo'nalish a'zolari (sinfi bilan), shu yo'nalishning boshqa qatorlarida
              // tanlanganlarsiz; sinf qatorida — sinf o'quvchilari.
              const takenInTrack = new Set(
                week.rows.filter((o) => o.groupId && o.groupId === r.groupId && o !== r && o.studentId).map((o) => o.studentId),
              )
              const pupils = r.groupId
                ? (r.candidates ?? [])
                    .filter((c) => !takenInTrack.has(c.id))
                    .map((c) => ({ id: c.id, text: `${c.fullName} (${c.className})` }))
                : (byClass.get(r.className.trim().toLowerCase()) ?? []).map((s) => ({ id: s.id, text: s.fullName }))
              // Yo'nalish nomi faqat uning birinchi qatorida; keyingilari — bo'sh joy (bitta guruh bo'lib ko'rinadi).
              const firstOfTrack = !r.groupId || week.rows[i - 1]?.groupId !== r.groupId
              const isAddRow = !!r.groupId && !r.id
              return (
                <tr key={rowKey(r)}>
                  <td className="px-4 py-2.5 font-medium text-slate-700">{firstOfTrack ? r.label : ''}</td>
                  <td className="px-4 py-2.5">
                    {r.approved ? (
                      <span className="text-slate-700">
                        {r.studentName}
                        {r.groupId && <span className="text-slate-400"> ({r.className})</span>}
                      </span>
                    ) : (
                      <select
                        value={r.studentId ?? ''}
                        disabled={busyClass === rowKey(r)}
                        onChange={(e) => choose(r, e.target.value)}
                        className="w-full max-w-sm rounded-lg border border-slate-200 bg-white px-2.5 py-1.5 text-sm text-slate-700 focus:border-brand-400 focus:outline-none"
                      >
                        <option value="">
                          {isAddRow && !firstOfTrack ? "+ yana o'quvchi qo'shish" : isAddRow ? '— tanlanmagan —' : r.groupId ? "— olib tashlash —" : '— tanlanmagan —'}
                        </option>
                        {pupils.map((s) => (
                          <option key={s.id} value={s.id}>
                            {s.text}
                          </option>
                        ))}
                      </select>
                    )}
                  </td>
                  <td className="px-4 py-2.5 text-xs">
                    {r.approved ? (
                      <span className={cn('rounded-full px-2 py-0.5 font-medium', r.sent > 0 ? 'bg-emerald-50 text-emerald-700' : 'bg-amber-50 text-amber-700')}>
                        {r.sent > 0 ? `Yuborildi (${r.sent} chat)` : r.noTelegram ? 'Botga ulanmagan' : 'Yetmadi'}
                      </span>
                    ) : r.id ? (
                      <span className="rounded-full bg-slate-100 px-2 py-0.5 font-medium text-slate-500">Qoralama</span>
                    ) : (
                      <span className="text-slate-300">—</span>
                    )}
                  </td>
                  <td className="px-4 py-2.5 text-right">
                    {r.id && (
                      <button
                        type="button"
                        onClick={() =>
                          showYorliq(r.id!, `${r.groupId ? `${r.label} · ${r.className}` : r.label} — ${r.studentName ?? ''}`)
                        }
                        className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-medium text-brand-600 hover:bg-brand-50"
                      >
                        <Eye className="h-3.5 w-3.5" /> Ko'rish
                      </button>
                    )}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>

      {error && <p className="rounded-xl bg-red-50 px-4 py-2.5 text-sm text-red-600">{error}</p>}
      {notice && <p className="rounded-xl bg-emerald-50 px-4 py-2.5 text-sm text-emerald-700">{notice}</p>}

      <div className="flex flex-wrap items-center justify-end gap-2">
        {confirming ? (
          <>
            <span className="text-sm text-slate-600">
              {drafts.length} o'quvchining ota-onasiga {cfg.doc} yuboriladi. Ishonchingiz komilmi?
            </span>
            <Button variant="secondary" onClick={() => setConfirming(false)} disabled={sending}>
              Yo'q
            </Button>
            <Button onClick={approve} disabled={sending}>
              {sending ? 'Yuborilmoqda…' : 'Ha, yuborish'}
            </Button>
          </>
        ) : (
          <Button onClick={() => setConfirming(true)} disabled={drafts.length === 0 || !week.ruleEnabled}>
            <Send className="h-4 w-4" /> Tasdiqlash va yuborish ({drafts.length})
          </Button>
        )}
      </div>

      {preview && (
        <Modal open onClose={closePreview} title={preview.title} size="xl">
          <img src={preview.url} alt={cfg.doc} className="w-full rounded-lg border border-slate-100" />
        </Modal>
      )}
    </div>
  )
}
