/**
 * MAVSUMIY BAHOLASH — o'qituvchi o'z sinf·fanlariga oylik, choraklik va yillik natija kiritadi
 * (mijoz, 2026-10-28; docs/modules/admission-and-testing.md §3.4 ekran 14, §6.6).
 *
 * Mijoz, 2026-12-23: o'qituvchi testni kiritadi — savollar soni (standart 30) va har o'quvchining
 * to'g'ri javoblari; LMS'ga server hisoblagan foiz (100% hisobida) tushadi. "Qatnashmadi" — testdan
 * qolgan o'quvchi (ota-onaga ham shunday ko'rinadi); ro'yxat oxirida qatnashmaganlar chiqadi.
 *
 * Backend va o'qituvchi veb-ilovasidagi ekranlar (`teacher/ui-web/.../SeasonalMarksScreen.jsx`,
 * `SeasonalEntryScreen.jsx`) avvaldan bor edi, lekin hech qayerdan ochilmasdi. Bu — o'sha oqimning
 * Mini App ko'rinishi: "Bugun" dagi kartadan ochiladi, pastki menyu hammada bir xil qoladi (2026-10-07).
 *
 * Tartib spetsifikatsiyadagidek: tur → davr → sinf·fan → o'quvchilar. Sinf·fan juftlarini server
 * o'zi cheklaydi (faqat dars jadvalida shu o'qituvchiga biriktirilganlari) — ekran hech narsani
 * filtrlamaydi. Saqlashda faqat o'zgargan qatorlar bitta so'rovda ketadi; javob ham izoh ham
 * bo'shatilsa — shu davrdagi natija o'chiriladi. Savollar sonidan ortiq javob va 1–2 harfli izoh shu yerda
 * rad etiladi, kesilmaydi.
 */
import { useEffect, useMemo, useRef, useState } from 'react'
import { BarChart3, Check, ChevronLeft, ChevronRight, Lock, Plus, Users } from 'lucide-react'
import { Badge, Card, EmptyState, Hero, HeroProgress, Row, Screen, Segmented, Stepper } from '../../components/ui'
import { useAsync } from '../../lib/useAsync'
import { teacherApi } from '../../lib/teacherApi'
import { haptic, hapticNotify, useKeyboardOpen } from '../../lib/telegram'
import {
  PERIOD_KIND_OPTIONS,
  QUARTER_OPTIONS,
  SEASONAL_PERM,
  commentProblem,
  defaultPeriod,
  formatScore,
  normalizeComment,
  parseCorrect,
  parseQuestions,
  percentOf,
  questionsOf,
  periodCaption,
  periodKey,
  periodKindLabel,
  periodQuery,
  saveSummary,
  seasonalErrorMessage,
  seasonalRequest,
  shiftMonth,
  shiftYear,
  yearBounds,
} from '../../lib/seasonal'
import { AsyncBlock } from './shared'

/** "Bugun" dagi karta — har o'qituvchida bir xil; ruxsati yo'q bo'lsa ichida "Bo'lim yopiq". */
export function SeasonalCard({ onOpen }) {
  return (
    <Card>
      <Row
        onClick={() => {
          haptic('light')
          onOpen()
        }}
        lead={
          <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-brand/25 text-brand-ink">
            <BarChart3 className="h-5 w-5" />
          </span>
        }
        title="Mavsumiy baholash"
        subtitle="Oylik test natijasi · foiz hisobida"
        right={<ChevronRight className="h-5 w-5 shrink-0 text-slate-300" />}
      />
    </Card>
  )
}

function BackPill({ label, onClick }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label="Orqaga"
      className="flex h-9 items-center gap-1 rounded-full bg-brand-ink px-3 text-[13px] font-semibold text-brand"
    >
      <ChevronLeft className="h-4 w-4" />
      {label}
    </button>
  )
}

export function SeasonalScreen({ profile, onBack }) {
  // Davr ekranda turadi: sinfdan orqaga qaytilganda "2-chorak" saqlanib qoladi.
  const [period, setPeriod] = useState(() => defaultPeriod())
  const [pair, setPair] = useState(null)

  if (!(profile?.permissions || []).includes(SEASONAL_PERM)) {
    return (
      <Screen>
        <Hero title="Mavsumiy baholash" subtitle="Bo'lim" right={<BackPill label="Bugun" onClick={onBack} />} />
        <Card>
          <EmptyState
            icon={<Lock className="h-9 w-9" />}
            title="Bo'lim yopiq"
            note="Bu bo'lim siz uchun hali ochilmagan. Maktab administratoriga murojaat qiling."
          />
        </Card>
      </Screen>
    )
  }

  if (pair) {
    return <EntryScreen key={`${pair.classId}|${pair.subjectId}|${periodKey(period)}`} pair={pair} period={period} onBack={() => setPair(null)} />
  }
  return <PickerScreen period={period} onPeriod={setPeriod} onOpen={setPair} onBack={onBack} />
}

/* ------------------------------------------------------------- davr + juftlar */

function PickerScreen({ period, onPeriod, onOpen, onBack }) {
  const q = useAsync(() => seasonalRequest(teacherApi.seasonalScope()), [])
  const groups = useMemo(() => groupPairs(q.data), [q.data])

  const { min, max } = yearBounds()
  const monthly = period.kind === 'monthly'
  const monthIndex = period.year * 12 + period.month - 1
  const step = (delta) => {
    haptic('light')
    onPeriod(monthly ? shiftMonth(period, delta) : shiftYear(period, delta))
  }

  return (
    <Screen>
      <Hero title="Mavsumiy baholash" subtitle="Oylik test natijasi · foiz hisobida" right={<BackPill label="Bugun" onClick={onBack} />}>
        <Segmented value={period.kind} options={PERIOD_KIND_OPTIONS} onChange={(kind) => onPeriod({ ...period, kind })} />
        <div className="mt-3">
          <Stepper
            label={monthly ? periodCaption(period) : `${period.year}-yil`}
            onPrev={() => step(-1)}
            onNext={() => step(1)}
            disabledPrev={monthly ? monthIndex <= min * 12 : period.year <= min}
            disabledNext={monthly ? monthIndex >= max * 12 + 11 : period.year >= max}
          />
        </div>
        {period.kind === 'quarterly' && (
          <div className="mt-2">
            <Segmented value={period.quarter} options={QUARTER_OPTIONS} onChange={(quarter) => onPeriod({ ...period, quarter })} />
          </div>
        )}
      </Hero>

      <AsyncBlock query={q} loadingLabel="Sinflar yuklanmoqda…">
        {() =>
          groups.length === 0 ? (
            <Card>
              <EmptyState
                icon={<BarChart3 className="h-9 w-9" />}
                title="Baholanadigan sinf va fan yo'q"
                note="Sinf va fanlar dars jadvalidan olinadi — jadvalda sizga dars biriktirilmagan."
              />
            </Card>
          ) : (
            groups.map((g) => (
              <Card key={g.key} title={g.title} action={<Badge>{periodCaption(period)}</Badge>}>
                {g.pairs.map((p) => (
                  <Row
                    key={`${p.classId}|${p.subjectId}`}
                    onClick={() => {
                      haptic('light')
                      onOpen(p)
                    }}
                    lead={
                      <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-brand-ink text-[13px] font-extrabold text-brand">
                        {(p.className || '').slice(0, 4)}
                      </span>
                    }
                    title={`${p.className} sinfi`}
                    subtitle={p.subjectName}
                    right={<ChevronRight className="h-5 w-5 shrink-0 text-slate-300" />}
                  />
                ))}
              </Card>
            ))
          )
        }
      </AsyncBlock>
    </Screen>
  )
}

const byName = (a, b) => String(a).localeCompare(String(b), 'uz', { numeric: true, sensitivity: 'base' })

/** ScopeDto → sinf darajasi bo'yicha guruhlar ("5-sinflar"); bir juft jadvalda bir necha marta bo'lsa ham bir marta. */
function groupPairs(scope) {
  if (!scope) return []
  const classes = new Map((scope.classes || []).map((c) => [c.id, c]))
  const seen = new Set()
  const rows = []
  for (const p of scope.pairs || []) {
    const cls = classes.get(p.classId)
    const key = `${p.classId}|${p.subjectId}`
    if (!cls || seen.has(key)) continue
    seen.add(key)
    rows.push({ classId: p.classId, className: cls.name, grade: Number(cls.grade) || 0, subjectId: p.subjectId, subjectName: p.subjectName })
  }
  rows.sort((a, b) => a.grade - b.grade || byName(a.className, b.className) || byName(a.subjectName, b.subjectName))
  const groups = []
  for (const r of rows) {
    const key = String(r.grade)
    let g = groups.find((x) => x.key === key)
    if (!g) {
      g = { key, title: r.grade > 0 ? `${r.grade}-sinflar` : 'Boshqa', pairs: [] }
      groups.push(g)
    }
    g.pairs.push(r)
  }
  return groups
}

/* ------------------------------------------------------------- baho kiritish */

function EntryScreen({ pair, period, onBack }) {
  const base = { classId: pair.classId, subjectId: pair.subjectId, ...periodQuery(period) }
  const q = useAsync(() => seasonalRequest(teacherApi.seasonalStudents(base)), [])
  const rows = q.data
  const [notice, setNotice] = useState(null)
  const [dirty, setDirty] = useState(false)
  const [leaving, setLeaving] = useState(false)

  const save = async (changes) => {
    const result = await teacherApi.seasonalBulk({ ...base, rows: changes })
    setNotice(saveSummary(result))
    hapticNotify('success')
    q.reload()
  }

  const graded = Array.isArray(rows) ? rows.filter((r) => r.markId != null).length : 0
  const total = Array.isArray(rows) ? rows.length : 0

  return (
    <Screen>
      <Hero
        title={`${pair.className} · ${pair.subjectName}`}
        subtitle={`${periodKindLabel(period.kind)} · ${periodCaption(period)}`}
        right={<BackPill label="Sinflar" onClick={() => (dirty ? setLeaving(true) : onBack())} />}
      >
        <HeroProgress value={graded} max={total} lead={`${graded}/${total}`} note="kiritilgan" />
      </Hero>

      {leaving && (
        <Card className="ring-2 ring-red-200">
          <p className="px-4 pt-4 text-[15px] font-semibold">Saqlanmagan o'zgarishlar bor</p>
          <p className="px-4 pt-1 text-[13px] text-slate-500">Orqaga qaytsangiz, kiritilgan ballar yo'qoladi.</p>
          <div className="flex gap-2 p-4">
            <button type="button" onClick={() => setLeaving(false)} className="flex-1 rounded-2xl bg-slate-100 py-3 text-[15px] font-semibold">
              Qolish
            </button>
            <button type="button" onClick={onBack} className="flex-1 rounded-2xl bg-red-600 py-3 text-[15px] font-semibold text-white">
              Tashlab ketish
            </button>
          </div>
        </Card>
      )}

      <AsyncBlock query={q} loadingLabel="O'quvchilar yuklanmoqda…">
        {(data) =>
          data.length === 0 ? (
            <Card>
              <EmptyState icon={<Users className="h-9 w-9" />} title="O'quvchilar yo'q" note="Bu sinfda o'quvchi topilmadi." />
            </Card>
          ) : (
            <EntryGrid rows={data} busy={q.loading} notice={notice} onSave={save} onDirty={setDirty} />
          )
        }
      </AsyncBlock>
    </Screen>
  )
}

// Server qatorlarining mazmuni: saqlangandan keyin ro'yxat qayta kelganda qoralamalar yangidan boshlanadi.
function EntryGrid(props) {
  const signature = useMemo(
    () =>
      props.rows
        .map((r) => `${r.studentId}|${r.markId ?? ''}|${r.score ?? ''}|${r.comment ?? ''}|${r.absent}|${r.correct ?? ''}|${r.questionCount ?? ''}`)
        .join('\n'),
    [props.rows],
  )
  return <GridBody key={signature} {...props} />
}

function initialDrafts(rows) {
  const out = {}
  for (const r of rows) {
    out[r.studentId] = { correct: r.correct == null ? '' : String(r.correct), comment: r.comment ?? '', absent: Boolean(r.absent) }
  }
  return out
}

// Foizi qo'lda (admin) yoki onlayn testdan kelgan ball — to'g'ri javoblar soni yo'q.
const percentOnly = (row) => row.score != null && row.correct == null && !row.absent

/**
 * Bitta qatorning tekshiruvi va yuboriladigan o'zgarishi (null — yuboriladigan narsa yo'q). PWA'dagi
 * `SeasonalEntryScreen.jsx` bilan bir xil: "Qatnashmadi" → `{ absent }`, to'g'ri javoblar →
 * `{ correct, questionCount }` (foizni server hisoblaydi), bo'sh maydon foizli ballni saqlab qoladi.
 */
function analyse(row, draft, questions) {
  const commentError = commentProblem(draft.comment)
  const comment = normalizeComment(draft.comment)
  const commentChanged = comment !== normalizeComment(row.comment)
  const base = { row, draft, correctError: null, commentError, percent: null, willDelete: false, change: null }

  if (draft.absent) {
    const changed = !row.absent || commentChanged
    if (commentError) return { ...base, changed: true }
    return { ...base, changed, change: changed ? { studentId: row.studentId, absent: true, comment } : null }
  }

  const parsed = parseCorrect(draft.correct, questions)
  if (!parsed.ok || commentError || !questions) return { ...base, correctError: parsed.ok ? null : parsed.reason, changed: true }

  if (parsed.value === null) {
    const changed = row.absent || row.correct != null || commentChanged
    const score = percentOnly(row) ? row.score : null
    const willDelete = changed && row.markId != null && score === null && comment === null
    return { ...base, changed, willDelete, change: changed ? { studentId: row.studentId, score, comment } : null }
  }

  const changed = row.absent || row.correct !== parsed.value || row.questionCount !== questions || commentChanged
  return {
    ...base,
    percent: percentOf(parsed.value, questions),
    changed,
    change: changed ? { studentId: row.studentId, correct: parsed.value, questionCount: questions, comment } : null,
  }
}

function GridBody({ rows, busy, notice, onSave, onDirty }) {
  const [drafts, setDrafts] = useState(() => initialDrafts(rows))
  const [questionsText, setQuestionsText] = useState(() => String(questionsOf(rows)))
  // Izoh maydoni faqat saqlangan izoh bo'lsa ochiq — ro'yxat har o'quvchiga bitta qator bo'lib qoladi.
  const [openComments, setOpenComments] = useState(
    () => new Set(rows.filter((r) => normalizeComment(r.comment) !== null).map((r) => r.studentId)),
  )
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState(null)
  const scoreRefs = useRef([])
  const keyboardOpen = useKeyboardOpen()

  const questionsParsed = parseQuestions(questionsText)
  const questions = questionsParsed.ok ? questionsParsed.value : null

  const states = useMemo(
    () => rows.map((r) => analyse(r, drafts[r.studentId] || { correct: '', comment: '', absent: false }, questions)),
    [rows, drafts, questions],
  )
  const changes = states.flatMap((s) => (s.change ? [s.change] : []))
  const invalidCount = states.filter((s) => s.correctError || s.commentError).length
  const dirty = states.some((s) => s.changed) || String(questionsOf(rows)) !== questionsText.trim()
  const locked = saving || Boolean(busy)
  const canSave = changes.length > 0 && invalidCount === 0 && questionsParsed.ok && !locked
  const absentRows = states.filter((s) => s.draft.absent)
  const missingRows = states.filter((s) => !s.draft.absent && s.percent === null && !percentOnly(s.row))

  useEffect(() => {
    onDirty(dirty)
  }, [dirty, onDirty])

  const edit = (studentId, patch) =>
    setDrafts((prev) => ({
      ...prev,
      [studentId]: { ...(prev[studentId] || { correct: '', comment: '', absent: false }), ...patch },
    }))

  // "Keyingi" (Enter) — keyingi o'quvchining maydoniga ("Qatnashmadi"lar o'tkazib yuboriladi).
  const onScoreKey = (e, index) => {
    if (e.key !== 'Enter') return
    e.preventDefault()
    let next = index + 1
    while (next < rows.length && !scoreRefs.current[next]) next += 1
    const target = scoreRefs.current[next]
    if (target) target.focus()
    else e.currentTarget.blur()
  }

  const save = async () => {
    if (!canSave) return
    haptic('medium')
    setSaving(true)
    setError(null)
    try {
      await onSave(changes)
    } catch (err) {
      setError(seasonalErrorMessage(err))
      hapticNotify('error')
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <Card>
        <div className="flex items-center gap-3 px-4 py-3">
          <div className="min-w-0 flex-1">
            <p className="text-[15px] font-semibold">Testdagi savollar soni</p>
            <p className="text-[12px] text-slate-400">To'g'ri javoblar soni kiritiladi — natija 100% hisobida foizga aylanadi</p>
          </div>
          <input
            value={questionsText}
            onChange={(e) => setQuestionsText(e.target.value)}
            onFocus={(e) => e.currentTarget.select()}
            disabled={locked}
            inputMode="numeric"
            autoComplete="off"
            aria-label="Testdagi savollar soni"
            aria-invalid={!questionsParsed.ok}
            className={
              'h-11 w-[68px] shrink-0 rounded-xl border text-center text-[17px] font-extrabold outline-none disabled:opacity-50 ' +
              (questionsParsed.ok ? 'border-slate-200 bg-slate-50 focus:border-brand-ink' : 'border-red-400 bg-red-50')
            }
          />
        </div>
        {!questionsParsed.ok && <p className="px-4 pb-3 text-[12px] font-semibold text-red-600">{questionsParsed.reason}</p>}
      </Card>

      <Card title="O'quvchilar" action={<span className="text-[12px] font-semibold text-slate-400">to'g'ri javob</span>}>
        {states.map((s, index) => {
          const showComment = openComments.has(s.row.studentId)
          const invalid = Boolean(s.correctError || s.commentError)
          const absent = s.draft.absent
          return (
            <div
              key={s.row.studentId}
              className={'border-t border-slate-100 px-4 py-2.5 ' + (invalid ? 'bg-red-50' : s.changed ? 'bg-brand/10' : '')}
            >
              <div className="flex items-center gap-3">
                <span className="w-5 shrink-0 text-[12px] font-bold text-slate-400">{index + 1}</span>
                <div className="min-w-0 flex-1">
                  <p className="truncate text-[15px] font-semibold">{s.row.fullName}</p>
                  <div className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-1">
                    <RowStatus state={s} />
                    <button
                      type="button"
                      disabled={locked}
                      aria-pressed={absent}
                      onClick={() => {
                        haptic('light')
                        edit(s.row.studentId, { absent: !absent, correct: '' })
                      }}
                      className={
                        'rounded-full px-2 py-0.5 text-[12px] font-bold disabled:opacity-50 ' +
                        (absent ? 'bg-amber-500 text-white' : 'bg-slate-100 text-slate-500')
                      }
                    >
                      Qatnashmadi
                    </button>
                    {!showComment && (
                      <button
                        type="button"
                        disabled={locked}
                        onClick={() => setOpenComments((prev) => new Set(prev).add(s.row.studentId))}
                        className="flex items-center gap-0.5 text-[12px] font-semibold text-slate-500 disabled:opacity-50"
                      >
                        <Plus className="h-3 w-3" /> Izoh
                      </button>
                    )}
                  </div>
                </div>
                {absent ? (
                  <span className="w-[68px] shrink-0 text-center text-[15px] font-bold text-amber-600">—</span>
                ) : (
                  <div className="w-[68px] shrink-0">
                    <input
                      ref={(el) => {
                        scoreRefs.current[index] = el
                      }}
                      value={s.draft.correct}
                      onChange={(e) => edit(s.row.studentId, { correct: e.target.value })}
                      onKeyDown={(e) => onScoreKey(e, index)}
                      onFocus={(e) => e.currentTarget.select()}
                      disabled={locked}
                      inputMode="numeric"
                      enterKeyHint="next"
                      autoComplete="off"
                      placeholder="—"
                      aria-label={`${s.row.fullName}: to'g'ri javoblar soni`}
                      aria-invalid={Boolean(s.correctError)}
                      className={
                        'h-11 w-full rounded-xl border text-center text-[17px] font-extrabold outline-none placeholder:text-slate-300 disabled:opacity-50 ' +
                        (s.correctError ? 'border-red-400 bg-red-50' : 'border-slate-200 bg-slate-50 focus:border-brand-ink')
                      }
                    />
                    <p className="mt-0.5 text-center text-[11px] font-bold text-slate-500">
                      {s.percent !== null ? `${formatScore(s.percent)}%` : percentOnly(s.row) ? `${formatScore(s.row.score)}%` : ''}
                    </p>
                  </div>
                )}
              </div>
              {showComment && (
                <input
                  value={s.draft.comment}
                  onChange={(e) => edit(s.row.studentId, { comment: e.target.value })}
                  disabled={locked}
                  autoComplete="off"
                  placeholder="Izoh (ixtiyoriy)"
                  aria-label={`${s.row.fullName}: izoh`}
                  className={
                    'mt-2 h-10 w-full rounded-xl border px-3 text-[14px] outline-none placeholder:text-slate-400 disabled:opacity-50 ' +
                    (s.commentError ? 'border-red-400 bg-red-50' : 'border-slate-200 bg-slate-50 focus:border-brand-ink')
                  }
                />
              )}
              {invalid && <p className="mt-1.5 text-[12px] font-semibold text-red-600">{s.correctError || s.commentError}</p>}
            </div>
          )
        })}
        <p className="border-t border-slate-100 px-4 py-3 text-[12px] text-slate-400">
          Javob ham, izoh ham bo'shatilsa — saqlashda o'quvchining shu davrdagi natijasi o'chiriladi.
        </p>
      </Card>

      <MissedList title="Testda qatnashmaganlar" warn states={absentRows} />
      <MissedList title="Natijasi kiritilmaganlar" states={missingRows} />

      {/* Yopishqoq panel tab panelining ustida — ro'yxat uzun bo'lsa ham "Saqlash" ko'rinadi. Ball yozilayotganda
          (klaviatura ochiq) tab paneli yashirinadi — panel pastga tushadi, havoda osilib qolmaydi. */}
      <div className="h-36" />
      <div
        className={
          'fixed inset-x-0 z-10 border-t border-slate-200 bg-white px-4 py-3 ' +
          (keyboardOpen ? 'bottom-0' : 'bottom-[calc(76px+var(--tg-safe-bottom))]')
        }
      >
        <p className="mb-2 text-[13px]">
          {error ? (
            <span className="font-semibold text-red-600">{error}</span>
          ) : invalidCount > 0 || !questionsParsed.ok ? (
            <span className="font-semibold text-red-600">
              {invalidCount > 0 ? `${invalidCount} ta qatorda xato` : "Savollar soni noto'g'ri"} — tuzatmaguncha saqlanmaydi
            </span>
          ) : changes.length > 0 ? (
            <span className="font-semibold text-slate-700">{changes.length} ta o'zgarish saqlanmagan</span>
          ) : notice ? (
            <span className="flex items-center gap-1.5 font-semibold text-emerald-700">
              <Check className="h-4 w-4" /> {notice}
            </span>
          ) : (
            <span className="text-slate-400">Saqlanmagan o'zgarish yo'q</span>
          )}
        </p>
        <div className="flex gap-2">
          <button
            type="button"
            disabled={!dirty || locked}
            onClick={() => {
              setDrafts(initialDrafts(rows))
              setQuestionsText(String(questionsOf(rows)))
              setError(null)
            }}
            className="rounded-2xl bg-slate-100 px-4 py-3.5 text-[15px] font-semibold text-slate-600 disabled:opacity-40"
          >
            Bekor
          </button>
          <button
            type="button"
            onClick={save}
            disabled={!canSave}
            className="flex-1 rounded-2xl bg-brand py-3.5 text-[16px] font-bold text-brand-ink disabled:opacity-50"
          >
            {saving ? 'Saqlanmoqda…' : 'Saqlash'}
          </button>
        </div>
      </div>
    </>
  )
}

// Ro'yxat oxiri (mijoz, 2026-12-23): testdan qolganlar va natijasi hali kiritilmaganlar.
function MissedList({ title, warn = false, states }) {
  if (states.length === 0) return null
  return (
    <Card title={`${title} — ${states.length} ta`}>
      <ol className={'px-4 pb-3 pt-1 text-[14px] ' + (warn ? 'text-amber-800' : 'text-slate-600')}>
        {states.map((s, i) => (
          <li key={s.row.studentId} className="py-0.5">
            {i + 1}. {s.row.fullName}
          </li>
        ))}
      </ol>
    </Card>
  )
}

function RowStatus({ state }) {
  if (state.changed) {
    if (state.correctError || state.commentError) return <span className="text-[12px] font-semibold text-red-600">Xato</span>
    if (state.willDelete) return <span className="text-[12px] font-semibold text-amber-700">O'chiriladi</span>
    return <span className="text-[12px] font-semibold text-brand-ink">{state.row.markId == null ? 'Yangi' : "O'zgardi"}</span>
  }
  if (state.row.markId != null) {
    return (
      <span className="flex items-center gap-1 text-[12px] font-semibold text-emerald-700">
        <Check className="h-3 w-3" /> Saqlangan
      </span>
    )
  }
  return <span className="text-[12px] text-slate-400">Kiritilmagan</span>
}
