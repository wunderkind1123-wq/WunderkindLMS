import type {
  AbsenceReason,
  BellSchedule,
  BellSchedulesOverview,
  LessonTime,
  QuarterPeriod,
  SaveBellScheduleInput,
  SchoolSettings,
} from '@/types'
import { delay } from '@/lib/utils'
import { api, USE_MOCK } from '../client'
import { settingsMock } from '../mock/settings'

export async function getSettings(): Promise<SchoolSettings> {
  if (USE_MOCK) {
    await delay()
    return settingsMock
  }
  const { data } = await api.get<SchoolSettings>('/admin/settings')
  return data
}

export async function saveQuarters(quarters: QuarterPeriod[]): Promise<void> {
  if (USE_MOCK) {
    await delay(250)
    return
  }
  await api.put('/admin/settings/quarters', { quarters })
}

export async function saveLessonTimes(lessonTimes: LessonTime[]): Promise<void> {
  if (USE_MOCK) {
    await delay(250)
    return
  }
  await api.put('/admin/settings/lesson-times', { lessonTimes })
}

/* ---------- Alohida qo'ng'iroq jadvallari (2026-10-11) ---------- */

export async function getBellSchedules(): Promise<BellSchedulesOverview> {
  if (USE_MOCK) {
    await delay()
    return { default: settingsMock.lessonTimes, schedules: [], owners: [] }
  }
  const { data } = await api.get<BellSchedulesOverview>('/admin/settings/bell-schedules')
  return data
}

/** `id` bo'lmasa — yangi jadval. */
export async function saveBellSchedule(id: string | null, input: SaveBellScheduleInput): Promise<BellSchedule> {
  if (USE_MOCK) {
    await delay(250)
    return { id: id ?? crypto.randomUUID(), ...input }
  }
  const { data } = id
    ? await api.put<BellSchedule>(`/admin/settings/bell-schedules/${id}`, input)
    : await api.post<BellSchedule>('/admin/settings/bell-schedules', input)
  return data
}

export async function deleteBellSchedule(id: string): Promise<void> {
  if (USE_MOCK) {
    await delay(250)
    return
  }
  await api.delete(`/admin/settings/bell-schedules/${id}`)
}

export async function saveAbsenceReasons(
  absenceReasons: AbsenceReason[],
  leaderboardExcusedDays?: number,
): Promise<void> {
  if (USE_MOCK) {
    await delay(250)
    return
  }
  await api.put('/admin/settings/absence-reasons', { absenceReasons, leaderboardExcusedDays })
}

/* ---------- Maktab ma'lumotlari ---------- */

export interface SchoolInfo {
  name: string
  director: string
  phone: string
  email: string
  address: string
  region: string
  district: string
}

const emptySchoolInfo: SchoolInfo = {
  name: '',
  director: '',
  phone: '',
  email: '',
  address: '',
  region: '',
  district: '',
}

export async function getSchoolInfo(): Promise<SchoolInfo> {
  if (USE_MOCK) {
    await delay()
    return emptySchoolInfo
  }
  const { data } = await api.get<SchoolInfo>('/admin/settings/school')
  return data
}

export async function saveSchoolInfo(info: SchoolInfo): Promise<void> {
  if (USE_MOCK) {
    await delay(250)
    return
  }
  await api.put('/admin/settings/school', info)
}

/* ---------- Umumiy qoidalar (§5.5 — to'rtta bayroq) ---------- */

/**
 * Har biri ANIQ bir joyda ishlaydi, shunchaki ko'rinib turgan tugma emas:
 * arxivlash qoidasi, jurnaldagi ikkita darvoza va ota-ona kabineti.
 * Endpoint faqat admin/superadmin uchun ochiq (xodim 403 oladi).
 */
export interface GeneralSettings {
  /** Qarzi bor o'quvchini arxivlash taqiqlanadi (superadmin chetlab o'ta oladi). */
  archiveOnlyNonDebtorStudents: boolean
  /** Jurnalda davomat sababi majburiy. */
  makeAttendanceReasonRequired: boolean
  /** Baholarsiz darsni yopib bo'lmaydi. */
  isStudentGradeRequired: boolean
  /** Ota-ona kabinetida o'zlashtirish (baholar) ko'rinadimi. */
  showLearningProgressInParentDashboard: boolean
  /**
   * Teachers mark pupils' attendance in their journal (2026-10-15, default false — the nurse does).
   * The server leaves it unchanged when a save omits it.
   */
  teachersMarkAttendance: boolean
}

export async function getGeneralSettings(): Promise<GeneralSettings> {
  const { data } = await api.get<GeneralSettings>('/admin/settings/general')
  return data
}

export async function saveGeneralSettings(flags: GeneralSettings): Promise<GeneralSettings> {
  const { data } = await api.put<GeneralSettings>('/admin/settings/general', flags)
  return data
}

/* ---------- Telegram bot sozlamasi ---------- */

export interface TelegramConfig {
  /** Server tokenni QAYTARMAYDI (2026-10-13, token o'g'irlandi) — har doim bo'sh. */
  botToken: string
  /** Saqlangan tokenning belgisi: bot id va oxirgi 3 belgi ("8364493267:…a0E"); token yo'q — bo'sh. */
  tokenHint?: string
  botUsername: string
  /** Bot ko'rsatiladigan nomi (masalan "Maktab LMS Bot") */
  botName: string
  /** Token bo'sh emasligini bildiradi (bot ishlashga tayyor) */
  configured: boolean
}

export async function getTelegramSettings(): Promise<TelegramConfig> {
  if (USE_MOCK) {
    await delay()
    return { botToken: '', botUsername: '', botName: '', configured: false }
  }
  const { data } = await api.get<TelegramConfig>('/admin/settings/telegram')
  return data
}

export async function saveTelegramSettings(cfg: {
  botToken: string
  botUsername: string
  botName: string
}): Promise<TelegramConfig> {
  if (USE_MOCK) {
    await delay(250)
    return { ...cfg, configured: !!cfg.botToken.trim() }
  }
  const { data } = await api.put<TelegramConfig>('/admin/settings/telegram', cfg)
  return data
}

/* ---------- Turniket / FaceID integratsiyasi ---------- */

export interface TeacherDeviceMap {
  teacherId: string
  fullName: string
  deviceUserId: string
}

export interface TurnstileConfig {
  enabled: boolean
  vendor: string
  host: string
  port: number
  username: string
  /** Parol saqlanganmi (parolning o'zi qaytmaydi) */
  hasPassword: boolean
  /** Ish boshlanish vaqti "HH:mm" */
  workStartTime: string
  /** Kechikishga yo'l qo'yiladigan daqiqalar */
  lateGraceMinutes: number
  /** Oxirgi sinxronlash (ISO) */
  lastSync: string
  teachers: TeacherDeviceMap[]
}

export interface SaveTurnstilePayload {
  enabled: boolean
  vendor: string
  host: string
  port: number
  username: string
  /** Bo'sh = o'zgartirilmaydi (eski parol saqlanadi) */
  password?: string
  workStartTime: string
  lateGraceMinutes: number
  teachers: TeacherDeviceMap[]
}

export async function getTurnstileSettings(): Promise<TurnstileConfig> {
  const { data } = await api.get<TurnstileConfig>('/admin/settings/turnstile')
  return data
}

export async function saveTurnstileSettings(payload: SaveTurnstilePayload): Promise<TurnstileConfig> {
  const { data } = await api.put<TurnstileConfig>('/admin/settings/turnstile', payload)
  return data
}

/* ---------- GPS (avtobus kuzatuvi) integratsiyasi ---------- */

export interface GpsConfig {
  enabled: boolean
  ingestToken: string
  onlineMinutes: number
  stopRadiusM: number
  stopMinMinutes: number
  busCount: number
}

export interface SaveGpsPayload {
  enabled: boolean
  ingestToken?: string
  onlineMinutes: number
  stopRadiusM: number
  stopMinMinutes: number
}

export async function getGpsSettings(): Promise<GpsConfig> {
  const { data } = await api.get<GpsConfig>('/admin/settings/gps')
  return data
}

export async function saveGpsSettings(payload: SaveGpsPayload): Promise<GpsConfig> {
  const { data } = await api.put<GpsConfig>('/admin/settings/gps', payload)
  return data
}

/* ---------- Kamera (videokuzatuv) integratsiyasi ---------- */

export interface CameraConfig {
  enabled: boolean
  cameraCount: number
}

export async function getCameraSettings(): Promise<CameraConfig> {
  const { data } = await api.get<CameraConfig>('/admin/settings/cameras')
  return data
}

export async function saveCameraSettings(payload: { enabled: boolean }): Promise<CameraConfig> {
  const { data } = await api.put<CameraConfig>('/admin/settings/cameras', payload)
  return data
}

/* ---------- Shartnoma raqamlash qoidasi (K-6) ---------- */

/**
 * `auto` — raqamni tizim o'zi generatsiya qiladi (forma maydoni faqat o'qish uchun).
 * `manual` — xodim o'zi kiritadi; unikallik SERVERDA (baza qisman unikal indeksi +
 * ilova tekshiruvi) ta'minlanadi, faqat formada emas.
 */
export type ContractNumberMode = 'auto' | 'manual'

export interface ContractNumberSettings {
  numberMode: ContractNumberMode
}

export async function getContractNumberSettings(): Promise<ContractNumberSettings> {
  const { data } = await api.get<ContractNumberSettings>('/admin/settings/contracts')
  return data
}

export async function saveContractNumberSettings(
  numberMode: ContractNumberMode,
): Promise<ContractNumberSettings> {
  const { data } = await api.put<ContractNumberSettings>('/admin/settings/contracts', { numberMode })
  return data
}

/** Maktab nomi (brending — barcha rollar uchun) */
export async function getSchoolName(): Promise<string> {
  if (USE_MOCK) {
    await delay()
    return ''
  }
  const { data } = await api.get<{ name: string }>('/school')
  return data.name
}
