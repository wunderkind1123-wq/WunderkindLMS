import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Pencil } from 'lucide-react'
import { getNextYearIntake, setFirstGradeSeats, type NextYearGrade } from '@/api/services/nextYear'
import { useAsync } from '@/hooks/useAsync'
import { Button } from '@/components/ui/Button'
import { Card } from '@/components/ui/Card'
import { Input } from '@/components/ui/Input'
import { Loader } from '@/components/ui/Loader'
import { Modal } from '@/components/ui/Modal'
import { cn, formatDate } from '@/lib/utils'
import { formatPhone } from '@/lib/phone'

/** Kelgusi yilga yozilish (docs/modules/next-year-intake.md): sinflar bo'yicha joy va yozilgan bolalar. */
export function NextYearPage() {
  const { data, loading, error, refetch } = useAsync(getNextYearIntake, [])
  /** Ro'yxat filtri; null — hamma sinf. */
  const [grade, setGrade] = useState<number | null>(null)
  const [editing, setEditing] = useState(false)
  const [seats, setSeats] = useState('')
  const [saving, setSaving] = useState(false)
  const [saveError, setSaveError] = useState('')

  if (!data) {
    if (loading) return <Loader label="Yuklanmoqda..." />
    return (
      <Card className="space-y-3 text-sm text-slate-600">
        <p>Ma'lumot yuklanmadi{error ? `: ${error}` : ''}.</p>
        <Button variant="secondary" onClick={refetch}>Qayta urinish</Button>
      </Card>
    )
  }

  const leads = grade === null ? data.leads : data.leads.filter((l) => l.targetGrade === grade)

  const openSeats = (g: NextYearGrade) => {
    setSeats(g.seats === null ? '' : String(g.seats))
    setSaveError('')
    setEditing(true)
  }

  const saveSeats = (e: React.FormEvent) => {
    e.preventDefault()
    setSaving(true)
    setSaveError('')
    setFirstGradeSeats(Number(seats))
      .then(() => {
        setEditing(false)
        refetch()
      })
      .catch((err) => setSaveError(err?.response?.data?.message ?? "Saqlab bo'lmadi"))
      .finally(() => setSaving(false))
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-xl font-semibold text-slate-800">Kelgusi yil: {data.nextYear}</h1>
        <p className="text-sm text-slate-400">
          Joylar taxminiy: har sinf hozirgi o'quvchilari bilan bittaga ko'tariladi deb hisoblangan
        </p>
      </div>

      <Card className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b border-slate-100 text-left align-bottom text-slate-400">
              <th className="px-1 py-3 sm:px-3 font-medium">Sinf</th>
              <th className="px-1 py-3 sm:px-3 text-right font-medium">Jami joy</th>
              <th className="px-1 py-3 sm:px-3 text-right font-medium">Ko'tariladi</th>
              <th className="px-1 py-3 sm:px-3 text-right font-medium">Yozilgan</th>
              <th className="px-1 py-3 sm:px-3 text-right font-medium">Qolgan joy</th>
            </tr>
          </thead>
          <tbody>
            {data.grades.map((g) => (
              <tr
                key={g.grade}
                className={cn('border-b border-slate-100 last:border-0', grade === g.grade && 'bg-brand-50')}
              >
                <td className="px-1 py-2.5 sm:px-3">
                  <button
                    type="button"
                    aria-pressed={grade === g.grade}
                    onClick={() => setGrade(grade === g.grade ? null : g.grade)}
                    className="whitespace-nowrap font-medium text-slate-800 hover:text-brand-700"
                  >
                    {g.grade}-sinf
                  </button>
                </td>
                <td className="px-1 py-2.5 sm:px-3 text-right tabular-nums text-slate-600">
                  {g.grade === 1 && (
                    <button
                      type="button"
                      onClick={() => openSeats(g)}
                      className="mr-1 inline-flex sm:mr-2 items-center gap-1 text-xs text-brand-700 hover:underline"
                    >
                      <Pencil className="h-3 w-3" /> <span className="sr-only sm:not-sr-only">O'zgartirish</span>
                    </button>
                  )}
                  {g.seats ?? '—'}
                </td>
                <td className="px-1 py-2.5 sm:px-3 text-right tabular-nums text-slate-600">{g.staying}</td>
                <td className="px-1 py-2.5 sm:px-3 text-right tabular-nums text-slate-600">{g.applied}</td>
                <td
                  className={cn(
                    'px-1 py-2.5 sm:px-3 text-right font-medium tabular-nums',
                    g.left !== null && g.left <= 0 ? 'text-rose-600' : 'text-slate-800',
                  )}
                >
                  {g.left ?? '—'}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Card>

      {data.grades.some((g) => g.seats === null) && (
        <p className="text-sm text-slate-500">
          «—»: sinfning sig'imi kiritilmagan yoki bunday sinf yo'q, shuning uchun joyni hisoblab bo'lmaydi.
        </p>
      )}

      <div className="space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="font-semibold text-slate-800">
            {grade === null ? 'Yozilgan bolalar' : `${grade}-sinfga yozilganlar`} ({leads.length})
          </h2>
          {grade !== null && (
            <Button variant="secondary" onClick={() => setGrade(null)}>Hammasi</Button>
          )}
        </div>
        {leads.length === 0 ? (
          <Card className="text-sm text-slate-500">
            Hali hech kim yo'q. <Link to="/admin/leads" className="text-brand-700 hover:underline">Lidlar</Link>{' '}
            bo'limida lidni tahrirlab, «O'quv yili»ni {data.nextYear} qilib belgilang.
          </Card>
        ) : (
          <Card className="divide-y divide-slate-100">
            {leads.map((l) => (
              <div key={l.id} className="flex flex-wrap justify-between gap-x-6 gap-y-1 py-3 text-sm first:pt-0 last:pb-0">
                <div className="min-w-0">
                  <p className={cn('font-medium', l.rejected ? 'text-slate-400' : 'text-slate-800')}>
                    {l.fullName} · {l.targetGrade}-sinf
                  </p>
                  <p className="text-slate-500">
                    {[l.parentFullName, formatPhone(l.parentPhone)].filter(Boolean).join(' · ')}
                  </p>
                  {l.note && <p className="whitespace-pre-line break-words text-slate-400">{l.note}</p>}
                </div>
                <div className="text-slate-500 sm:text-right">
                  <p>{l.stageTitle}</p>
                  {l.birthDate && <p className="text-slate-400">{formatDate(l.birthDate)}</p>}
                  {l.rejected && <p className="text-slate-400">Joy hisobiga kirmaydi</p>}
                </div>
              </div>
            ))}
          </Card>
        )}
        {data.leadsWithoutYear > 0 && (
          <p className="text-sm text-slate-500">O'quv yili belgilanmagan lidlar: {data.leadsWithoutYear} ta.</p>
        )}
      </div>

      <Modal
        open={editing}
        onClose={() => setEditing(false)}
        title={`${data.nextYear}: 1-sinf joylari`}
        size="sm"
        footer={
          <>
            <Button variant="secondary" onClick={() => setEditing(false)}>Bekor qilish</Button>
            <Button type="submit" form="first-grade-seats" disabled={saving}>Saqlash</Button>
          </>
        }
      >
        <form id="first-grade-seats" onSubmit={saveSeats} className="space-y-3">
          <Input
            label="Hamma 1-sinflardagi jami joy"
            type="number"
            min={0}
            max={1000}
            step={1}
            required
            autoFocus
            value={seats}
            onChange={(e) => setSeats(e.target.value)}
          />
          {!data.firstGradeSeatsPlanned && (
            <p className="text-sm text-slate-500">Hozircha bugungi 1-sinflar sig'imi olingan.</p>
          )}
          {saveError && <p className="text-sm text-rose-600">{saveError}</p>}
        </form>
      </Modal>
    </div>
  )
}
