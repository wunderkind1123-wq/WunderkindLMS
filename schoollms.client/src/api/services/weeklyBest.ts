import { api } from '../client'

/**
 * «Haftaning eng namunali o'quvchisi» (mijoz, 2026-12-10) — har sinfdan bitta o'quvchi, Faxriy yorliq
 * ko'rinishi va «Tasdiqlash va yuborish». Server: WeeklyBestController.
 */

export interface WeeklyBestRow {
  /** null — bu sinfga hali o'quvchi kiritilmagan. */
  id: string | null
  /** Sinf qatorida — sinf; yo'nalish qatorida — tanlangan o'quvchining sinfi ("" — tanlanmagan). */
  className: string
  /** 9–11 (2026-12-16): yo'nalish qatori — study_groups.id; null — sinf qatori. */
  groupId: string | null
  /** Ekrandagi nomi: sinf yoki yo'nalish. */
  label: string
  /** Yo'nalish qatorida tanlash mumkin bo'lgan o'quvchilar; sinf qatorida null. */
  candidates: { id: string; fullName: string; className: string }[] | null
  studentId: string | null
  studentName: string | null
  /** Tasdiqlangan = yuborilgan; endi o'zgartirib bo'lmaydi. */
  approved: boolean
  approvedAt: string | null
  sent: number
  failed: number
  noTelegram: number
}

export interface WeeklyBestWeek {
  /** Haftaning dushanbasi, "yyyy-MM-dd". */
  weekStart: string
  weekLabel: string
  /** Avto-xabarlardagi «Haftaning namunali o'quvchisi» qoidasi yoqilganmi. */
  ruleEnabled: boolean
  rows: WeeklyBestRow[]
}

export interface WeeklyBestApproveResult {
  pupils: number
  sent: number
  failed: number
  noTelegram: number
}

export async function getWeeklyBest(week?: string): Promise<WeeklyBestWeek> {
  const { data } = await api.get<WeeklyBestWeek>('/admin/weekly-best', { params: week ? { week } : {} })
  return data
}

export async function setWeeklyBest(
  week: string,
  className: string,
  studentId: string | null,
  groupId: string | null = null,
  /** Yo'nalishning avval kiritilgan qatori (almashtirish / o'chirish); null — yangisi (3 tagacha). */
  rowId: string | null = null,
): Promise<void> {
  await api.put('/admin/weekly-best', { week, className, studentId, groupId, rowId })
}

/** Yorliq rasmi (PNG) — brauzerda ko'rsatish uchun object URL. */
export async function weeklyBestYorliqUrl(id: string): Promise<string> {
  const { data } = await api.get<Blob>(`/admin/weekly-best/${id}/yorliq`, { responseType: 'blob' })
  return URL.createObjectURL(data)
}

export async function approveWeeklyBest(week: string): Promise<WeeklyBestApproveResult> {
  const { data } = await api.post<WeeklyBestApproveResult>('/admin/weekly-best/approve', { week })
  return data
}
