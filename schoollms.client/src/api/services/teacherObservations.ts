import { api } from '../client'

/**
 * Rahbariyat kuzatuvi (mijoz, 2026-12-24) — rahbariyat kamerani o'z qurilmasida ko'rib, natijani
 * o'qituvchi profiliga yozadi. O'QITUVCHIGA KO'RINMAYDI: server `TeacherObservationsController`
 * faqat admin, superadmin va `teacherObservations` kalitli xodimga ochiq (docs/modules/teacher-observations.md).
 */
export type ObservationKind = 'negative' | 'positive' | 'neutral'

export interface ObservationCategory {
  key: string
  label: string
  kind: ObservationKind
}

export interface TeacherObservation {
  id: string
  teacherId: string
  teacherName: string
  /** "yyyy-MM-dd" */
  observedOn: string
  /** "HH:mm" */
  observedTime: string | null
  category: string
  categoryLabel: string
  kind: ObservationKind
  place: string | null
  note: string | null
  hasPhoto: boolean
  authorName: string
  createdAt: string
  updatedAt: string
  /** Muallif yoki admin — o'zgartira/o'chira oladi. */
  canEdit: boolean
}

export interface ObservationTeacherSummary {
  teacherId: string
  teacherName: string
  total: number
  negative: number
  positive: number
  lastObservedOn: string
}

export interface ObservationList {
  items: TeacherObservation[]
  teachers: ObservationTeacherSummary[]
  total: number
  /** Ro'yxat 500 qatorda kesildi — davrni toraytiring. */
  truncated: boolean
}

export interface ObservationFilter {
  teacherId?: string
  from?: string
  to?: string
  category?: string
  kind?: ObservationKind | ''
}

export interface ObservationPayload {
  teacherId: string
  observedOn: string
  observedTime: string
  category: string
  place: string
  note: string
}

const base = '/admin/teacher-observations'

/** Markaziy klient JSON sarlavhasi qo'yadi — FormData uchun multipart aniq beriladi (recruitment.ts kabi). */
const multipart = { headers: { 'Content-Type': 'multipart/form-data' } }

export async function getObservationCategories(): Promise<ObservationCategory[]> {
  const { data } = await api.get<ObservationCategory[]>(`${base}/categories`)
  return data
}

export async function getObservations(filter: ObservationFilter): Promise<ObservationList> {
  const params: Record<string, string> = {}
  for (const [k, v] of Object.entries(filter)) if (v) params[k] = String(v)
  const { data } = await api.get<ObservationList>(base, { params })
  return data
}

function toForm(p: ObservationPayload, photo: File | null, removePhoto = false): FormData {
  const fd = new FormData()
  fd.append('teacherId', p.teacherId)
  fd.append('observedOn', p.observedOn)
  if (p.observedTime) fd.append('observedTime', p.observedTime)
  fd.append('category', p.category)
  if (p.place.trim()) fd.append('place', p.place.trim())
  if (p.note.trim()) fd.append('note', p.note.trim())
  if (removePhoto) fd.append('removePhoto', 'true')
  if (photo) fd.append('photo', photo)
  return fd
}

export async function createObservation(p: ObservationPayload, photo: File | null): Promise<TeacherObservation> {
  const { data } = await api.post<TeacherObservation>(base, toForm(p, photo), multipart)
  return data
}

export async function updateObservation(
  id: string, p: ObservationPayload, photo: File | null, removePhoto: boolean,
): Promise<TeacherObservation> {
  const { data } = await api.put<TeacherObservation>(`${base}/${id}`, toForm(p, photo, removePhoto), multipart)
  return data
}

export async function deleteObservation(id: string): Promise<void> {
  await api.delete(`${base}/${id}`)
}

/** Rasm — autentifikatsiyali so'rov orqali (fayl hech qachon ochiq manzilda emas). Chaqiruvchi URL'ni bo'shatadi. */
export async function getObservationPhotoUrl(id: string): Promise<string> {
  const { data } = await api.get<Blob>(`${base}/${id}/photo`, { responseType: 'blob' })
  return URL.createObjectURL(data)
}

/**
 * Telefon surati 3–8 MB bo'ladi — yuborishdan oldin uzun tomoni 1600 px li JPEG ga kichraytiramiz
 * (mobil internetda tezroq). Brauzer o'qiy olmagan format (masalan HEIC) o'zgarishsiz ketadi.
 */
export async function shrinkPhoto(file: File, maxSide = 1600): Promise<File> {
  if (!file.type.startsWith('image/') || file.type === 'image/heic') return file
  try {
    const bitmap = await createImageBitmap(file)
    const scale = Math.min(1, maxSide / Math.max(bitmap.width, bitmap.height))
    if (scale === 1 && file.size < 1_500_000) {
      bitmap.close()
      return file
    }
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(bitmap.width * scale)
    canvas.height = Math.round(bitmap.height * scale)
    canvas.getContext('2d')?.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
    bitmap.close()
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.85))
    if (!blob) return file
    const name = file.name.replace(/\.[^.]+$/, '') + '.jpg'
    return new File([blob], name, { type: 'image/jpeg' })
  } catch {
    return file
  }
}
