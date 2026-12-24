import type { ObservationKind } from '@/api/services/teacherObservations'

/** Server ruxsat kaliti (Boshqaruv → Rollar), `TeacherObservationAccess.PermissionKey`. */
export const OBSERVATION_KEY = 'teacherObservations'

/** Ruxsat: to'liq kalit — yozadi; `:view` — faqat o'qiydi. Admin/superadmin (ro'yxatsiz) — hammasi. */
export function canWriteObservations(user: { permissions?: string[] } | null): boolean {
  return !!user && (!user.permissions || user.permissions.includes(OBSERVATION_KEY))
}

const pad = (n: number) => String(n).padStart(2, '0')

/** Mahalliy sana "yyyy-MM-dd". */
export const isoDay = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
export const todayIso = () => isoDay(new Date())
export const nowTime = () => {
  const d = new Date()
  return `${pad(d.getHours())}:${pad(d.getMinutes())}`
}

export const KIND_GROUPS: { kind: ObservationKind; label: string }[] = [
  { kind: 'negative', label: 'Kamchilik' },
  { kind: 'positive', label: 'Ijobiy' },
  { kind: 'neutral', label: 'Boshqa' },
]

/** Toifa yorlig'i (ro'yxatda). */
export const KIND_BADGE: Record<ObservationKind, string> = {
  negative: 'bg-red-50 text-red-700 ring-red-200',
  positive: 'bg-emerald-50 text-emerald-700 ring-emerald-200',
  neutral: 'bg-slate-100 text-slate-700 ring-slate-200',
}
