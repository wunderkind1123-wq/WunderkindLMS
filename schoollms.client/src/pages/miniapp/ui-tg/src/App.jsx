/**
 * Mini App qobig'i: sessiya → rolga qarab panel.
 *
 * IKKI PANEL, BITTA ILOVA. Telegramda bitta bot va bitta Mini App bo'ladi,
 * kimligini esa server aytadi — shuning uchun o'qituvchi va ota-ona uchun
 * alohida ilova yasamaymiz, faqat panelni almashtiramiz.
 */
import { useEffect, useState } from 'react'
import { SessionProvider, useSession } from './lib/session'
import { api } from './lib/api'
import { clearOpenTarget, openTarget } from './lib/openTarget'
import { ErrorState, Loader } from './components/ui'
import { UpdateBar } from './components/UpdateBar'
import { TeacherPanel } from './screens/TeacherPanel'
import { ParentPanel } from './screens/ParentPanel'
import { LinkScreen } from './screens/LinkScreen'
import { BrowserLogin } from './screens/BrowserLogin'
import { StaffPortal } from './screens/StaffPortal'

const TEACHER_ROLES = ['teacher']
const PARENT_ROLES = ['parent', 'student']
// Veb-panelda ishlaydiganlar — Mini App ularni panelga parolsiz o'tkazadi (2026-09-25).
// HR topshiriqlari alohida panel EMAS (mijoz, 2026-09-28: "yo unisi yo bunisi
// bo'lmasdan"): xodim o'z ish joyiga kiradi, topshiriqlar u yerdagi menyuda —
// "Mening topshiriqlarim". O'qituvchida esa o'z panelidagi "Topshiriqlar" tabi.
const PANEL_ROLES = ['staff', 'admin', 'superadmin', 'cashier']
// «📋 Mening topshiriqlarim» kimda ochiladi (server: TelegramPanelKeys.TasksRoles).
const TASK_ROLES = ['teacher', 'staff', 'admin', 'superadmin']

/**
 * «📋 Mening topshiriqlarim» (?open=tasks, 2026-12-09) ota-ona yoki o'quvchi hisobi faol bo'lgan
 * Telegram'dan bosilsa — masalan farzandi maktabda o'qiydigan xodim: shu Telegram'da saqlangan
 * xodim hisobiga o'zi o'tadi (parolsiz, xuddi hisob almashtirgichdagidek), keyin topshiriqlar ochiladi.
 * Bunday hisob topilmasa yoki xato bo'lsa — odatdagi panel.
 * Qaytaradi: true — hali almashtirilmoqda (panelni chizmang).
 */
function useTasksAccount(status, user, switchAccount) {
  const [pending, setPending] = useState(() => openTarget() === 'tasks')

  useEffect(() => {
    if (!pending || status !== 'ready') return
    if (TASK_ROLES.includes(user?.role)) {
      setPending(false)
      return
    }
    let cancelled = false
    const giveUp = () => {
      if (cancelled) return
      clearOpenTarget()
      setPending(false)
    }
    api
      .get('/tg/accounts')
      .then((res) => {
        if (cancelled) return
        const staff = (res?.accounts || []).find((a) => !a.active && TASK_ROLES.includes(a.role))
        if (!staff) return giveUp()
        // muvaffaqiyatda sessiya yangi hisobga o'tadi — effekt qayta ishlab, pending'ni o'chiradi
        return switchAccount(staff.userId).catch(giveUp)
      })
      .catch(giveUp)
    return () => {
      cancelled = true
    }
  }, [pending, status, user, switchAccount])

  return pending && status === 'ready'
}

function Shell() {
  const { status, user, error, retry, adoptSession, switchAccount } = useSession()
  const switching = useTasksAccount(status, user, switchAccount)

  if (status === 'loading') return <Loader label="Kirilmoqda…" />
  if (switching) return <Loader label="Topshiriqlar ochilmoqda…" />

  // Telegramdan tashqarida — login va parol bilan. Bu demoga tayyorlanish va
  // brauzerdan tekshirish uchun; hech qanday chetlab o'tish yo'q.
  if (status === 'outside') return <BrowserLogin onSuccess={adoptSession} />

  if (status === 'unlinked') return <LinkScreen />

  if (status === 'error') return <ErrorState message={error} onRetry={retry} />

  // Keyed by the account: switching accounts (2026-10-08) mounts a fresh panel — no data of the previous one.
  if (TEACHER_ROLES.includes(user.role)) return <><UpdateBar /><TeacherPanel key={user.id} user={user} /></>
  if (PARENT_ROLES.includes(user.role)) return <><UpdateBar /><ParentPanel key={user.id} user={user} /></>
  if (PANEL_ROLES.includes(user.role)) return <StaffPortal user={user} />

  // Admin, kassir va xodim uchun Mini App yo'q — ular veb-panelda ishlaydi.
  // Jimgina bo'sh ekran ko'rsatishdan ko'ra sababini aytgan ma'qul.
  return (
    <ErrorState
      message={`Bu hisob (${user.role}) uchun Mini App yo'q. Veb-panelga kiring.`}
    />
  )
}

export function App() {
  return (
    <SessionProvider>
      <Shell />
    </SessionProvider>
  )
}
