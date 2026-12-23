import { reloadApp, useAppUpdate } from '../lib/appUpdate'

/** "Yangi versiya chiqdi" lentasi — ekranda ish bo'lgani uchun ilova o'zi yangilanmaganda (lib/appUpdate.js). */
export function UpdateBar() {
  const notice = useAppUpdate()
  if (!notice) return null
  return (
    <div role="status" className="sticky top-0 z-30 flex items-center gap-3 bg-brand-ink px-4 py-2.5 text-white">
      <p className="min-w-0 flex-1 text-[13px] leading-snug">
        <b>Yangi versiya chiqdi.</b>{' '}
        {notice === 'reopen' ? 'Ishingizni saqlab, ilovani yopib qayta oching.' : 'Avval ishingizni saqlang, keyin yangilang.'}
      </p>
      {notice === 'reload' && (
        <button
          type="button"
          onClick={reloadApp}
          className="shrink-0 rounded-full bg-brand px-3.5 py-2 text-[13px] font-bold text-brand-ink"
        >
          Yangilash
        </button>
      )}
    </div>
  )
}
