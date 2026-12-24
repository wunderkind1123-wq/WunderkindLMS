import { useEffect, useState } from 'react'
import { Camera, ImageOff } from 'lucide-react'
import type { Teacher } from '@/types'
import {
  createObservation,
  getObservationPhotoUrl,
  shrinkPhoto,
  updateObservation,
  type ObservationCategory,
  type ObservationKind,
  type TeacherObservation,
} from '@/api/services/teacherObservations'
import { apiError } from '@/api/services/blocks'
import { Modal } from '@/components/ui/Modal'
import { Button } from '@/components/ui/Button'
import { Input, Textarea } from '@/components/ui/Input'
import { DatePicker } from '@/components/ui/DatePicker'
import { cn } from '@/lib/utils'
import { KIND_GROUPS, nowTime, todayIso } from './shared'
import { TeacherPicker } from './TeacherPicker'

/** Toifa tugmasining rangi — tanlanganda. */
const CHIP_ON: Record<ObservationKind, string> = {
  negative: 'border-red-300 bg-red-50 text-red-700',
  positive: 'border-emerald-300 bg-emerald-50 text-emerald-700',
  neutral: 'border-slate-400 bg-slate-100 text-slate-800',
}

interface Props {
  open: boolean
  onClose: () => void
  onSaved: (row: TeacherObservation) => void
  categories: ObservationCategory[]
  /** Profil ichidan — o'qituvchi tanlanmaydi. */
  teacher?: { id: string; fullName: string }
  /** Umumiy sahifadan — tanlash uchun ro'yxat. */
  teachers?: Teacher[]
  /** Tahrirlash; yo'q — yangi yozuv. */
  editing?: TeacherObservation | null
}

/**
 * Bitta kuzatuv yozuvi. Telefondan ham qulay (mijoz, 2026-12-24: «hozircha moslashtirilgan forma yetadi»):
 * toifalar katta tugmalar, sana va vaqt avtomatik hozirgi, rasm — telefon kamerasidan yoki galereyadan.
 */
export function ObservationFormModal({ open, onClose, onSaved, categories, teacher, teachers, editing }: Props) {
  const [teacherId, setTeacherId] = useState('')
  const [observedOn, setObservedOn] = useState(todayIso())
  const [observedTime, setObservedTime] = useState(nowTime())
  const [category, setCategory] = useState('')
  const [place, setPlace] = useState('')
  const [note, setNote] = useState('')
  const [photo, setPhoto] = useState<File | null>(null)
  const [photoPreview, setPhotoPreview] = useState<string | null>(null)
  const [removePhoto, setRemovePhoto] = useState(false)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!open) return
    // eslint-disable-next-line react-hooks/set-state-in-effect -- oyna ochildi: forma boshidan yoki tahrirlanayotgan yozuvdan (maqsadli)
    setTeacherId(editing?.teacherId ?? teacher?.id ?? '')
    setObservedOn(editing?.observedOn ?? todayIso())
    setObservedTime(editing ? (editing.observedTime ?? '') : nowTime())
    setCategory(editing?.category ?? '')
    setPlace(editing?.place ?? '')
    setNote(editing?.note ?? '')
    setPhoto(null)
    setRemovePhoto(false)
    setError(null)
    setPhotoPreview(null)
  }, [open, editing, teacher])

  // Tahrirlashda mavjud rasmni ko'rsatamiz (yopiq manzil — blob orqali).
  useEffect(() => {
    if (!open || !editing?.hasPhoto || photo || removePhoto) return
    let url: string | null = null
    let active = true
    getObservationPhotoUrl(editing.id)
      .then((u) => {
        url = u
        if (active) setPhotoPreview(u)
        else URL.revokeObjectURL(u)
      })
      .catch(() => undefined)
    return () => {
      active = false
      if (url) URL.revokeObjectURL(url)
    }
  }, [open, editing, photo, removePhoto])

  // Yangi tanlangan rasmning ko'rinishi.
  useEffect(() => {
    if (!photo) return
    const url = URL.createObjectURL(photo)
    // eslint-disable-next-line react-hooks/set-state-in-effect -- tanlangan faylning ko'rinishi (maqsadli)
    setPhotoPreview(url)
    return () => URL.revokeObjectURL(url)
  }, [photo])

  const selected = categories.find((c) => c.key === category)
  const needsNote = category === 'other'

  const pickPhoto = async (file: File | undefined) => {
    if (!file) return
    setError(null)
    const small = await shrinkPhoto(file)
    if (small.size > 10_000_000) return setError('Rasm 10 MB dan katta')
    setPhoto(small)
    setRemovePhoto(false)
  }

  const clearPhoto = () => {
    setPhoto(null)
    setPhotoPreview(null)
    if (editing?.hasPhoto) setRemovePhoto(true)
  }

  const save = () => {
    if (!teacherId) return setError("O'qituvchini tanlang")
    if (!observedOn) return setError('Sanani kiriting')
    if (!category) return setError('Toifani tanlang')
    if (needsNote && !note.trim()) return setError('«Boshqa» uchun izoh yozing')
    setSaving(true)
    setError(null)
    const payload = { teacherId, observedOn, observedTime, category, place, note }
    const request = editing
      ? updateObservation(editing.id, payload, photo, removePhoto)
      : createObservation(payload, photo)
    request
      .then((row) => {
        onSaved(row)
        onClose()
      })
      .catch((e: unknown) => setError(apiError(e, "Saqlab bo'lmadi")))
      .finally(() => setSaving(false))
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title={editing ? 'Kuzatuvni tahrirlash' : 'Kuzatuv yozish'}
      size="md"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={saving}>
            Bekor qilish
          </Button>
          <Button onClick={save} disabled={saving}>
            {saving ? 'Saqlanmoqda…' : 'Saqlash'}
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        {teacher || editing ? (
          <div className="rounded-lg bg-slate-50 px-3 py-2 text-sm">
            <span className="text-slate-400">O'qituvchi: </span>
            <span className="font-medium text-slate-800">{editing?.teacherName ?? teacher?.fullName}</span>
          </div>
        ) : (
          <TeacherPicker label="O'qituvchi" required teachers={teachers ?? []} value={teacherId} onChange={setTeacherId} />
        )}

        <div className="grid grid-cols-2 gap-3">
          <DatePicker label="Sana" required value={observedOn} onChange={setObservedOn} max={todayIso()} />
          <Input label="Vaqt" type="time" value={observedTime} onChange={(e) => setObservedTime(e.target.value)} />
        </div>

        <div>
          <span className="mb-1 block text-sm font-medium text-slate-600">
            Nima kuzatildi<span className="text-red-500"> *</span>
          </span>
          <div className="space-y-3">
            {KIND_GROUPS.map((g) => {
              const items = categories.filter((c) => c.kind === g.kind)
              if (items.length === 0) return null
              return (
                <div key={g.kind}>
                  <div className="mb-1.5 text-xs font-medium uppercase tracking-wide text-slate-400">{g.label}</div>
                  <div className="flex flex-wrap gap-2">
                    {items.map((c) => (
                      <button
                        key={c.key}
                        type="button"
                        onClick={() => setCategory(c.key)}
                        className={cn(
                          'rounded-full border px-3 py-2 text-sm transition-colors',
                          category === c.key
                            ? CHIP_ON[c.kind]
                            : 'border-slate-200 bg-white text-slate-600 hover:bg-slate-50',
                        )}
                      >
                        {c.label}
                      </button>
                    ))}
                  </div>
                </div>
              )
            })}
          </div>
          {selected && <p className="mt-2 text-xs text-slate-400">Tanlandi: {selected.label}</p>}
        </div>

        <Input
          label="Joy / kamera"
          placeholder="Masalan: 2-qavat, 21-xona"
          maxLength={120}
          value={place}
          onChange={(e) => setPlace(e.target.value)}
        />

        <Textarea
          label="Izoh"
          required={needsNote}
          rows={3}
          maxLength={2000}
          placeholder="Nima bo'lgani, qancha davom etgani…"
          value={note}
          onChange={(e) => setNote(e.target.value)}
        />

        <div>
          <span className="mb-1 block text-sm font-medium text-slate-600">Rasm (ixtiyoriy)</span>
          {photoPreview ? (
            <div className="space-y-2">
              <img src={photoPreview} alt="Kuzatuv rasmi" className="max-h-60 rounded-lg border border-slate-200 object-contain" />
              <div className="flex gap-2">
                <label className="cursor-pointer rounded-lg border border-slate-200 px-3 py-1.5 text-sm text-slate-600 hover:bg-slate-50">
                  Almashtirish
                  <input
                    type="file"
                    accept="image/*"
                    className="hidden"
                    onChange={(e) => {
                      void pickPhoto(e.target.files?.[0])
                      e.target.value = ''
                    }}
                  />
                </label>
                <button
                  type="button"
                  onClick={clearPhoto}
                  className="flex items-center gap-1 rounded-lg px-3 py-1.5 text-sm text-red-600 hover:bg-red-50"
                >
                  <ImageOff className="h-4 w-4" /> Olib tashlash
                </button>
              </div>
            </div>
          ) : (
            <label className="flex cursor-pointer items-center justify-center gap-2 rounded-lg border border-dashed border-slate-300 px-3 py-4 text-sm text-slate-500 hover:bg-slate-50">
              <Camera className="h-5 w-5" />
              Rasm qo'shish (kamera ekranining surati)
              <input
                type="file"
                accept="image/*"
                className="hidden"
                onChange={(e) => {
                  void pickPhoto(e.target.files?.[0])
                  e.target.value = ''
                }}
              />
            </label>
          )}
        </div>

        <p className="text-xs text-slate-400">Bu yozuv o'qituvchiga ko'rinmaydi — faqat rahbariyat uchun.</p>
        {error && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-600">{error}</p>}
      </div>
    </Modal>
  )
}
