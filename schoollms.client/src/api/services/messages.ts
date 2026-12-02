import * as signalR from '@microsoft/signalr'
import type {
  Broadcast,
  BroadcastDetail,
  ChatMessage,
  MessageClass,
  TelegramParent,
  TelegramStatus,
} from '@/types'
import { api, USE_MOCK } from '../client'
import type { StudentListFilter } from './studentSearch'

/** Xabarlar bo'limi uchun sinflar ro'yxati (o'quvchi soni, ro'yxatdagi ota-onalar, oxirgi xabar) */
export async function getMessageClasses(): Promise<MessageClass[]> {
  if (USE_MOCK) return []
  const { data } = await api.get<MessageClass[]>('/admin/messages/classes')
  return data
}

/**
 * Chat kanali — kalit va ko'rinadigan nom (G-17,
 * docs/modules/students-parity.md §2.1.6).
 *
 * Sinf kanalida `key` sinf NOMI ("5-A"), ya'ni `label` bilan bir xil. O'quv
 * guruhida esa `key` — `grp:<guruh id>`, uni ekranda ko'rsatib bo'lmaydi.
 * Xodimlar kanali — `__xodimlar__`.
 */
export interface ChatChannel {
  key: string
  label: string
  kind: 'class' | 'group' | 'staff'
}

/**
 * Barcha chat kanallari NOMI bilan. O'quv guruhlari ro'yxatda FAQAT cut-over
 * o'chirgichi yoqilganda paydo bo'ladi (§4.3).
 */
export async function getMessageChannels(): Promise<ChatChannel[]> {
  if (USE_MOCK) return []
  const { data } = await api.get<ChatChannel[]>('/admin/messages/channels')
  return data
}

/** Sinf guruh chati xabarlari. since berilsa — shu vaqtdan keyingilar. */
export async function getChat(className: string, since?: string): Promise<ChatMessage[]> {
  if (USE_MOCK) return []
  const { data } = await api.get<ChatMessage[]>(
    `/admin/messages/chat/${encodeURIComponent(className)}`,
    { params: since ? { since } : undefined },
  )
  return data
}

/** Sinf guruh chatiga xabar yuborish (admin sifatida) */
export async function sendChat(className: string, text: string): Promise<ChatMessage> {
  const { data } = await api.post<ChatMessage>(
    `/admin/messages/chat/${encodeURIComponent(className)}`,
    { text },
  )
  return data
}

/** Yuborilgan e'lonlar tarixi (ixtiyoriy sinf bo'yicha) */
export async function getBroadcasts(className?: string): Promise<Broadcast[]> {
  if (USE_MOCK) return []
  const { data } = await api.get<Broadcast[]>('/admin/messages/broadcasts', {
    params: className ? { className } : undefined,
  })
  return data
}

/** Bitta e'lon batafsil — kimga yetdi, kimga yetmadi (2026-10-11). */
export async function getBroadcastDetail(id: string): Promise<BroadcastDetail> {
  const { data } = await api.get<BroadcastDetail>(`/admin/messages/broadcasts/${encodeURIComponent(id)}`)
  return data
}

/** E'lon yuborish so'rovi. Matnda o'rinbosarlar: {fish} {sinf} {qarzdorlik} {balans} {tarkib} {ota-ona} {telefon}. */
export interface SendBroadcastReq {
  /**
   * Qamrov: tanlangan sinf / o'quv guruhi / barcha sinf / tanlangan
   * o'quvchilar / o'quvchilar ro'yxatining JORIY FILTRIGA mos hammasi (S-6,
   * EduSchool'dagi "barcha sahifalar").
   */
  scope: 'class' | 'group' | 'all' | 'selected' | 'filter'
  /** scope === 'class' bo'lganda sinf nomi */
  className?: string
  /**
   * scope === 'group' bo'lganda o'quv guruhi id'si. Guruhni bir nechta sinf
   * boqadi, shuning uchun "sinfga e'lon" uning yarmiga yetmasdi — qamrov
   * guruhning FAOL a'zolari bo'yicha olinadi.
   */
  groupId?: string
  /** Faqat balansi manfiy (qarzdor) o'quvchilar */
  onlyDebtors: boolean
  /** scope === 'selected' bo'lganda tanlangan o'quvchi id'lari */
  studentIds?: string[]
  /**
   * scope === 'filter' bo'lganda — o'quvchilar ro'yxati ekranidagi joriy
   * filtr (`StudentListFilter` bilan AYNAN bir xil maydonlar). Server bu
   * to'plamni `StudentListQuery` orqali AYNAN ekranda ko'rinayotgan qatorlar
   * kabi hisoblaydi — ya'ni "nima ko'ryapman, o'shanga yuboraman".
   */
  filter?: StudentListFilter
  text: string
  /**
   * Rasmlar (2026-10-24) — avval `uploadAdminFile` bilan yuklangan `/uploads/...`
   * URL'lari, 10 tagacha. Rasm bo'lsa matn ixtiyoriy.
   */
  imageUrls?: string[]
}

/** Ota-onalarga Telegram bot orqali e'lon yuborish (har o'quvchiga moslab) */
export async function sendBroadcast(req: SendBroadcastReq): Promise<Broadcast> {
  const { data } = await api.post<Broadcast>('/admin/messages/broadcast', req)
  return data
}

/** Sinf bo'yicha Telegramda ro'yxatdan o'tgan ota-onalar */
export async function getTelegramRegistrations(className?: string): Promise<TelegramParent[]> {
  if (USE_MOCK) return []
  const { data } = await api.get<TelegramParent[]>('/admin/messages/telegram/registrations', {
    params: className ? { className } : undefined,
  })
  return data
}

/** Telegram bot sozlanganmi (token bormi) — admin UIga ko'rsatish uchun */
export async function getTelegramStatus(): Promise<TelegramStatus> {
  if (USE_MOCK) return { configured: false, botUsername: '' }
  const { data } = await api.get<TelegramStatus>('/admin/messages/telegram/status')
  return data
}

/**
 * Har bir kanal uchun oxirgi xabar vaqti — o'qilmagan xabarlarni aniqlash uchun.
 * Qaytadi: { [channelName]: ISO vaqt yoki null (xabari yo'q kanal) }
 */
export async function getAdminLastMessages(): Promise<Record<string, string | null>> {
  if (USE_MOCK) return {}
  const { data } = await api.get<Record<string, string | null>>('/admin/messages/last-messages')
  return data
}

/**
 * Guruh chati uchun real-time SignalR ulanishi. Yangi xabar kelganda onMessage chaqiriladi
 * (foydalanuvchi a'zo bo'lgan BARCHA sinflar bo'yicha — komponent kerakli sinfni filtrlaydi).
 * Mock rejimida null qaytaradi.
 */
export function connectChat(onMessage: (m: ChatMessage) => void): signalR.HubConnection | null {
  if (USE_MOCK) return null
  const conn = new signalR.HubConnectionBuilder()
    .withUrl('/hubs/chat', { accessTokenFactory: () => localStorage.getItem('token') ?? '' })
    .withAutomaticReconnect()
    .build()
  conn.on('message', (m: ChatMessage) => onMessage(m))
  return conn
}
