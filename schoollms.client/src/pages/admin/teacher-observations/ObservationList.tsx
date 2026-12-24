import { useEffect, useState } from 'react'
import { Clock, Image as ImageIcon, MapPin, Pencil, Trash2, User } from 'lucide-react'
import {
  deleteObservation,
  getObservationPhotoUrl,
  type TeacherObservation,
} from '@/api/services/teacherObservations'
import { apiError } from '@/api/services/blocks'
import { Modal } from '@/components/ui/Modal'
import { Loader } from '@/components/ui/Loader'
import { cn, formatDate } from '@/lib/utils'
import { KIND_BADGE } from './shared'

/** Yopiq rasmni ko'rish — blob orqali, oyna yopilganda URL bo'shatiladi. */
function PhotoViewer({ id, onClose }: { id: string | null; onClose: () => void }) {
  const [url, setUrl] = useState<string | null>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    if (!id) return
    let active = true
    let made: string | null = null
    // eslint-disable-next-line react-hooks/set-state-in-effect -- yangi rasm: eski holatni tozalaymiz (maqsadli)
    setUrl(null)
    setFailed(false)
    getObservationPhotoUrl(id)
      .then((u) => {
        made = u
        if (active) setUrl(u)
        else URL.revokeObjectURL(u)
      })
      .catch(() => active && setFailed(true))
    return () => {
      active = false
      if (made) URL.revokeObjectURL(made)
    }
  }, [id])

  return (
    <Modal open={!!id} onClose={onClose} title="Kuzatuv rasmi" size="lg">
      {failed ? (
        <p className="py-8 text-center text-sm text-slate-400">Rasmni ochib bo'lmadi</p>
      ) : url ? (
        <img src={url} alt="Kuzatuv rasmi" className="mx-auto max-h-[70vh] rounded-lg object-contain" />
      ) : (
        <Loader />
      )}
    </Modal>
  )
}

interface Props {
  items: TeacherObservation[]
  /** Umumiy sahifada o'qituvchi nomi ham ko'rsatiladi. */
  showTeacher?: boolean
  onEdit: (row: TeacherObservation) => void
  onDeleted: (id: string) => void
  /** Ism bosilganda — umumiy sahifada shu o'qituvchi bo'yicha filtr. */
  onTeacherClick?: (teacherId: string) => void
}

/** Kuzatuv yozuvlari — kartochkalar (telefonda ham o'qiladi). */
export function ObservationList({ items, showTeacher, onEdit, onDeleted, onTeacherClick }: Props) {
  const [photoId, setPhotoId] = useState<string | null>(null)
  const [confirmId, setConfirmId] = useState<string | null>(null)
  const [deleting, setDeleting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const remove = (id: string) => {
    setDeleting(true)
    setError(null)
    deleteObservation(id)
      .then(() => {
        onDeleted(id)
        setConfirmId(null)
      })
      .catch((e: unknown) => setError(apiError(e, "O'chirib bo'lmadi")))
      .finally(() => setDeleting(false))
  }

  if (items.length === 0) {
    return <p className="py-8 text-center text-sm text-slate-400">Kuzatuv yozuvlari yo'q</p>
  }

  return (
    <>
      {error && <p className="mb-2 rounded-lg bg-red-50 px-3 py-2 text-sm text-red-600">{error}</p>}
      <ul className="space-y-2">
        {items.map((o) => (
          <li key={o.id} className="rounded-xl border border-slate-100 bg-white p-3 shadow-sm">
            <div className="flex items-start justify-between gap-3">
              <div className="min-w-0 space-y-1.5">
                <div className="flex flex-wrap items-center gap-2">
                  <span className={cn('rounded-full px-2.5 py-0.5 text-xs font-medium ring-1', KIND_BADGE[o.kind])}>
                    {o.categoryLabel}
                  </span>
                  {showTeacher && (
                    <button
                      type="button"
                      onClick={() => onTeacherClick?.(o.teacherId)}
                      className="truncate text-sm font-medium text-slate-800 hover:text-brand-700"
                    >
                      {o.teacherName}
                    </button>
                  )}
                </div>
                {o.note && <p className="whitespace-pre-line text-sm text-slate-700">{o.note}</p>}
                <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-slate-400">
                  <span className="flex items-center gap-1">
                    <Clock className="h-3.5 w-3.5" />
                    {formatDate(o.observedOn)}
                    {o.observedTime ? `, ${o.observedTime}` : ''}
                  </span>
                  {o.place && (
                    <span className="flex items-center gap-1">
                      <MapPin className="h-3.5 w-3.5" />
                      {o.place}
                    </span>
                  )}
                  <span className="flex items-center gap-1">
                    <User className="h-3.5 w-3.5" />
                    {o.authorName}
                  </span>
                  {o.hasPhoto && (
                    <button
                      type="button"
                      onClick={() => setPhotoId(o.id)}
                      className="flex items-center gap-1 text-brand-600 hover:text-brand-700"
                    >
                      <ImageIcon className="h-3.5 w-3.5" /> Rasm
                    </button>
                  )}
                </div>
              </div>
              {o.canEdit && (
                <div className="flex shrink-0 gap-1">
                  <button
                    type="button"
                    onClick={() => onEdit(o)}
                    aria-label="Tahrirlash"
                    className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600"
                  >
                    <Pencil className="h-4 w-4" />
                  </button>
                  {confirmId === o.id ? (
                    <span className="flex items-center gap-1">
                      <button
                        type="button"
                        disabled={deleting}
                        onClick={() => remove(o.id)}
                        className="rounded-lg bg-red-600 px-2 py-1 text-xs font-medium text-white hover:bg-red-700"
                      >
                        O'chirish
                      </button>
                      <button
                        type="button"
                        onClick={() => setConfirmId(null)}
                        className="rounded-lg px-2 py-1 text-xs text-slate-500 hover:bg-slate-100"
                      >
                        Yo'q
                      </button>
                    </span>
                  ) : (
                    <button
                      type="button"
                      onClick={() => setConfirmId(o.id)}
                      aria-label="O'chirish"
                      className="rounded-lg p-1.5 text-slate-400 hover:bg-red-50 hover:text-red-600"
                    >
                      <Trash2 className="h-4 w-4" />
                    </button>
                  )}
                </div>
              )}
            </div>
          </li>
        ))}
      </ul>
      <PhotoViewer id={photoId} onClose={() => setPhotoId(null)} />
    </>
  )
}
