/**
 * Avtomatik xabarlar ekranlari uchun umumiy yorliqlar va yordamchilar
 * (qoidalar va "Tarix va statistika" bir xil so'zlarni ishlatsin).
 */
import type { AxiosError } from 'axios'
import type {
  AutoMessageClass,
  AutoMessageLogStatus,
  AutoMessageRule,
  AutoMessageRunStatus,
  AutoMessageSchedule,
  BuiltInAutoMessageKey,
} from '@/api/services/autoMessages'

export const TITLES: Record<BuiltInAutoMessageKey, { title: string; hint: string }> = {
  absence: {
    title: 'Kelmaganlik xabari',
    hint: "Kelmagan o'quvchining ota-onasiga — hamshira belgilagan davomat bo'yicha. Faqat kesish vaqtigacha boshlangan darslar hisoblanadi; davomati to'liq olinmagan sinf o'tkazib yuboriladi. Tugma bilan yuborilganlarga qayta ketmaydi.",
  },
  weekly_report: {
    title: 'Haftalik hisobot (PDF)',
    hint: "Har yakshanba — o'tgan hafta (dushanba–shanba) bo'yicha har bir o'quvchining hisoboti PDF ko'rinishida ota-onasiga: baholar sinf o'rtachasi bilan, davomat, intizom va qisqa xulosa. Matn — PDF ostidagi izoh.",
  },
  monthly_report: {
    title: 'Oylik hisobot (PDF)',
    hint: "Har oy belgilangan kuni — o'tgan kalendar oy (1-kundan oxirgi kungacha) bo'yicha har bir o'quvchining hisoboti PDF ko'rinishida ota-onasiga: baholar, haftalar kesimidagi dinamika (ota-onaga ketgan haftalik hisobotlar bilan bir xil), davomat, intizom va xulosa. Haftalik qoidadan mustaqil. Oyning kuni yakshanbaga to'g'ri kelsa — haftalik hisobotdan kamida 2 soat keyin ketadi.",
  },
  invoice: {
    title: 'Yangi oylik hisob',
    hint: "Oy hisob-fakturasi chiqqach — shu oy summasi va jami to'lanmagan. Hisob hali chiqmagan bo'lsa, keyingi 2 kun ichida qayta urinadi.",
  },
  debt: {
    title: 'Qarz eslatmasi',
    hint: 'Har oy belgilangan kuni — muddati o\'tgan qarzi eng kam summadan ko\'p bo\'lganlarga ("Qarzdorlar" hisobotidagi raqam).',
  },
  birthday: {
    title: "Tug'ilgan kun tabrigi",
    hint: "Tug'ilgan kuni o'quvchining ota-onasiga. 29-fevralda tug'ilganlar boshqa yillari 28-fevralda tabriklanadi.",
  },
  payment: {
    title: "To'lov qabul qilinganda",
    hint: "Kassada to'lov qabul qilinganda chek (PDF) bilan birga. Yoqilsa, chek ostidagi matn shu shablondan olinadi (1024 belgidan uzun bo'lsa — chekdan keyin alohida xabar). O'chiq bo'lsa ham chek doim yuboriladi.",
  },
  paid_on_time: {
    title: "O'z vaqtida to'lov uchun rahmat",
    hint: "Har oy belgilangan kuni (sukut: 11-sana) — shu oy hisobini to'lov muddatigacha (10-sana) to'liq to'lagan va muddati o'tgan boshqa qarzi yo'q o'quvchilarning ota-onalariga. Oldindan to'langan oy ham hisoblanadi.",
  },
  certificate: {
    title: 'Sertifikat',
    hint: "Sertifikatlar bo'limida o'quvchiga sertifikat kiritilib, «Ota-onaga xabar yuborish» belgilansa — sertifikat fayli bilan birga ketadi. O'chiq bo'lsa, sertifikat xabari yuborilmaydi.",
  },
  olympiad_stage: {
    title: "Olimpiada g'olibi (bosqich)",
    hint: "Olimpiada turidagi sertifikat bosqich (tuman, shahar, viloyat, respublika) bilan kiritilib, «Ota-onaga xabar yuborish» belgilansa.",
  },
  olympiad_other: {
    title: "Olimpiada g'olibi (boshqa olimpiada)",
    hint: "Olimpiada turidagi sertifikat bosqichsiz, olimpiada nomi bilan («Yosh fiziklar») kiritilib, «Ota-onaga xabar yuborish» belgilansa.",
  },
  weekly_best: {
    title: "Haftaning namunali o'quvchisi",
    hint: "«Namunali o'quvchilar» oynasida hafta ro'yxati tasdiqlanganda — har o'quvchining ota-onasiga ismi yozilgan Faxriy yorliq rasmi bilan.",
  },
  monthly_best: {
    title: "Oyning namunali o'quvchisi",
    hint: "«Oyning namunalilari» oynasida oy ro'yxati tasdiqlanganda — har o'quvchining ota-onasiga ismi yozilgan Tashakkurnoma rasmi bilan.",
  },
}

export const SCHEDULES: { key: AutoMessageSchedule; label: string }[] = [
  { key: 'once', label: 'Bir marta' },
  { key: 'daily', label: 'Har kuni' },
  { key: 'weekly', label: 'Har hafta' },
  { key: 'monthly', label: 'Har oy' },
]

/** 1 = Dushanba … 7 = Yakshanba (serverdagi bilan bir xil). */
export const WEEK_DAYS = [
  { day: 1, short: 'Du' },
  { day: 2, short: 'Se' },
  { day: 3, short: 'Ch' },
  { day: 4, short: 'Pa' },
  { day: 5, short: 'Ju' },
  { day: 6, short: 'Sh' },
  { day: 7, short: 'Ya' },
]

/** Qoida nomi: asosiy qoidalar — shu fayldagi nom, shablon — xodim yozgan nom. */
export function ruleTitle(rule: Pick<AutoMessageRule, 'key' | 'title'>): string {
  return TITLES[rule.key as BuiltInAutoMessageKey]?.title ?? rule.title ?? rule.key
}

/** Kalit bo'yicha nom — tarix ekrani qoidalar ro'yxatidan qidiradi (o'chirilgan shablon ham bor). */
export function titleOfKey(key: string, rules: AutoMessageRule[] | null): string {
  const rule = rules?.find((r) => r.key === key)
  return rule ? ruleTitle(rule) : (TITLES[key as BuiltInAutoMessageKey]?.title ?? key)
}

/** Shablon kartasidagi izoh: qachon va kimga ketadi. */
export function templateHint(rule: AutoMessageRule, classes: AutoMessageClass[]): string {
  const when =
    rule.schedule === 'once'
      ? `Bir marta — ${rule.sendDate ? fmtPeriod(rule.sendDate) : '—'}`
      : rule.schedule === 'weekly'
        ? `Har hafta — ${WEEK_DAYS.filter((d) => rule.weekDays?.includes(d.day)).map((d) => d.short).join(', ')}`
        : rule.schedule === 'monthly'
          ? `Har oyning ${rule.dayOfMonth}-kuni`
          : 'Har kuni'
  const ids = rule.classIds ?? []
  const audience = rule.audience ?? (ids.length > 0 ? 'class' : 'all')
  const who =
    audience === 'group'
      ? "guruh a'zolarining ota-onalariga"
      : audience === 'selected'
        ? `tanlangan ${rule.studentIds?.length ?? 0} o'quvchining ota-onalariga`
        : audience === 'class'
          ? `${classes.filter((c) => ids.includes(c.id)).map((c) => c.name).join(', ') || 'tanlangan sinf'} ota-onalariga`
          : 'barcha ota-onalarga'
  const debtors = rule.onlyDebtors && audience !== 'selected' ? ' (faqat qarzdorlar)' : ''
  return `${when}, ${who}${debtors}. Siz yaratgan shablon.`
}

export const LOG_STATUS: Record<AutoMessageLogStatus, { label: string; cls: string }> = {
  scheduled: { label: 'Rejalashtirilgan', cls: 'bg-sky-50 text-sky-700' },
  pending_approval: { label: 'Tasdiq kutmoqda', cls: 'bg-amber-50 text-amber-700' },
  sent: { label: 'Yuborildi', cls: 'bg-emerald-50 text-emerald-700' },
  failed: { label: 'Xatolik', cls: 'bg-red-50 text-red-700' },
  no_telegram: { label: "Xatolik · Telegram yo'q", cls: 'bg-slate-100 text-slate-500' },
  cancelled: { label: "To'xtatilgan", cls: 'bg-slate-100 text-slate-500 line-through decoration-slate-300' },
}

export const RUN_STATUS: Record<AutoMessageRunStatus, { label: string; cls: string }> = {
  scheduled: { label: 'Rejalashtirilgan', cls: 'bg-sky-50 text-sky-700' },
  pending_approval: { label: 'Tasdiq kutmoqda', cls: 'bg-amber-50 text-amber-700' },
  sending: { label: 'Yuborilmoqda', cls: 'bg-brand-50 text-brand-700' },
  done: { label: 'Yuborildi', cls: 'bg-emerald-50 text-emerald-700' },
  cancelled: { label: "To'xtatilgan", cls: 'bg-slate-100 text-slate-500' },
}

export function errorText(err: unknown, fallback: string): string {
  return (err as AxiosError<{ message?: string }>)?.response?.data?.message ?? fallback
}

export function fmtDateTime(iso: string | null): string {
  if (!iso) return '—'
  return new Date(iso).toLocaleString('uz-UZ', {
    timeZone: 'Asia/Tashkent', day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit',
  })
}

/** "yyyy-MM-dd" — Toshkent vaqti bilan, `daysAgo` kun oldin. */
export function isoDay(daysAgo = 0): string {
  return new Date(Date.now() - daysAgo * 86_400_000).toLocaleDateString('en-CA', { timeZone: 'Asia/Tashkent' })
}

/** "2026-10-13" → "13.10.2026", "2026-10" → "10.2026". */
export function fmtPeriod(period: string): string {
  const [y, m, d] = period.split('-')
  return d ? `${d}.${m}.${y}` : `${m}.${y}`
}
