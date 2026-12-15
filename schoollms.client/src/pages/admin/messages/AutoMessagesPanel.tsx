/**
 * Avtomatik xabarlar — ota-onalarga qoida bo'yicha Telegram xabari (docs/modules/auto-messages.md,
 * 2026-10-13): yo'qlik, yangi oylik hisob, qarz eslatmasi, tug'ilgan kun, to'lov qabul qilinganda.
 * Har qoida O'CHIQ holda keladi — maktab matnni tasdiqlagach shu yerda yoqiladi.
 * 2026-10-15: ikkinchi bo'lim "Tarix va statistika" (AutoMessagesHistory) — yuborishlar, tasdiqlash,
 * yetkazish jurnali va statistika.
 * 2026-10-25: qoidaga rasm qo'shiladi (e'londagi kabi, 10 tagacha) — to'lov qoidasidan tashqari,
 * u chek PDF'i bilan ketadi.
 * 2026-10-26: "Yangi shablon" — xodim kod kiritmasdan o'zi avtomatik xabar qo'shadi
 * (AutoMessageTemplateEditor — e'lon paneli kabi: kimga, matn, o'rinbosarlar, rasm, qachon); shablon
 * kartasida sozlash (shu muharrir) va o'chirish tugmalari bor.
 */
import { useEffect, useRef, useState } from 'react'
import { AlertTriangle, CalendarClock, Eye, FileDown, Plus, RotateCcw, Save, Send, Settings2, Trash2 } from 'lucide-react'
import {
  deleteAutoMessageRule,
  getAutoMessageClasses,
  getReportCopyRecipients,
  getAutoMessageRules,
  previewAutoMessage,
  testSendAutoMessage,
  saveAutoMessageRule,
  type AutoMessageClass,
  type AutoMessagePreview,
  type AutoMessageRule,
  type BuiltInAutoMessageKey,
} from '@/api/services/autoMessages'
import { Card } from '@/components/ui/Card'
import { Button } from '@/components/ui/Button'
import { Loader } from '@/components/ui/Loader'
import { Input, Select, Time24Input } from '@/components/ui/Input'
import { FormatToolbar } from '@/components/ui/FormatToolbar'
import { RichText } from '@/components/ui/RichText'
import { Switch } from '@/components/hr-tasks/ui'
import { cn } from '@/lib/utils'
import { AutoMessagesHistory } from './AutoMessagesHistory'
import { BroadcastImagePicker } from './BroadcastImagePicker'
import { AutoMessageTemplateEditor } from './AutoMessageTemplateEditor'
import { ReportSamplePanel } from './ReportSamplePanel'
import { TITLES, errorText, fmtDateTime, ruleTitle, templateHint } from './autoMessageLabels'

/** Hodisaga bog'liq qoida qachon yuborilishi — kartaning pastki izohi. */
const EVENT_WHEN: Record<string, string> = {
  payment: "Har to'lovda",
  certificate: 'Sertifikat kiritilib, «Ota-onaga xabar» belgilanganda',
  olympiad_stage: 'Olimpiada natijasi kiritilib, «Ota-onaga xabar» belgilanganda',
  olympiad_other: 'Olimpiada natijasi kiritilib, «Ota-onaga xabar» belgilanganda',
  weekly_best: "«Namunali o'quvchilar» ro'yxati tasdiqlanganda",
  monthly_best: "«Oyning namunalilari» ro'yxati tasdiqlanganda",
}

const VIEWS = [
  { key: 'rules', label: 'Qoidalar va shablonlar' },
  { key: 'history', label: 'Tarix va statistika' },
] as const

export function AutoMessagesPanel() {
  const [view, setView] = useState<(typeof VIEWS)[number]['key']>('rules')
  const [rules, setRules] = useState<AutoMessageRule[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [classes, setClasses] = useState<AutoMessageClass[]>([])
  /** undefined — yopiq, null — yangi shablon, qoida — shu shablonni sozlash. */
  const [editing, setEditing] = useState<AutoMessageRule | null | undefined>(undefined)
  /** Muharrirda saqlangan shablonning kartasi yangi qiymatlardan qayta tuzilsin (kalitga qo'shiladi). */
  const [revisions, setRevisions] = useState<Record<string, number>>({})

  useEffect(() => {
    getAutoMessageRules()
      .then(setRules)
      .catch((e) => setError(errorText(e, "Qoidalarni yuklab bo'lmadi.")))
    // Sinflar faqat shablon uchun kerak — yuklanmasa ham qoidalar ishlaydi.
    getAutoMessageClasses().then(setClasses).catch(() => setClasses([]))
  }, [])

  const replace = (next: AutoMessageRule) =>
    setRules((list) => list?.map((x) => (x.key === next.key ? { ...x, ...next } : x)) ?? null)

  return (
    <div className="space-y-6">
      <div className="flex gap-1 border-b border-slate-200 text-sm font-medium">
        {VIEWS.map((v) => (
          <button
            key={v.key}
            type="button"
            onClick={() => setView(v.key)}
            className={cn(
              '-mb-px border-b-2 px-3 py-2 transition-colors',
              view === v.key ? 'border-brand-500 text-slate-800' : 'border-transparent text-slate-500 hover:text-slate-700',
            )}
          >
            {v.label}
          </button>
        ))}
      </div>

      {view === 'history' ? (
        <AutoMessagesHistory />
      ) : editing !== undefined ? (
        <AutoMessageTemplateEditor
          rule={editing}
          classes={classes}
          onClose={() => setEditing(undefined)}
          onSaved={(saved) => {
            setRules((list) =>
              list?.some((x) => x.key === saved.key)
                ? list.map((x) => (x.key === saved.key ? { ...x, ...saved } : x))
                : [...(list ?? []), saved],
            )
            setRevisions((r) => ({ ...r, [saved.key]: (r[saved.key] ?? 0) + 1 }))
            setEditing(undefined)
          }}
        />
      ) : error ? (
        <p className="text-sm text-red-600">{error}</p>
      ) : !rules ? (
        <Loader label="Yuklanmoqda..." />
      ) : (
        <>
          <p className="flex items-start gap-2 rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-800">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" />
            Yoqilgan qoida ota-onalarga o'zi xabar yuboradi. Avval matnni maktab bilan kelishib oling va "Namuna"
            tugmasi bilan kimga ketishini ko'ring. "Tasdiq bilan" yoqilsa, xabarlar tayyorlanadi va "Tarix va
            statistika" bo'limida tasdiqlangandan keyingina ketadi.
          </p>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <p className="text-sm text-slate-500">
              Kerakli xabar ro'yxatda bo'lmasa — o'zingiz shablon yarating: nomi, matni, qachon va kimga ketishi.
            </p>
            <Button onClick={() => setEditing(null)}>
              <Plus className="h-4 w-4" /> Yangi shablon
            </Button>
          </div>
          <div className="grid gap-4 xl:grid-cols-2">
            {rules
              .filter((r) => !r.archived)
              .map((r) => (
                <RuleCard
                  key={`${r.key}-${revisions[r.key] ?? 0}`}
                  rule={r}
                  classes={classes}
                  onSaved={replace}
                  onEdit={() => setEditing(r)}
                  onDeleted={() => setRules((list) => list?.filter((x) => x.key !== r.key) ?? null)}
                />
              ))}
          </div>
        </>
      )}
    </div>
  )
}

function RuleCard({
  rule,
  classes,
  onSaved,
  onEdit,
  onDeleted,
}: {
  rule: AutoMessageRule
  classes: AutoMessageClass[]
  onSaved: (r: AutoMessageRule) => void
  onEdit: () => void
  onDeleted: () => void
}) {
  const [enabled, setEnabled] = useState(rule.enabled)
  const [sendTime, setSendTime] = useState(rule.sendTime)
  const [day, setDay] = useState(rule.dayOfMonth)
  const [minAmount, setMinAmount] = useState(String(rule.minAmount))
  const [text, setText] = useState(rule.text)
  const [approval, setApproval] = useState(rule.requiresApproval)
  const [cutoff, setCutoff] = useState(rule.cutoffTime ?? '')
  const [images, setImages] = useState<string[]>(rule.imageUrls ?? [])
  const [uploading, setUploading] = useState(false)
  const [busy, setBusy] = useState(false)
  const [msg, setMsg] = useState<{ ok: boolean; text: string } | null>(null)
  const [preview, setPreview] = useState<AutoMessagePreview | null>(null)
  const [previewBusy, setPreviewBusy] = useState(false)
  const [testBusy, setTestBusy] = useState(false)
  const textRef = useRef<HTMLTextAreaElement>(null)
  const meta = rule.custom
    ? { title: ruleTitle(rule), hint: templateHint(rule, classes) }
    : TITLES[rule.key as BuiltInAutoMessageKey]
  const isAbsence = rule.key === 'absence'
  // Haftalik va oylik hisobotning ilovasi — PDF; rasm qo'shilmaydi (TZ, 2026-11-17).
  const isReport = rule.key === 'weekly_report' || rule.key === 'monthly_report'
  const withImages = !rule.eventDriven && !isReport
  const [sampleOpen, setSampleOpen] = useState(false)
  // "Ma'muriyatga ham yuborish": sinf bo'yicha ZIP `reportsCopy` kalitli xodimlarning Telegramiga.
  const [copyToStaff, setCopyToStaff] = useState(!!rule.copyToStaff)
  const [copyChats, setCopyChats] = useState<number | null>(null)
  useEffect(() => {
    if (!isReport) return
    let active = true
    getReportCopyRecipients()
      .then((n) => active && setCopyChats(n))
      .catch(() => active && setCopyChats(null))
    return () => {
      active = false
    }
  }, [isReport])

  // Shablon oynasida oyning kuni o'zgarsa, karta ham shuni ko'rsatsin (eskisini qayta saqlamasin).
  useEffect(() => setDay(rule.dayOfMonth), [rule.dayOfMonth])

  const remove = async () => {
    if (!window.confirm(`"${meta.title}" shabloni o'chirilsinmi? Rejalashtirilgan xabarlari to'xtatiladi, tarixi saqlanadi.`))
      return
    setBusy(true)
    setMsg(null)
    try {
      await deleteAutoMessageRule(rule.key)
      onDeleted()
    } catch (e) {
      setMsg({ ok: false, text: errorText(e, "O'chirib bo'lmadi.") })
      setBusy(false)
    }
  }

  const dirty =
    enabled !== rule.enabled ||
    sendTime !== rule.sendTime ||
    (rule.monthly && day !== rule.dayOfMonth) ||
    (rule.key === 'debt' && Number(minAmount || 0) !== rule.minAmount) ||
    text !== rule.text ||
    (!rule.eventDriven && approval !== rule.requiresApproval) ||
    (isAbsence && cutoff !== (rule.cutoffTime ?? '')) ||
    (withImages && images.join('\n') !== (rule.imageUrls ?? []).join('\n')) ||
    (isReport && copyToStaff !== !!rule.copyToStaff)

  const save = async (nextEnabled = enabled) => {
    setBusy(true)
    setMsg(null)
    try {
      const saved = await saveAutoMessageRule(rule.key, {
        enabled: nextEnabled,
        sendTime,
        dayOfMonth: day,
        minAmount: Number(minAmount || 0),
        text,
        requiresApproval: rule.eventDriven ? undefined : approval,
        cutoffTime: isAbsence ? cutoff || null : undefined,
        imageUrls: withImages ? images : undefined,
        copyToStaff: isReport ? copyToStaff : undefined,
      })
      setEnabled(saved.enabled)
      onSaved(saved)
      setMsg({ ok: true, text: saved.enabled ? 'Saqlandi — qoida yoqilgan.' : "Saqlandi — qoida o'chiq." })
    } catch (e) {
      setEnabled(rule.enabled)
      setMsg({ ok: false, text: errorText(e, "Saqlab bo'lmadi.") })
    } finally {
      setBusy(false)
    }
  }

  const runPreview = async () => {
    setPreviewBusy(true)
    try {
      setPreview(await previewAutoMessage(rule.key, text))
    } catch (e) {
      setMsg({ ok: false, text: errorText(e, "Namunani olib bo'lmadi.") })
    } finally {
      setPreviewBusy(false)
    }
  }

  const runTestSend = async () => {
    setTestBusy(true)
    try {
      const r = await testSendAutoMessage(rule.key, text)
      setMsg({
        ok: true,
        text:
          `Sinov xabari Telegramingizga yuborildi (${r.sent} chat). Ota-onalarga hech narsa ketmadi.` +
          (r.report ? ' Hisobot PDF faylini «Namuna PDF» orqali ko\'ring.' : ''),
      })
    } catch (e) {
      setMsg({ ok: false, text: errorText(e, 'Sinov xabari yuborilmadi.') })
    } finally {
      setTestBusy(false)
    }
  }

  const insertToken = (token: string) => {
    const el = textRef.current
    if (!el) {
      setText((t) => t + token)
      return
    }
    const start = el.selectionStart ?? text.length
    const end = el.selectionEnd ?? text.length
    setText(text.slice(0, start) + token + text.slice(end))
    requestAnimationFrame(() => {
      el.focus()
      el.setSelectionRange(start + token.length, start + token.length)
    })
  }

  return (
    <Card className="flex flex-col gap-4 p-5">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0">
          <h3 className="font-semibold text-slate-800">{meta.title}</h3>
          <p className="mt-0.5 text-xs text-slate-400">{meta.hint}</p>
        </div>
        <div className="flex shrink-0 items-center gap-1">
          {rule.custom && (
            <>
              <button
                type="button"
                onClick={onEdit}
                disabled={busy}
                title="Nomi, qachon va kimga"
                className="rounded-lg p-1.5 text-slate-400 transition-colors hover:bg-slate-100 hover:text-slate-600"
              >
                <Settings2 className="h-4 w-4" />
              </button>
              <button
                type="button"
                onClick={() => void remove()}
                disabled={busy}
                title="Shablonni o'chirish"
                className="mr-1 rounded-lg p-1.5 text-slate-400 transition-colors hover:bg-red-50 hover:text-red-600"
              >
                <Trash2 className="h-4 w-4" />
              </button>
            </>
          )}
        <Switch
          checked={enabled}
          disabled={busy}
          ariaLabel={`${meta.title} — yoqish/o'chirish`}
          onChange={(next) => {
            setEnabled(next)
            void save(next)
          }}
        />
        </div>
      </div>

      {!rule.eventDriven && (
        <div className="flex flex-wrap items-end gap-4">
          <div>
            <span className="mb-1 block text-sm font-medium text-slate-600">Vaqti</span>
            <Time24Input value={sendTime} onChange={setSendTime} />
          </div>
          {isAbsence && (
            <div>
              <span className="mb-1 block text-sm font-medium text-slate-600">Qaysi darsgacha</span>
              <div className="flex items-center gap-2">
                <Time24Input value={cutoff || sendTime} onChange={setCutoff} />
                {cutoff && cutoff !== sendTime && (
                  <button
                    type="button"
                    onClick={() => setCutoff('')}
                    className="text-xs text-slate-400 hover:text-slate-600"
                    title="Yuborish vaqti bilan bir xil"
                  >
                    <RotateCcw className="h-3.5 w-3.5" />
                  </button>
                )}
              </div>
            </div>
          )}
          {rule.monthly && (
            <Select
              label="Oyning kuni"
              value={String(day)}
              onChange={(e) => setDay(Number(e.target.value))}
              className="w-24"
            >
              {Array.from({ length: 28 }, (_, i) => i + 1).map((d) => (
                <option key={d} value={d}>
                  {d}
                </option>
              ))}
            </Select>
          )}
          {rule.key === 'debt' && (
            <Input
              label="Eng kam qarz, so'm"
              inputMode="numeric"
              value={minAmount}
              onChange={(e) => setMinAmount(e.target.value.replace(/\D/g, ''))}
              className="w-40"
            />
          )}
          <label className="flex items-center gap-2 pb-2 text-sm text-slate-600">
            <Switch checked={approval} disabled={busy} ariaLabel="Tasdiq bilan yuborish" onChange={setApproval} />
            Tasdiq bilan
          </label>
          {isReport && (
            <label className="flex items-center gap-2 pb-2 text-sm text-slate-600">
              <Switch
                checked={copyToStaff}
                disabled={busy}
                ariaLabel="Ma'muriyatga ham yuborish"
                onChange={setCopyToStaff}
              />
              Ma'muriyatga ham yuborish
            </label>
          )}
        </div>
      )}
      {isReport && copyToStaff && (
        <p className="-mt-2 text-xs text-slate-400">
          Ota-onalarga yuborilgach, har bir sinfning PDF'lari ZIP qilib «Hisobotlar nusxasi» ruxsati bor xodimlarning
          Telegramiga ketadi (Boshqaruv → Rollar).{' '}
          {copyChats === 0 ? (
            <span className="text-amber-600">Hozir bunday ruxsati bor va botga ulangan xodim yo'q.</span>
          ) : copyChats ? (
            <>Hozir: {copyChats} ta chat.</>
          ) : null}
        </p>
      )}
      {isAbsence && (
        <p className="-mt-2 text-xs text-slate-400">
          {cutoff || sendTime} gacha boshlangan darslar hisoblanadi; shu darslarning davomati to'liq olinmagan sinfga
          xabar ketmaydi.
        </p>
      )}

      <div>
        <FormatToolbar textareaRef={textRef} value={text} onChange={setText} className="mb-1.5" />
        <textarea
          ref={textRef}
          value={text}
          onChange={(e) => setText(e.target.value)}
          className="h-32 w-full resize-y rounded-lg border border-slate-200 px-3 py-2 text-sm outline-none focus:border-brand-400 focus:ring-2 focus:ring-brand-100"
        />
        <div className="mt-1.5 flex flex-wrap gap-1.5">
          {rule.tokens.map((t) => (
            <button
              key={t.token}
              type="button"
              title={t.meaning}
              onClick={() => insertToken(t.token)}
              className="rounded-md bg-slate-100 px-2 py-1 text-xs font-medium text-slate-600 transition-colors hover:bg-brand-50 hover:text-brand-700"
            >
              {t.label ? (
                <>
                  {t.label} <span className="font-normal text-slate-400">{t.token}</span>
                </>
              ) : (
                t.token
              )}
            </button>
          ))}
          {!rule.custom && text !== rule.defaultText && (
            <button
              type="button"
              onClick={() => setText(rule.defaultText)}
              className="inline-flex items-center gap-1 rounded-md px-2 py-1 text-xs text-slate-400 hover:text-slate-600"
            >
              <RotateCcw className="h-3 w-3" /> Asl matn
            </button>
          )}
        </div>
      </div>

      {withImages && <BroadcastImagePicker value={images} onChange={setImages} onBusyChange={setUploading} />}

      {preview && (
        <div className="rounded-lg bg-slate-50 px-3 py-2 text-sm">
          {rule.eventDriven ? (
            <p className="mb-1 text-xs text-slate-500">Namuna — to'qima qiymatlar bilan, chek ostida shunday chiqadi:</p>
          ) : (
            <p className="mb-1 text-xs text-slate-500">
              Hozir ishga tushsa: <b className="text-slate-700">{preview.pupils}</b> o'quvchi, ota-onasi Telegramda —{' '}
              <b className="text-slate-700">{preview.withTelegram}</b>
              {preview.alreadySent > 0 && <>, allaqachon yuborilgan — {preview.alreadySent}</>}.
            </p>
          )}
          {preview.sample ? (
            <>
              {!rule.eventDriven && (
                <p className="mb-1 text-xs font-medium text-slate-400">Namuna ({preview.sampleFor}):</p>
              )}
              {!rule.eventDriven && images.length > 0 && (
                <div className="mb-2 flex flex-wrap gap-1.5">
                  {images.map((url, i) => (
                    <img key={`${url}-${i}`} src={url} alt="" className="h-16 w-16 rounded-md object-cover" />
                  ))}
                </div>
              )}
              <RichText html={preview.sample} className="text-slate-700" />
            </>
          ) : (
            <p className="text-xs text-slate-400">Hozir bu qoidaga mos o'quvchi yo'q.</p>
          )}
        </div>
      )}

      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-3">
        <p className="flex items-center gap-1.5 text-xs text-slate-400">
          <CalendarClock className="h-3.5 w-3.5" />
          {rule.eventDriven ? (
            `${EVENT_WHEN[rule.key] ?? 'Hodisa bo\'lganda'} — natijasi "Tarix va statistika" bo'limida`
          ) : rule.lastRunAt ? (
            <>
              Oxirgi: {fmtDateTime(rule.lastRunAt)} — yetdi {rule.lastSent}
              {rule.lastFailed > 0 && `, yetmadi ${rule.lastFailed}`}
              {rule.lastNoTelegram > 0 && `, Telegram yo'q ${rule.lastNoTelegram}`}
            </>
          ) : (
            'Hali ishga tushmagan'
          )}
        </p>
        <div className="flex gap-2">
          {isReport && (
            <Button
              variant="secondary"
              onClick={() => setSampleOpen((o) => !o)}
              title="O'quvchi va davrni tanlab hisobotni ko'rish — hech kimga yuborilmaydi"
            >
              <FileDown className="h-4 w-4" /> Namuna PDF
            </Button>
          )}
          <Button variant="secondary" onClick={() => void runPreview()} disabled={previewBusy}>
            <Eye className="h-4 w-4" /> {previewBusy ? 'Tekshirilmoqda…' : 'Namuna'}
          </Button>
          <Button
            variant="secondary"
            onClick={() => void runTestSend()}
            disabled={testBusy}
            title="Xabar faqat sizning Telegramingizga keladi (saqlangan rasmlar bilan) — ota-onalarga yuborilmaydi"
          >
            <Send className="h-4 w-4" /> {testBusy ? 'Yuborilmoqda…' : 'Menga sinov'}
          </Button>
          <Button onClick={() => void save()} disabled={busy || uploading || !dirty}>
            <Save className="h-4 w-4" /> Saqlash
          </Button>
        </div>
      </div>
      {isReport && sampleOpen && (
        <ReportSamplePanel monthly={rule.key === 'monthly_report'} onClose={() => setSampleOpen(false)} />
      )}
      {msg && <p className={cn('text-sm', msg.ok ? 'text-emerald-700' : 'text-red-600')}>{msg.text}</p>}
    </Card>
  )
}
