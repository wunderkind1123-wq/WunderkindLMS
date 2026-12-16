import { api } from '../client'
import type { WeeklyBestApproveResult, WeeklyBestRow } from './weeklyBest'

/**
 * «Oyning eng namunali o'quvchisi» (mijoz, 2026-12-15) — haftalikning egizagi: har sinfdan bitta o'quvchi,
 * Tashakkurnoma ko'rinishi va «Tasdiqlash va yuborish». Server: MonthlyBestController.
 */

export interface MonthlyBestMonth {
  /** Oyning birinchi kuni, "yyyy-MM-dd". */
  monthStart: string
  /** "Dekabr 2026". */
  monthLabel: string
  /** Avto-xabarlardagi «Oyning namunali o'quvchisi» qoidasi yoqilganmi. */
  ruleEnabled: boolean
  rows: WeeklyBestRow[]
}

/** month — oyning istalgan kuni; berilmasa — yakunlangan (o'tgan) oy. */
export async function getMonthlyBest(month?: string): Promise<MonthlyBestMonth> {
  const { data } = await api.get<MonthlyBestMonth>('/admin/monthly-best', { params: month ? { month } : {} })
  return data
}

export async function setMonthlyBest(
  month: string,
  className: string,
  studentId: string | null,
  groupId: string | null = null,
  /** Yo'nalishning avval kiritilgan qatori (almashtirish / o'chirish); null — yangisi (3 tagacha). */
  rowId: string | null = null,
): Promise<void> {
  await api.put('/admin/monthly-best', { month, className, studentId, groupId, rowId })
}

/** Tashakkurnoma rasmi (PNG) — brauzerda ko'rsatish uchun object URL. */
export async function monthlyBestTashakkurnomaUrl(id: string): Promise<string> {
  const { data } = await api.get<Blob>(`/admin/monthly-best/${id}/tashakkurnoma`, { responseType: 'blob' })
  return URL.createObjectURL(data)
}

export async function approveMonthlyBest(month: string): Promise<WeeklyBestApproveResult> {
  const { data } = await api.post<WeeklyBestApproveResult>('/admin/monthly-best/approve', { month })
  return data
}
