import { useCallback, useEffect, useState } from 'react'
import { Plus } from 'lucide-react'
import {
  getObservationCategories,
  getObservations,
  type ObservationCategory,
  type ObservationList as ObservationListData,
  type TeacherObservation,
} from '@/api/services/teacherObservations'
import { apiError } from '@/api/services/blocks'
import { Button } from '@/components/ui/Button'
import { Loader } from '@/components/ui/Loader'
import { ObservationFormModal } from './ObservationFormModal'
import { ObservationList } from './ObservationList'

interface Props {
  teacher: { id: string; fullName: string }
  canWrite: boolean
}

/**
 * O'qituvchi kartochkasidagi «Kuzatuv» tab'i — shu o'qituvchi haqidagi barcha rahbariyat yozuvlari.
 * Faqat `teacherObservations` ruxsati borlarga chiqadi (TeacherViewModal); o'qituvchining o'z kabinetida yo'q.
 */
export function TeacherObservationsTab({ teacher, canWrite }: Props) {
  const [categories, setCategories] = useState<ObservationCategory[]>([])
  const [data, setData] = useState<ObservationListData | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<TeacherObservation | null>(null)

  useEffect(() => {
    getObservationCategories().then(setCategories).catch(() => setCategories([]))
  }, [])

  const load = useCallback(() => {
    setLoading(true)
    setError(null)
    getObservations({ teacherId: teacher.id })
      .then(setData)
      .catch((e: unknown) => setError(apiError(e, "Ma'lumotni yuklab bo'lmadi")))
      .finally(() => setLoading(false))
  }, [teacher.id])

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- o'qituvchi almashdi: qayta yuklaymiz (maqsadli)
    load()
  }, [load])

  const summary = data?.teachers[0]

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex flex-wrap items-center gap-2 text-sm">
          <span className="text-slate-500">Jami: {data?.total ?? 0}</span>
          {summary && summary.negative > 0 && (
            <span className="rounded-full bg-red-50 px-2 py-0.5 text-xs font-medium text-red-700">
              Kamchilik: {summary.negative}
            </span>
          )}
          {summary && summary.positive > 0 && (
            <span className="rounded-full bg-emerald-50 px-2 py-0.5 text-xs font-medium text-emerald-700">
              Ijobiy: {summary.positive}
            </span>
          )}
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
      <p className="text-xs text-slate-400">Faqat rahbariyat ko'radi — o'qituvchining o'ziga ko'rinmaydi.</p>

      {error && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-600">{error}</p>}
      {loading && !data ? (
        <Loader />
      ) : data ? (
        <>
          {data.truncated && (
            <p className="rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-700">
              Oxirgi {data.items.length} ta yozuv ko'rsatilmoqda (jami {data.total}).
            </p>
          )}
          <ObservationList
            items={data.items}
            onEdit={(row) => {
              setEditing(row)
              setFormOpen(true)
            }}
            onDeleted={() => load()}
          />
        </>
      ) : null}

      <ObservationFormModal
        open={formOpen}
        onClose={() => setFormOpen(false)}
        onSaved={() => load()}
        categories={categories}
        teacher={teacher}
        editing={editing}
      />
    </div>
  )
}
