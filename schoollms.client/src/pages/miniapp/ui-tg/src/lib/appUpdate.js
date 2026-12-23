/**
 * Ochiq turgan ilovani yangi versiyaga o'tkazish (mijoz, 2026-12-23: "biz o'zgartirganda darrov
 * o'zgaradigan qilish"). Avval ilova qayta ochilmaguncha eski kod bilan ishlayverardi.
 *
 * YANGI VERSIYA — serverdagi sahifa boshqa fayllarni ko'rsatsa: Vite har o'zgarishda fayl nomini
 * almashtiradi, ya'ni alohida versiya raqami kerak emas. Server javob bermasa — jim o'tamiz.
 *
 * O'ZI YANGILANADI faqat yo'qoladigan narsa bo'lmasa ({@link hasWork}); aks holda lenta chiqadi.
 * Qoida ataylab KENG: ekranda yozish maydoni yoki ochiq oyna bo'lsa — kutamiz, ya'ni yangi forma
 * qo'shgan odam buni eslab turishi shart emas. Maydonsiz to'ldiriladigan ekran (faqat tugmalar)
 * o'zini `data-unsaved` bilan belgilaydi (BoardingScreen).
 */
import { useEffect, useState } from 'react'
import { pendingRequests } from './api'
import { keepPanelKeyForReload } from './panelKey'
import { initDataFresh } from './telegram'

const PAGE = `${import.meta.env.BASE_URL}index.html`
const TRIED_KEY = 'tg_update_tried'
/** Ekran ochiq turganda serverdan so'rash oralig'i. */
const CHECK_MS = 2 * 60_000
/** Foydalanuvchi ekranga tegmay turishi kerak bo'lgan vaqt — barmoq ostida sahifa almashmasin. */
const IDLE_MS = 5_000

const ASSET = /(?:src|href)="([^"]*\/assets\/[^"]+)"/g

/** Shu ochilgan sahifaning fayllari — modul yuklanishida, keyin qo'shilganlari aralashmasin. */
const loaded = new Set(
  [...document.querySelectorAll('script[src], link[href]')]
    .map((el) => el.getAttribute('src') || el.getAttribute('href'))
    .filter((url) => url.includes('/assets/')),
)

/** Yangi versiya bo'lsa — uning belgisi (fayl nomlari), aks holda null. */
async function newVersion() {
  if (loaded.size === 0) return null // ishlab chiqish serveri
  try {
    const res = await fetch(PAGE, { cache: 'no-cache' })
    if (!res.ok) return null
    const files = [...(await res.text()).matchAll(ASSET)].map((m) => m[1])
    return files.some((f) => !loaded.has(f)) ? files.join(' ') : null
  } catch {
    return null
  }
}

/** Qayta yuklansa yo'qoladigan narsa bormi. */
function hasWork() {
  return (
    pendingRequests() > 0 ||
    document.querySelector('input, textarea, select, [contenteditable="true"], [role="dialog"], [data-unsaved]') !== null
  )
}

/** Bitta versiyaga o'zi bir marta urinadi: eski sahifa keshdan qaytsa, ilova aylanib qolmasin. */
function firstTry(version) {
  try {
    if (sessionStorage.getItem(TRIED_KEY) === version) return false
    sessionStorage.setItem(TRIED_KEY, version)
    return true
  } catch {
    return false
  }
}

/** Yangilash. Bot tugmasidan kirilgan bo'lsa, kalit ham birga o'tadi. */
export function reloadApp() {
  keepPanelKeyForReload()
  window.location.reload()
}

/** Yangi versiya bor, lekin o'zi yangilanmadi: `'reload'` — tugma, `'reopen'` — yopib ochish kerak. */
export function useAppUpdate() {
  const [notice, setNotice] = useState(null)

  useEffect(() => {
    let version = null
    let checking = false
    let lastCheck = Date.now()
    let lastTouch = 0

    const apply = (justReturned) => {
      if (!version || document.hidden) return
      if (!justReturned && Date.now() - lastTouch < IDLE_MS) return
      // Telegram imzosi 24 soat yaraydi: undan keyin qayta yuklansa, ilova kira olmay qolardi.
      if (!initDataFresh()) return setNotice('reopen')
      if (hasWork() || !firstTry(version)) return setNotice('reload')
      reloadApp()
    }
    const check = async (justReturned) => {
      if (checking || document.hidden) return
      checking = true
      lastCheck = Date.now()
      version = (await newVersion()) ?? version
      checking = false
      apply(justReturned)
    }
    const touched = () => {
      lastTouch = Date.now()
    }
    const onVisible = () => {
      if (!document.hidden) void check(true)
    }
    const timer = window.setInterval(() => {
      if (!version && Date.now() - lastCheck >= CHECK_MS) void check(false)
      else apply(false)
    }, 2_000)

    const touches = ['pointerdown', 'keydown', 'scroll', 'touchmove']
    for (const name of touches) document.addEventListener(name, touched, { capture: true, passive: true })
    document.addEventListener('visibilitychange', onVisible)
    return () => {
      window.clearInterval(timer)
      for (const name of touches) document.removeEventListener(name, touched, { capture: true })
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [])

  return notice
}
