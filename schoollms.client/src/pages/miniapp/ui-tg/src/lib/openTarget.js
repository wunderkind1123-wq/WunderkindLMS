/**
 * Qaysi bo'lim to'g'ridan-to'g'ri ochilsin (`?open=…`), 2026-12-09.
 *
 * Botdagi «📋 Mening topshiriqlarim» tugmasi va ertalabki topshiriqlar ro'yxati
 * tagidagi «📋 Topshiriqlarni ochish» tugmasi Mini App'ni `?open=tasks` bilan
 * ochadi: o'qituvchida — "Topshiriqlar" tabi, xodim va rahbariyatda — veb-paneldagi
 * "Mening topshiriqlarim" sahifasi.
 *
 * Modul yuklanishi bilan manzildan olib tashlanadi (xuddi `panelKey.js` kabi) va
 * BIR MARTA ishlatiladi: akkaunt almashtirilsa yoki panel qayta chizilsa, odatdagi
 * bosh sahifa ochiladi.
 */

const PARAM = 'open'
const KNOWN = new Set(['tasks'])

function capture() {
  try {
    const url = new URL(window.location.href)
    const value = url.searchParams.get(PARAM)
    if (value === null) return ''
    url.searchParams.delete(PARAM)
    window.history.replaceState(window.history.state, '', url.pathname + url.search + url.hash)
    return KNOWN.has(value.trim()) ? value.trim() : ''
  } catch {
    return ''
  }
}

let target = capture()

/**
 * `'tasks'` yoki `''`. O'qish hech narsani o'zgartirmaydi (StrictMode `useState`
 * boshlang'ich funksiyasini ikki marta chaqiradi) — ishlatib bo'lgach
 * {@link clearOpenTarget} ni effektdan chaqiring.
 */
export function openTarget() {
  return target
}

export function clearOpenTarget() {
  target = ''
}
