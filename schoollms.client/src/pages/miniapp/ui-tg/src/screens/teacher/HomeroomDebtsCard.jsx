/**
 * SINFIM — sinf rahbarining o'quvchilari va ularning qarzi (mijoz, 2026-10-12: "o'qituvchi sinf
 * rahbar ham bo'lsa ... o'zini rahbarligidagi guruh yoki sinfini ko'radimi asosan qarzdorliklar uchun").
 *
 *   HomeroomDebtsCard  — "Bugun" dagi karta: qarzdorlar soni va eng ko'p kechikkan uchtasi.
 *   HomeroomDebtsSheet — butun ekran: qarzdorlar (yoki hamma) ro'yxati — to'lanmagan oylar va
 *                        ota-ona telefoni (eslatish uchun bosib qo'ng'iroq qilinadi). Sinf / guruh
 *                        bo'yicha filtr va Excel (2026-10-12): Telegram ichida fayl bot orqali
 *                        o'qituvchining o'z chatiga keladi, brauzerda — to'g'ridan-to'g'ri yuklanadi.
 *
 *   PupilView          — o'quvchi bosilsa (2026-10-29: "sinf rahbari ota-ona bilan bog'lanib
 *                        aniqlashtirib izoh yozishi kerak"): qarzdorligi, telefon, izoh yozish va tarix.
 *                        Admin'dagi "Moliya → Qarzdorlar → Izoh" bilan BITTA tarix. 2026-11-04 dan
 *                        boshqa ustozlar qo'ygan baholar va ballar ham shu yerda (PupilProgressCards).
 *
 * Faqat rahbarga: rahbarligi yo'q o'qituvchida karta umuman chizilmaydi (server ham bo'sh
 * ro'yxat qaytaradi). To'lov va chegirmalar bu yerda yo'q — faqat ko'rish va izoh. Raqamlar admin'dagi
 * "Qarzdorlar" hisoboti bilan bir xil (`GET /api/teacher/homeroom/debts`).
 *
 * SUMMA YO'Q (mijoz, 2026-10-30: "sinf rahbarlarida o'quvchi qarzdorligi summasi ko'rinmasin, faqat
 * qarzdor bo'lib ko'rinsin"): server summani umuman yubormaydi — faqat qarzdor / qarzi yo'q va oylar.
 */
import { useCallback, useEffect, useRef, useState } from 'react'
import { ChevronRight, FileSpreadsheet, GraduationCap, MessageSquareText, Phone, Users, Wallet, X } from 'lucide-react'
import { Badge, Card, EmptyState, Hero, Row, Segmented, StatGrid } from '../../components/ui'
import { useAsync } from '../../lib/useAsync'
import { teacherApi } from '../../lib/teacherApi'
import { dateTime, monthTitle } from '../../lib/format'
import { haptic, hapticNotify, inTelegram, showBackButton, useKeyboardOpen } from '../../lib/telegram'
import { PupilProgressCards } from './PupilProgressCards'

/** "2026-09-01" → "Sentabr" (shu yil) yoki "Sentabr 2025" (boshqa yil). */
function monthLabel(iso) {
  const [y, m] = String(iso).split('-').map(Number)
  if (!y || !m) return iso
  const label = monthTitle(y, m - 1)
  return y === new Date().getFullYear() ? label.split(' ')[0] : label
}

/** Telefon qo'ng'iroq uchun: faqat raqamlar va boshidagi "+". */
function telHref(phone) {
  const clean = String(phone).replace(/[^\d+]/g, '')
  return clean ? `tel:${clean}` : null
}

export function HomeroomDebtsCard() {
  const q = useAsync(() => teacherApi.homeroomDebts(), [])
  /** Ochilgan ro'yxatning boshlang'ich filtri ('debtors' | 'all'); null — yopiq. */
  const [open, setOpen] = useState(null)
  const d = q.data

  // Rahbarligi yo'q o'qituvchi — karta yo'q (xato bo'lsa ham "Bugun" ekrani buzilmasin).
  if (q.error || (d && d.groups.length === 0)) return null

  const debtors = d ? d.pupils.filter((p) => p.isDebtor) : []
  const openSheet = (filter = 'debtors') => {
    haptic('light')
    setOpen(filter)
  }

  return (
    <>
      <Card
        title={d ? `Sinfim · ${d.groups.join(', ')}` : 'Sinfim'}
        action={
          d && d.pupilCount > 0 ? (
            <button type="button" onClick={() => openSheet('all')} className="shrink-0 text-[14px] font-semibold text-slate-500">
              Barchasi
            </button>
          ) : null
        }
      >
        <div className="pt-1">
          {d && d.pupilCount > 0 && (
            <Row
              lead={<ProgressIcon />}
              title="Baholar va ballar"
              subtitle="O'quvchini tanlang"
              right={<ChevronRight className="h-5 w-5 text-slate-400" />}
              onClick={() => openSheet('all')}
            />
          )}
          {!d ? (
            <p className="px-4 pb-4 text-[14px] text-slate-400">Yuklanmoqda…</p>
          ) : debtors.length === 0 ? (
            <Row
              lead={<DebtIcon clear />}
              title="Qarzdor yo'q"
              subtitle={`${d.pupilCount} ta o'quvchi — hammasi to'lagan`}
              right={d.pupilCount > 0 ? <ChevronRight className="h-5 w-5 text-slate-400" /> : null}
              onClick={d.pupilCount > 0 ? () => openSheet('all') : undefined}
            />
          ) : (
            <>
              <Row
                lead={<DebtIcon />}
                title={`${d.debtorCount} ta qarzdor`}
                subtitle={`${d.pupilCount} ta o'quvchidan`}
                right={<ChevronRight className="h-5 w-5 text-slate-400" />}
                onClick={() => openSheet()}
              />
              {debtors.slice(0, 3).map((p) => (
                <Row
                  key={p.studentId}
                  lead={<Initial name={p.fullName} />}
                  title={p.fullName}
                  subtitle={monthsLine(p)}
                  right={<Badge tone="danger">Qarzdor</Badge>}
                  onClick={() => openSheet()}
                />
              ))}
            </>
          )}
        </div>
      </Card>

      {open && d && (
        <HomeroomDebtsSheet
          initialFilter={open}
          onClose={() => {
            setOpen(null)
            q.reload()
          }}
        />
      )}
    </>
  )
}

export function HomeroomDebtsSheet({ initialFilter = 'debtors', onClose }) {
  const q = useAsync(() => teacherApi.homeroomDebts(), [])
  // Ballar alohida so'rov: yiqilsa ham qarzlar ro'yxati ishlayveradi.
  const scores = useAsync(() => teacherApi.homeroomPupilScores().catch(() => []), [])
  const scoreOf = {}
  for (const s of scores.data ?? []) scoreOf[s.studentId] = s.score
  const [filter, setFilter] = useState(initialFilter)
  /** Sinf yoki guruh nomi; '' — hammasi. */
  const [group, setGroup] = useState('')
  const [excel, setExcel] = useState({ busy: false, note: null, error: null })
  /** Ochilgan o'quvchi (izoh sahifasi); null — ro'yxat. */
  const [selectedId, setSelectedId] = useState(null)
  const keyboardOpen = useKeyboardOpen()

  const back = useCallback(() => (selectedId ? setSelectedId(null) : onClose()), [selectedId, onClose])
  useEffect(() => showBackButton(back), [back])

  const d = q.data
  const selected = d?.pupils.find((p) => p.studentId === selectedId) ?? null
  const manyGroups = (d?.groups.length ?? 0) > 1
  // Hamma raqam tanlangan sinf/guruh bo'yicha — ekran va Excel bir xil narsani ko'rsatsin.
  const inGroup = d ? d.pupils.filter((p) => !group || p.group === group) : []
  const debtors = inGroup.filter((p) => p.isDebtor)
  const broken = inGroup.filter((p) => p.promiseBroken).length
  const shown = filter === 'debtors' ? debtors : inGroup

  const pickGroup = (g) => {
    haptic('light')
    setGroup(g)
    setExcel({ busy: false, note: null, error: null })
  }

  const exportExcel = async () => {
    if (excel.busy) return
    setExcel({ busy: true, note: null, error: null })
    const params = { group: group || undefined, all: filter === 'all' }
    try {
      if (inTelegram) {
        await teacherApi.homeroomDebtsToTelegram(params)
        hapticNotify('success')
        setExcel({ busy: false, note: "Excel fayl Telegram'dagi bot chatingizga yuborildi.", error: null })
      } else {
        await teacherApi.downloadHomeroomDebts(params)
        setExcel({ busy: false, note: null, error: null })
      }
    } catch (e) {
      hapticNotify('error')
      setExcel({ busy: false, note: null, error: e?.message || "Excel faylni olib bo'lmadi" })
    }
  }

  return (
    <div role="dialog" aria-label="Sinfim" className="fixed inset-0 z-40 overflow-y-auto overscroll-contain bg-ground">
      <div className="pb-[calc(24px+var(--tg-safe-bottom))]">
        <Hero
          title={selected ? selected.fullName : 'Sinfim'}
          subtitle={
            selected
              ? selected.group
              : d
                ? `${d.groups.join(', ')} · ${d.pupilCount} ta o'quvchi`
                : undefined
          }
          right={
            <button
              type="button"
              onClick={onClose}
              aria-label="Yopish"
              className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-brand-ink/10 text-brand-ink"
            >
              <X className="h-5 w-5" />
            </button>
          }
        >
          {/* O'tkagich sariq fon uchun chizilgan (Segmented) — shuning uchun Hero ichida. */}
          {d && !selected && (
            <Segmented
              value={filter}
              onChange={setFilter}
              options={[
                { value: 'debtors', label: `Qarzdorlar · ${debtors.length}` },
                { value: 'all', label: `Hammasi · ${inGroup.length}` },
              ]}
            />
          )}
        </Hero>

        {q.loading && !d ? (
          <p className="px-4 py-6 text-center text-[14px] text-slate-500">Yuklanmoqda…</p>
        ) : q.error ? (
          <p className="px-4 py-6 text-center text-[14px] text-red-600">{q.error}</p>
        ) : selected ? (
          <PupilView key={selected.studentId} p={selected} onSaved={() => q.reload()} />
        ) : (
          <>
            {/* Sinf / guruh filtri — bir nechta rahbarlik bo'lsagina (2026-10-12). */}
            {manyGroups && (
              <div className="mt-3 flex gap-2 overflow-x-auto px-4">
                {['', ...d.groups].map((g) => {
                  const count = d.pupils.filter((p) => (!g || p.group === g) && p.isDebtor).length
                  const active = group === g
                  return (
                    <button
                      key={g || 'all'}
                      type="button"
                      onClick={() => pickGroup(g)}
                      className={
                        'shrink-0 rounded-full px-3.5 py-2 text-[14px] font-semibold transition ' +
                        (active ? 'bg-brand-ink text-brand' : 'bg-white text-slate-600')
                      }
                    >
                      {g || 'Barchasi'} · {count}
                    </button>
                  )
                })}
              </div>
            )}

            <StatGrid
              items={[
                { label: 'Qarzdorlar', value: String(debtors.length), note: "o'quvchi" },
                { label: "Qarzi yo'q", value: String(inGroup.length - debtors.length), note: `${inGroup.length} tadan` },
                ...(broken > 0 ? [{ label: "Va'dasi buzilgan", value: String(broken), note: "o'quvchi" }] : []),
              ]}
            />

            <Card>
              {shown.length === 0 ? (
                <EmptyState icon={<Users className="h-9 w-9" />} title="Qarzdor yo'q" note="Hamma o'quvchi to'lagan." />
              ) : (
                shown.map((p) => (
                  <PupilRow
                    key={p.studentId}
                    p={p}
                    score={scoreOf[p.studentId]}
                    showGroup={manyGroups}
                    onOpen={() => {
                      haptic('light')
                      setSelectedId(p.studentId)
                    }}
                  />
                ))
              )}
            </Card>

            {/* Excel — ekrandagi filtr bilan (sinf/guruh, qarzdorlar yoki hammasi). */}
            <div className="mx-4 mt-3">
              <button
                type="button"
                onClick={exportExcel}
                disabled={excel.busy || shown.length === 0}
                className="flex w-full items-center justify-center gap-2 rounded-card bg-white px-4 py-3.5 text-[15px] font-semibold text-slate-800 disabled:opacity-50"
              >
                <FileSpreadsheet className="h-5 w-5 text-emerald-600" />
                {excel.busy ? 'Tayyorlanmoqda…' : inTelegram ? "Excel'ni Telegram'ga yuborish" : 'Excel yuklab olish'}
              </button>
              {excel.note && <p className="mt-2 text-center text-[13px] text-emerald-700">{excel.note}</p>}
              {excel.error && <p className="mt-2 text-center text-[13px] text-red-600">{excel.error}</p>}
            </div>

            <p className="mx-6 mt-3 text-center text-[12px] text-slate-400">
              Qarz summasi buxgalteriyada. To'lov faqat kassada qabul qilinadi. Baholar, ballar va izoh
              uchun o'quvchini bosing.
            </p>
          </>
        )}
        {/* Klaviatura "Saqlash" ni yopmasin — qizil ro'yxatdagi bilan bir xil joy (2026-10-26). */}
        {keyboardOpen && <div aria-hidden="true" className="h-[50vh]" />}
      </div>
    </div>
  )
}

/* ------------------------------------------------------------------ qatorlar */

function PupilRow({ p, score, showGroup, onOpen }) {
  const tel = p.parentPhone ? telHref(p.parentPhone) : null
  return (
    // Telefon havolasi ichida bo'lgani uchun <button> emas (ichma-ich interaktiv element bo'lmaydi).
    <div
      role="button"
      tabIndex={0}
      onClick={onOpen}
      onKeyDown={(e) => (e.key === 'Enter' || e.key === ' ') && onOpen()}
      className="flex w-full cursor-pointer items-start gap-3 border-t border-slate-100 px-4 py-3 text-left first:border-t-0"
    >
      <Initial name={p.fullName} />
      <div className="min-w-0 flex-1">
        <p className="break-words text-[15px] font-semibold leading-snug">{p.fullName}</p>
        {showGroup && <p className="text-[12px] text-slate-400">{p.group}</p>}
        {score !== undefined && <p className="mt-0.5 text-[13px] font-medium text-slate-500">{score} ball</p>}
        {p.unpaidMonths.length > 0 && (
          <div className="mt-1.5 flex flex-wrap gap-1.5">
            {p.unpaidMonths.map((m) => (
              <span key={m.month} className="rounded-lg bg-red-50 px-2 py-0.5 text-[12px] text-red-700">
                {monthLabel(m.month)}
              </span>
            ))}
          </div>
        )}
        {tel && (
          <a
            href={tel}
            onClick={(e) => e.stopPropagation()}
            className="mt-1.5 inline-flex items-center gap-1.5 text-[13px] font-medium text-slate-600"
          >
            <Phone className="h-3.5 w-3.5" />
            {p.parentPhone}
          </a>
        )}
        <PromiseLine p={p} />
        {p.lastComment ? (
          <p className="mt-1.5 flex items-start gap-1.5 text-[13px] text-slate-500">
            <MessageSquareText className="mt-0.5 h-3.5 w-3.5 shrink-0" />
            <span className="line-clamp-2 break-words">{p.lastComment}</span>
          </p>
        ) : (
          p.isDebtor && <p className="mt-1.5 text-[12px] font-medium text-amber-600">Izoh yozilmagan</p>
        )}
      </div>
      {p.isDebtor ? (
        <div className="shrink-0 text-right">
          <Badge tone="danger">Qarzdor</Badge>
          {p.daysOverdue > 0 && <p className="text-[11px] text-red-400">{p.daysOverdue} kun kechikkan</p>}
        </div>
      ) : (
        <Badge tone="success">Qarzi yo'q</Badge>
      )}
    </div>
  )
}

/* ------------------------------------------------------------------ bitta o'quvchi */

function PupilView({ p, onSaved }) {
  const history = useAsync(() => teacherApi.homeroomDebtComments(p.studentId), [p.studentId])
  const [comment, setComment] = useState('')
  const [promisedOn, setPromisedOn] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState(null)
  const saveRef = useRef(null)
  const tel = p.parentPhone ? telHref(p.parentPhone) : null

  // Klaviatura ochilib bo'lgach "Saqlash" ko'rinadigan joyga suriladi (qizil ro'yxat bilan bir xil).
  const revealSave = () =>
    window.setTimeout(() => saveRef.current?.scrollIntoView({ block: 'center', behavior: 'smooth' }), 350)

  const save = async () => {
    if (busy) return
    if (!comment.trim()) {
      setError('Izoh yozing: ota-ona bilan nima gaplashildi.')
      return
    }
    setBusy(true)
    setError(null)
    try {
      await teacherApi.addHomeroomDebtComment(p.studentId, comment.trim(), promisedOn)
      hapticNotify('success')
      setComment('')
      setPromisedOn('')
      history.reload()
      onSaved()
    } catch (e) {
      hapticNotify('error')
      setError(e?.message || 'Saqlanmadi')
    } finally {
      setBusy(false)
    }
  }

  const actions = history.data ?? []

  return (
    <>
      <Card>
        <div className="space-y-2 px-4 py-4">
          <div className="flex items-baseline justify-between gap-3">
            <span className="text-[14px] text-slate-500">Holat</span>
            {p.isDebtor ? (
              <Badge tone="danger">Qarzdor</Badge>
            ) : (
              <Badge tone="success">Qarzi yo'q</Badge>
            )}
          </div>
          {p.daysOverdue > 0 && <p className="text-[13px] text-red-500">{p.daysOverdue} kun kechikkan</p>}
          <PromiseLine p={p} />
          {p.unpaidMonths.length > 0 && (
            <div className="flex flex-wrap gap-1.5">
              {p.unpaidMonths.map((m) => (
                <span key={m.month} className="rounded-lg bg-red-50 px-2 py-0.5 text-[12px] text-red-700">
                  {monthLabel(m.month)}
                </span>
              ))}
            </div>
          )}
        </div>
      </Card>

      <Card title="Ota-ona">
        {tel ? (
          <a href={tel} className="flex items-center gap-3 px-4 py-3">
            <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-emerald-50 text-emerald-700">
              <Phone className="h-5 w-5" />
            </div>
            <p className="text-[15px] font-semibold">{p.parentPhone}</p>
          </a>
        ) : (
          <p className="px-4 pb-4 text-[14px] text-slate-400">Telefon kiritilmagan — maktab ma'muriyatidan so'rang.</p>
        )}
      </Card>

      <PupilProgressCards studentId={p.studentId} />

      <Card title="Izoh">
        <div className="space-y-3 px-4 pb-4 pt-2">
          <textarea
            value={comment}
            onChange={(e) => setComment(e.target.value)}
            onFocus={revealSave}
            rows={3}
            maxLength={2000}
            placeholder="Masalan: onasiga qo'ng'iroq qilindi, oylik olgach 5-noyabrgacha to'lashini aytdi"
            className="w-full rounded-xl border border-slate-200 bg-white px-3 py-3 text-[15px]"
          />
          <label className="block">
            <span className="text-[13px] text-slate-500">Ota-ona to'lashga va'da bergan sana (ixtiyoriy)</span>
            <input
              type="date"
              value={promisedOn}
              min={todayIso()}
              onChange={(e) => setPromisedOn(e.target.value)}
              className="mt-1 w-full rounded-xl border border-slate-200 bg-white px-3 py-3 text-[15px]"
            />
          </label>
          {promisedOn && (
            <p className="text-[12px] text-slate-400">
              Shu kungacha to'lanmasa, o'quvchi «Va'da buzildi» bo'lib ko'rinadi (sizda va ma'muriyatda).
            </p>
          )}
          {error && <p className="text-[13px] text-red-600">{error}</p>}
          <button
            ref={saveRef}
            type="button"
            onClick={save}
            disabled={busy}
            className="w-full rounded-2xl bg-brand-ink py-3.5 text-[16px] font-semibold text-brand disabled:opacity-50"
          >
            {busy ? 'Saqlanmoqda…' : 'Saqlash'}
          </button>
        </div>
      </Card>

      <Card title="Izohlar tarixi">
        {history.loading && !history.data ? (
          <p className="px-4 pb-4 text-[14px] text-slate-400">Yuklanmoqda…</p>
        ) : history.error ? (
          <p className="px-4 pb-4 text-[14px] text-red-600">{history.error}</p>
        ) : actions.length === 0 ? (
          <p className="px-4 pb-4 text-[14px] text-slate-400">Hali hech kim izoh yozmagan.</p>
        ) : (
          <div className="pt-1">
            {actions.map((a) => (
              <div key={a.id} className="border-t border-slate-100 px-4 py-3 first:border-t-0">
                <p className="whitespace-pre-line break-words text-[14px] text-slate-700">{a.comment}</p>
                {a.promisedOn && (
                  <p className="mt-0.5 text-[13px] font-medium text-slate-600">Va'da: {shortDate(a.promisedOn)}</p>
                )}
                <p className="mt-0.5 text-[12px] text-slate-400">
                  {a.createdByName} · {dateTime(a.createdAt)}
                </p>
              </div>
            ))}
          </div>
        )}
      </Card>
      <p className="mx-6 mt-3 text-center text-[12px] text-slate-400">
        Izohni maktab ma'muriyati ham ko'radi (Moliya → Qarzdorlar).
      </p>
    </>
  )
}

/**
 * Ota-ona va'dasi (2026-12-07): "Va'da: 15.12" yoki — sana o'tib, qarz hali ochiq bo'lsa — qizil
 * "Va'da buzildi". Hukmni server chiqaradi (`promiseBroken`), bu yerda faqat chiziladi.
 */
function PromiseLine({ p }) {
  if (!p.promisedOn) return null
  return p.promiseBroken ? (
    <p className="mt-1.5 inline-flex rounded-lg bg-red-600 px-2 py-0.5 text-[12px] font-semibold text-white">
      Va'da buzildi · {shortDate(p.promisedOn)}
    </p>
  ) : (
    p.isDebtor && <p className="mt-1.5 text-[12px] font-medium text-slate-600">Va'da: {shortDate(p.promisedOn)}</p>
  )
}

/** "2026-12-15" → "15.12.2026". */
function shortDate(iso) {
  const [y, m, d] = String(iso).split('-')
  return d && m && y ? `${d}.${m}.${y}` : iso
}

/** Qurilmaning bugungi sanasi, "yyyy-mm-dd" — sana tanlagichda o'tgan kunlarni yopish uchun. */
function todayIso() {
  const t = new Date()
  const pad = (n) => String(n).padStart(2, '0')
  return `${t.getFullYear()}-${pad(t.getMonth() + 1)}-${pad(t.getDate())}`
}

function monthsLine(p) {
  const months = p.unpaidMonths.map((m) => monthLabel(m.month))
  return months.length > 0 ? `To'lanmagan: ${months.join(', ')}` : 'Qarzi bor'
}

function Initial({ name }) {
  return (
    <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-slate-100 text-[16px] font-bold text-slate-600">
      {String(name || '?').trim().charAt(0).toUpperCase()}
    </div>
  )
}

function ProgressIcon() {
  return (
    <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-brand/25 text-brand-ink">
      <GraduationCap className="h-5 w-5" />
    </div>
  )
}

function DebtIcon({ clear = false }) {
  return (
    <div
      className={
        'flex h-11 w-11 shrink-0 items-center justify-center rounded-xl ' +
        (clear ? 'bg-emerald-50 text-emerald-700' : 'bg-red-50 text-red-600')
      }
    >
      <Wallet className="h-5 w-5" />
    </div>
  )
}
