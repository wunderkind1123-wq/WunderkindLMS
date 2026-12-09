/**
 * O'QITUVCHI PANELI — qobiq.
 *
 * Qobiq uchta ish qiladi va boshqa hech narsa: profil bilan meta'ni BIR MARTA
 * oladi (har tab o'zi so'ramasin), faol tabni saqlaydi va tab panelini chizadi.
 * Har tabning mazmuni `teacher/*.jsx` da.
 *
 * BIR XIL MENYU (mijoz, 2026-10-07: "o'qituvchi bo'lsa bo'ldi, hammasida bir xil menu, bir xil oynalar
 * ochilishi kerak"). Pastki panel HAR BIR o'qituvchida bir xil beshta tab — fani, sinf rahbarligi,
 * ruxsati yoki HR qatori bor-yo'qligidan qat'i nazar. Ruxsati olib qo'yilgan bo'lim yashirilmaydi:
 * tab o'z joyida, ichida "bo'lim yopiq" deb yoziladi (server baribir 403 qaytaradi).
 */
import { useEffect, useState } from 'react'
import { BookOpenCheck, CalendarDays, ClipboardCheck, Home, ListChecks, Lock } from 'lucide-react'
import { Card, EmptyState, ErrorState, Hero, Loader, Screen, TabBar } from '../components/ui'
import { useAsync } from '../lib/useAsync'
import { teacherApi } from '../lib/teacherApi'
import { hrApi } from '../lib/hrApi'
import { clearOpenTarget, openTarget } from '../lib/openTarget'
import { TodayTab } from './teacher/TodayTab'
import { AttendanceTab } from './teacher/AttendanceTab'
import { ScheduleTab } from './teacher/ScheduleTab'
import { BoardingScreen } from './teacher/BoardingScreen'
import { SeasonalScreen } from './teacher/SeasonalScreen'
import { BlockExamsScreen } from './teacher/BlockExamsScreen'
import { InterimTestsScreen } from './teacher/InterimTestsScreen'
import { CurriculumScreen } from './teacher/CurriculumScreen'
import { QuestionBanksScreen } from './teacher/QuestionBanksScreen'
import { HomeroomLeaderboardScreen } from './teacher/HomeroomLeaderboardScreen'
import { AssignmentsTab } from './teacher/AssignmentsTab'
import { HrTab } from './hr/HrTab'

/** `perm` — shu tab ichini ochish uchun kerakli ruxsat (null = hammaga). Tab o'zi doim ko'rinadi. */
const TABS = [
  { value: 'home', label: 'Bugun', icon: Home, perm: null },
  // "Jurnal": davomat va baho bitta ro'yxatda (mijoz, 2026-09-29).
  { value: 'attendance', label: 'Jurnal', icon: ClipboardCheck, perm: 'journal' },
  { value: 'schedule', label: 'Jadval', icon: CalendarDays, perm: 'schedule' },
  // O'quvchilarga vazifalar (mijoz, 2026-10-12): test, yozma, fayl, video — "Topshiriqlar" HR'niki.
  { value: 'tasks', label: 'Vazifalar', icon: BookOpenCheck, perm: 'assignments' },
  // No 'Maosh' tab (client, 2026-09-28): teachers do not see their salary; the server refuses it too.
  // "Xabarlar" (guruh chati) olib tashlandi (mijoz, 2026-10-11): chat faqat admin panelida.
]

/**
 * HR topshiriqlari (hr-tasks.md §8) — doim oxirgi tab (o'quvchi vazifalari — alohida "Vazifalar" tabi). Ichi `GET /hr/me` javobiga qarab:
 * xodim qatori bo'lsa topshiriqlar, bo'lmasa "topshiriq yo'q".
 */
const HR_TAB = { value: 'hr', label: 'Topshiriqlar', icon: ListChecks, perm: null }
const ALL_TABS = [...TABS, HR_TAB]

/** The same tab for everyone; inside — why it is empty for this teacher. */
function Closed({ title, note }) {
  return (
    <Screen>
      <Hero title={title} subtitle="Bo'lim" />
      <Card>
        <EmptyState icon={<Lock className="h-9 w-9" />} title="Bo'lim yopiq" note={note} />
      </Card>
    </Screen>
  )
}

export function TeacherPanel() {
  const ctx = useAsync(() => Promise.all([teacherApi.profile(), teacherApi.meta()]), [])
  // Panelni KUTTIRMAYDI: javob kelguncha beshta tab, xodim bo'lsa oltinchisi qo'shiladi.
  // Har qanday xato — "tab yo'q" (o'qituvchi paneli o'zgarishsiz qoladi).
  const hr = useAsync(() => hrApi.probe().catch(() => null), [])
  const hrMe = hr.data
  const hrLoading = hr.loading && hr.data === null
  // Botdagi «📋 Mening topshiriqlarim» tugmasidan (?open=tasks, 2026-12-09) — darhol "Topshiriqlar" tabi.
  const [tab, setTab] = useState(() => (openTarget() === 'tasks' ? 'hr' : 'home'))
  useEffect(() => clearOpenTarget(), [])
  // "Bugun" dan darsga bosilganda davomat o'sha darsda ochilishi uchun.
  const [focusLesson, setFocusLesson] = useState(null)
  // Komendant (2026-10-12): "Bugun" dagi kartadan ochilgan yo'qlama — 'evening' | 'dorm' | null.
  // Alohida tab emas: pastki menyu hammada bir xil qoladi.
  const [boarding, setBoarding] = useState(null)
  // Mavsumiy baholash (2026-10-28): "Bugun" dagi kartadan — xuddi Komendant kabi, alohida tab emas.
  const [seasonal, setSeasonal] = useState(false)
  // Blok test natijalari (2026-11-03): "Bugun" dagi kartadan.
  const [blockExams, setBlockExams] = useState(false)
  // Oraliq testlar (2026-11-10): "Bugun" dagi kartadan.
  const [interimTests, setInterimTests] = useState(false)
  const [curriculum, setCurriculum] = useState(false)
  // Test savollarim (2026-11-26): "Bugun" dagi kartadan.
  const [questionBanks, setQuestionBanks] = useState(false)
  // Liderbord (2026-11-27): sinf rahbariga, "Bugun" dagi kartadan — faqat ko'rish.
  const [leaderboard, setLeaderboard] = useState(false)

  if (ctx.loading && ctx.data === null) {
    return (
      <Screen>
        <Loader label="Panel yuklanmoqda…" />
      </Screen>
    )
  }
  if (ctx.error) {
    return (
      <Screen>
        <ErrorState message={ctx.error} onRetry={ctx.reload} />
      </Screen>
    )
  }

  const [profile, meta] = ctx.data
  const perms = profile?.permissions || []
  const allowed = (value) => {
    const t = ALL_TABS.find((x) => x.value === value)
    return !t?.perm || perms.includes(t.perm)
  }
  const closedNote = "Bu bo'lim siz uchun hali ochilmagan. Maktab administratoriga murojaat qiling."
  const active = tab

  const openAttendance = (lesson) => {
    setFocusLesson(lesson)
    setTab('attendance')
  }

  const change = (next) => {
    if (next !== 'attendance') setFocusLesson(null)
    setBoarding(null)
    setSeasonal(false)
    setBlockExams(false)
    setInterimTests(false)
    setCurriculum(false)
    setQuestionBanks(false)
    setLeaderboard(false)
    setTab(next)
  }

  return (
    <>
      {active === 'home' && !boarding && !seasonal && !blockExams && !interimTests && !curriculum && !questionBanks && !leaderboard && (
        <TodayTab
          profile={profile}
          meta={meta}
          onOpenAttendance={openAttendance}
          onOpenBoarding={setBoarding}
          onOpenSeasonal={() => setSeasonal(true)}
          onOpenBlockExams={() => setBlockExams(true)}
          onOpenInterimTests={() => setInterimTests(true)}
          onOpenCurriculum={() => setCurriculum(true)}
          onOpenQuestionBanks={() => setQuestionBanks(true)}
          onOpenLeaderboard={() => setLeaderboard(true)}
        />
      )}
      {active === 'home' && seasonal && <SeasonalScreen profile={profile} onBack={() => setSeasonal(false)} />}
      {active === 'home' && blockExams && <BlockExamsScreen onBack={() => setBlockExams(false)} />}
      {active === 'home' && interimTests && <InterimTestsScreen onBack={() => setInterimTests(false)} />}
      {active === 'home' && curriculum && <CurriculumScreen onBack={() => setCurriculum(false)} />}
      {active === 'home' && questionBanks && <QuestionBanksScreen onBack={() => setQuestionBanks(false)} />}
      {active === 'home' && leaderboard && <HomeroomLeaderboardScreen onBack={() => setLeaderboard(false)} />}
      {active === 'home' && boarding && (
        <BoardingScreen
          key={boarding}
          profile={profile}
          meta={meta}
          session={boarding}
          onSession={setBoarding}
          onBack={() => setBoarding(null)}
        />
      )}
      {active !== 'home' && active !== 'hr' && !allowed(active) && (
        <Closed title={ALL_TABS.find((t) => t.value === active)?.label ?? ''} note={closedNote} />
      )}
      {active === 'attendance' && allowed('attendance') && (
        <AttendanceTab
          profile={profile}
          meta={meta}
          focusLesson={focusLesson}
          onClearFocus={() => setFocusLesson(null)}
        />
      )}
      {active === 'schedule' && allowed('schedule') && <ScheduleTab meta={meta} />}
      {active === 'tasks' && allowed('tasks') && <AssignmentsTab />}
      {active === 'hr' &&
        (hrMe ? (
          <HrTab me={hrMe} />
        ) : hrLoading ? (
          <Screen>
            <Loader label="Topshiriqlar yuklanmoqda…" />
          </Screen>
        ) : (
          <Screen>
            <Hero title="Topshiriqlar" subtitle="HR" />
            <Card>
              <EmptyState
                icon={<ListChecks className="h-9 w-9" />}
                title="Topshiriq yo'q"
                note="Sizga hali HR topshiriqlari biriktirilmagan."
              />
            </Card>
          </Screen>
        ))}

      <TabBar tabs={ALL_TABS} value={active} onChange={change} />
    </>
  )
}
