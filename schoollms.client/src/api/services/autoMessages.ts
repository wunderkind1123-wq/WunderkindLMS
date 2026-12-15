/**
 * Avtomatik Telegram xabarlari — ota-onalarga qoida bo'yicha (docs/modules/auto-messages.md,
 * 2026-10-13). Har qoida alohida yoqiladi; har biri sukut bo'yicha O'CHIQ.
 * 2026-10-15: yuborishlar (rejalashtirilgan / tasdiq kutmoqda / yuborildi / to'xtatilgan),
 * tasdiqlash, yetkazish jurnali (sahifalab, Excel) va statistika; to'lov qoidasi.
 * 2026-10-25: qoidaga rasm (10 tagacha) — matn rasm ostida ketadi; to'lov qoidasidan tashqari.
 * 2026-10-26: xodim o'zi shablon yaratadi (kalit "c_…") — faqat taqvim bo'yicha: bir marta, har kuni,
 * haftaning tanlangan kunlari yoki har oy; hamma o'quvchilarga yoki tanlangan sinflarga.
 */
import { api, USE_MOCK } from '../client'

/** Asosiy qoidalar; xodim yaratgan shablon kaliti — "c_" va 8 belgi. */
export type BuiltInAutoMessageKey =
  | 'absence' | 'weekly_report' | 'monthly_report' | 'invoice' | 'debt' | 'birthday' | 'payment'
  | 'paid_on_time' | 'certificate' | 'olympiad_stage' | 'olympiad_other' | 'weekly_best' | 'monthly_best'
export type AutoMessageKey = BuiltInAutoMessageKey | `c_${string}`

export type AutoMessageSchedule = 'once' | 'daily' | 'weekly' | 'monthly'

/** E'londagi "Kimga yuborish" bilan bir xil. */
export type AutoMessageAudience = 'all' | 'class' | 'group' | 'selected'

export interface AutoMessageClass {
  id: string
  name: string
  grade: number
}

export interface AutoMessageToken {
  token: string
  meaning: string
  /** Mijozning so'zi: "Ism", "Sana", "Vaqt", "To'lov summasi". */
  label: string | null
}

export interface AutoMessageRule {
  key: AutoMessageKey
  enabled: boolean
  sendTime: string
  dayOfMonth: number
  minAmount: number
  text: string
  monthly: boolean
  tokens: AutoMessageToken[]
  defaultText: string
  lastPeriod: string | null
  lastRunAt: string | null
  lastSent: number
  lastFailed: number
  lastNoTelegram: number
  updatedAt: string
  updatedByName: string | null
  requiresApproval: boolean
  cutoffTime: string | null
  /** To'lov qoidasi: chek bilan birga ketadi, o'z vaqti yo'q. */
  eventDriven: boolean
  /** Xabar bilan ketadigan rasmlar (`/uploads/…`); bo'sh — faqat matn. */
  imageUrls?: string[] | null
  /** Xodim yaratgan shablon; quyidagi maydonlar faqat unda to'ladi. */
  custom?: boolean
  title?: string | null
  schedule?: AutoMessageSchedule | null
  /** Bir marta: "yyyy-MM-dd". */
  sendDate?: string | null
  /** Har hafta: 1 = Dushanba … 7 = Yakshanba. */
  weekDays?: number[] | null
  /** Kimga — e'londagi kabi: barcha ota-onalar, sinf, guruh yoki tanlab. */
  audience?: AutoMessageAudience | null
  /** "Sinf bo'yicha": sinflar id'si. */
  classIds?: string[] | null
  /** "Guruh bo'yicha": o'quv guruhi id'si. */
  groupId?: string | null
  /** "Tanlab": o'quvchilar id'si. */
  studentIds?: string[] | null
  /** Faqat qarzdorlar ("Tanlab"da emas). */
  onlyDebtors?: boolean
  /** O'chirilgan shablon — faqat tarixda nomi ko'rinishi uchun keladi. */
  archived?: boolean
  /** Hisobot qoidalari: "Ma'muriyatga ham yuborish" — sinf bo'yicha ZIP `reportsCopy` kalitli xodimlarga. */
  copyToStaff?: boolean
}

export interface SaveAutoMessageRule {
  enabled: boolean
  sendTime: string
  dayOfMonth: number
  minAmount: number
  text: string
  requiresApproval?: boolean
  cutoffTime?: string | null
  /** Berilmasa — o'zgarmaydi; bo'sh ro'yxat — rasmsiz. To'lov qoidasida e'tiborga olinmaydi. */
  imageUrls?: string[]
  /** Faqat shablonda; berilmasa — o'zgarmaydi. */
  title?: string
  schedule?: AutoMessageSchedule
  sendDate?: string | null
  weekDays?: number[]
  audience?: AutoMessageAudience
  classIds?: string[]
  groupId?: string | null
  studentIds?: string[]
  onlyDebtors?: boolean
  /** Faqat hisobot qoidalarida; berilmasa — o'zgarmaydi. */
  copyToStaff?: boolean
}

export interface AutoMessagePreview {
  key: AutoMessageKey
  period: string
  pupils: number
  withTelegram: number
  alreadySent: number
  sample: string | null
  sampleFor: string | null
}

export type AutoMessageLogStatus = 'scheduled' | 'pending_approval' | 'sent' | 'failed' | 'no_telegram' | 'cancelled'
export type AutoMessageRunStatus = 'scheduled' | 'pending_approval' | 'sending' | 'done' | 'cancelled'

export interface AutoMessageLogRow {
  id: string
  ruleKey: AutoMessageKey
  period: string
  studentId: string
  fullName: string
  className: string
  chatId: number | null
  parentName: string | null
  status: AutoMessageLogStatus
  text: string
  at: string
  runId: string | null
  refId: string | null
  source: 'auto' | 'manual'
  sentByName: string | null
  attempts: number
  error: string | null
  plannedAt: string | null
}

export interface AutoMessageLogPage {
  total: number
  page: number
  pageSize: number
  rows: AutoMessageLogRow[]
}

export interface AutoMessageLogFilters {
  rule?: string
  from?: string
  to?: string
  status?: string
  source?: string
  q?: string
  runId?: string
}

export interface AutoMessageRun {
  id: string
  ruleKey: AutoMessageKey
  period: string
  status: AutoMessageRunStatus
  plannedAt: string
  pupils: number
  sent: number
  failed: number
  noTelegram: number
  pending: number
  cancelled: number
  note: string | null
  approvedByName: string | null
  approvedAt: string | null
  cancelledByName: string | null
  cancelledAt: string | null
  startedAt: string | null
  finishedAt: string | null
  /** Yuborish tayyorlangandagi qoida rasmlari — aynan shular ketadi. */
  imageUrls?: string[] | null
}

export interface AutoMessageStatsCell {
  day: string
  ruleKey: AutoMessageKey
  status: AutoMessageLogStatus
  count: number
}

export interface AutoMessageStats {
  from: string
  to: string
  totals: Partial<Record<AutoMessageLogStatus, number>>
  byRule: AutoMessageStatsCell[]
  cells: AutoMessageStatsCell[]
}

export async function getAutoMessageRules(): Promise<AutoMessageRule[]> {
  const { data } = await api.get<AutoMessageRule[]>('/admin/auto-messages')
  return data
}

export async function saveAutoMessageRule(key: AutoMessageKey, body: SaveAutoMessageRule): Promise<AutoMessageRule> {
  const { data } = await api.put<AutoMessageRule>(`/admin/auto-messages/${key}`, body)
  return data
}

export async function createAutoMessageRule(body: SaveAutoMessageRule): Promise<AutoMessageRule> {
  const { data } = await api.post<AutoMessageRule>('/admin/auto-messages', body)
  return data
}

/** Shablonni o'chiradi (tarixi saqlanadi). Asosiy qoidalar o'chirilmaydi. */
export async function deleteAutoMessageRule(key: AutoMessageKey): Promise<void> {
  await api.delete(`/admin/auto-messages/${key}`)
}

export async function getAutoMessageClasses(): Promise<AutoMessageClass[]> {
  const { data } = await api.get<AutoMessageClass[]>('/admin/auto-messages/classes')
  return data
}

export async function previewAutoMessage(key: AutoMessageKey, text?: string): Promise<AutoMessagePreview> {
  const { data } = await api.post<AutoMessagePreview>(`/admin/auto-messages/${key}/preview`, { text: text ?? null })
  return data
}

/** «Menga sinov yuborish» — qoida xabari faqat tugmani bosgan xodimning Telegramiga (ota-onalarga emas). */
export async function testSendAutoMessage(key: AutoMessageKey, text?: string): Promise<{ sent: number; report: boolean }> {
  const { data } = await api.post<{ sent: number; report: boolean }>(`/admin/auto-messages/${key}/test-send`, {
    text: text ?? null,
  })
  return data
}

export async function getAutoMessageLog(params: {
  rule?: string
  from?: string
  to?: string
  status?: string
}): Promise<AutoMessageLogRow[]> {
  const { data } = await api.get<AutoMessageLogRow[]>('/admin/auto-messages/log', { params })
  return data
}

function clean(filters: AutoMessageLogFilters) {
  return {
    rule: filters.rule || undefined,
    from: filters.from || undefined,
    to: filters.to || undefined,
    status: filters.status || undefined,
    source: filters.source || undefined,
    q: filters.q?.trim() || undefined,
    runId: filters.runId || undefined,
  }
}

export async function getAutoMessageLogPage(
  filters: AutoMessageLogFilters,
  page: number,
  pageSize: number,
): Promise<AutoMessageLogPage> {
  const { data } = await api.get<AutoMessageLogPage>('/admin/auto-messages/log/paged', {
    params: { ...clean(filters), page, pageSize },
  })
  return data
}

/** Jurnalni Excel (.xlsx) ga yuklab oladi — ekrandagi filtrlar bilan bir xil qatorlar. */
export async function downloadAutoMessageLog(filters: AutoMessageLogFilters): Promise<void> {
  if (USE_MOCK) {
    alert('Eksport faqat real serverda ishlaydi (VITE_USE_MOCK=false).')
    return
  }
  const res = await api.get('/admin/auto-messages/log/export', { params: clean(filters), responseType: 'blob' })
  const url = URL.createObjectURL(res.data as Blob)
  const a = document.createElement('a')
  a.href = url
  const cd = (res.headers['content-disposition'] as string | undefined) ?? ''
  const m = cd.match(/filename="?([^";]+)"?/)
  a.download = m?.[1] ?? `avto-xabarlar_${new Date().toISOString().slice(0, 10)}.xlsx`
  document.body.appendChild(a)
  a.click()
  a.remove()
  URL.revokeObjectURL(url)
}

/**
 * Bitta o'quvchining haftalik hisoboti (PDF) — qoidani yoqishdan oldin ko'rish uchun, hech kimga yubormaydi.
 * `date` — haftaning istalgan kuni (yakshanba — tugagan hafta); bo'sh — bugun. `studentId` bo'sh — birinchi o'quvchi.
 */
export async function downloadWeeklyReportSample(params: { studentId?: string; date?: string } = {}): Promise<void> {
  if (USE_MOCK) {
    alert('Namuna PDF faqat real serverda ishlaydi (VITE_USE_MOCK=false).')
    return
  }
  const res = await api.get('/admin/auto-messages/weekly-report/sample', {
    params: { studentId: params.studentId || undefined, date: params.date || undefined },
    responseType: 'blob',
  })
  // Yuklab olinadi (so'rovdan keyingi window.open'ni brauzer bloklaydi).
  const url = URL.createObjectURL(new Blob([res.data as Blob], { type: 'application/pdf' }))
  const a = document.createElement('a')
  a.href = url
  const cd = (res.headers['content-disposition'] as string | undefined) ?? ''
  const m = cd.match(/filename="?([^";]+)"?/)
  a.download = m?.[1] ?? 'Haftalik_hisobot.pdf'
  document.body.appendChild(a)
  a.click()
  a.remove()
  URL.revokeObjectURL(url)
}

/**
 * Bitta o'quvchining oylik hisoboti (PDF) — qoida yuboradigan hujjatning aynan o'zi, hech kimga yubormaydi
 * (TZ, 2026-11-17). `month` — hisobot oyi "yyyy-MM"; bo'sh — o'tgan oy. `studentId` bo'sh — birinchi o'quvchi.
 */
export async function downloadMonthlyReportSample(params: { studentId?: string; month?: string } = {}): Promise<void> {
  if (USE_MOCK) {
    alert('Namuna PDF faqat real serverda ishlaydi (VITE_USE_MOCK=false).')
    return
  }
  const res = await api.get('/admin/auto-messages/monthly-report/sample', {
    params: { studentId: params.studentId || undefined, month: params.month || undefined },
    responseType: 'blob',
  })
  const url = URL.createObjectURL(new Blob([res.data as Blob], { type: 'application/pdf' }))
  const a = document.createElement('a')
  a.href = url
  const cd = (res.headers['content-disposition'] as string | undefined) ?? ''
  const m = cd.match(/filename="?([^";]+)"?/)
  a.download = m?.[1] ?? 'Oylik_hisobot.pdf'
  document.body.appendChild(a)
  a.click()
  a.remove()
  URL.revokeObjectURL(url)
}

/** Hisobotlar nusxasi hozir nechta Telegram chatga boradi (`reportsCopy` kaliti borlar). */
export async function getReportCopyRecipients(): Promise<number> {
  if (USE_MOCK) return 0
  const { data } = await api.get<{ chats: number }>('/admin/auto-messages/report-copy/recipients')
  return data.chats
}

export async function getAutoMessageRuns(params: {
  from?: string
  to?: string
  rule?: string
  status?: string
}): Promise<AutoMessageRun[]> {
  const { data } = await api.get<AutoMessageRun[]>('/admin/auto-messages/runs', {
    params: {
      from: params.from || undefined,
      to: params.to || undefined,
      rule: params.rule || undefined,
      status: params.status || undefined,
    },
  })
  return data
}

export async function approveAutoMessageRun(id: string): Promise<AutoMessageRun> {
  const { data } = await api.post<AutoMessageRun>(`/admin/auto-messages/runs/${id}/approve`, {})
  return data
}

export async function cancelAutoMessageRun(id: string): Promise<AutoMessageRun> {
  const { data } = await api.post<AutoMessageRun>(`/admin/auto-messages/runs/${id}/cancel`, {})
  return data
}

export async function excludeFromAutoMessageRun(id: string, studentId: string): Promise<AutoMessageRun> {
  const { data } = await api.post<AutoMessageRun>(`/admin/auto-messages/runs/${id}/exclude`, { studentId })
  return data
}

export async function getAutoMessageStats(from: string, to: string): Promise<AutoMessageStats> {
  const { data } = await api.get<AutoMessageStats>('/admin/auto-messages/stats', { params: { from, to } })
  return data
}
