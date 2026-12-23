/**
 * Blok test natijalari — o'qituvchi ekranining yordamchilari (mijoz, 2026-11-03).
 *
 * `pages/teacher/ui-web/src/lib/blockExams.js` ning nusxasi (har ilova alohida yig'iladi, `seasonal.js`
 * kabi). Faqat kiritish gigiyenasi — ballni server hisoblaydi.
 */

/** DTM bo'limi (30 × 3,1): katakka to'g'ri javoblar soni yoziladi, ball emas. */
export function isWeighted(column) {
  return column.pointsPerCorrect != null && column.questionCount != null
}

function storedValue(row, column) {
  // A credited cell that still holds the certificate has no test result of its own.
  const credit = creditOf(row, column)
  if (credit && !credit.usesTest) return null
  const value = isWeighted(column) ? row.correct?.[column.sectionId] : row.scores?.[column.sectionId]
  return value ?? null
}

// ---------------------------------------------------------------------------
//  Sertifikat yoki test natijasi (mijoz, 2026-12-23): sertifikati bor o'quvchida o'qituvchi
//  qaysi biri hisoblanishini tanlaydi — test bali sertifikatnikidan yuqori bo'lsa, test qoladi.
// ---------------------------------------------------------------------------

const modeKey = (column) => `${column.sectionId}:mode`

/** 'cert' | 'test' — what the cell counts now (the draft, else what is stored). */
export function cellMode(row, column, drafts) {
  const credit = creditOf(row, column)
  if (!credit) return 'test'
  return drafts[row.participantId]?.[modeKey(column)] ?? (credit.usesTest ? 'test' : 'cert')
}

export function setModeDraft(drafts, row, column, mode) {
  return { ...drafts, [row.participantId]: { ...(drafts[row.participantId] || {}), [modeKey(column)]: mode } }
}

/** Points the typed text would give: correct × weight, or the points themselves; null when unreadable. */
export function typedPoints(column, text) {
  const value = parseCell(text)
  if (value === null || Number.isNaN(value)) return null
  return isWeighted(column) ? Math.round(value * column.pointsPerCorrect * 100) / 100 : value
}

export function formatNumber(value) {
  return String(value).replace('.', ',')
}

/** "1-blok · Tarix", ustun tagiga "30 savol × 3,1". */
export function columnTitle(column) {
  return column.block ? `${column.block}-blok · ${column.name}` : column.name
}

export function columnHint(column) {
  return isWeighted(column)
    ? `${column.questionCount} savol × ${formatNumber(column.pointsPerCorrect)}`
    : `maks. ${formatNumber(column.maxScore)}`
}

function parseCell(text) {
  const t = String(text ?? '').trim().replace(',', '.')
  if (!t) return null
  return /^\d+(\.\d{1,2})?$/.test(t) ? Number(t) : Number.NaN
}

export function cellText(row, column, drafts) {
  const typed = drafts[row.participantId]?.[column.sectionId]
  if (typed !== undefined) return typed
  const stored = storedValue(row, column)
  return stored === null ? '' : formatNumber(stored)
}

export const rowLocked = (row) => row.status === 'absent' || row.status === 'cancelled' || row.status === 'in_progress'

export const creditOf = (row, column) => row.credits?.[column.sectionId] ?? null

/** Katakni nega saqlab bo'lmaydi — yoki `null`. */
export function cellProblem(row, column, text) {
  const value = parseCell(text)
  if (value === null) {
    return storedValue(row, column) === null ? null : "Bo'sh qoldirib bo'lmaydi — 0 kiriting"
  }
  if (Number.isNaN(value)) return 'Son kiriting'
  if (isWeighted(column)) {
    return Number.isInteger(value) && value <= column.questionCount
      ? null
      : `To'g'ri javoblar 0 dan ${column.questionCount} gacha butun son`
  }
  return value <= column.maxScore ? null : `Ball 0 dan ${formatNumber(column.maxScore)} gacha`
}

/** Tahrir holati: xatolar soni va faqat o'zgargan qatorlardan iborat so'rov. */
export function analyse(table, drafts) {
  const problems = new Map()
  const rows = []
  for (const row of table.rows) {
    if (rowLocked(row)) continue
    const scores = []
    for (const column of table.columns) {
      const credit = creditOf(row, column)
      if (credit) {
        const mode = cellMode(row, column, drafts)
        const wasTest = Boolean(credit.usesTest)
        if (mode === 'cert') {
          if (wasTest) scores.push({ sectionId: column.sectionId, useCertificate: true })
          continue
        }
        const text = cellText(row, column, drafts)
        const value = parseCell(text)
        const problem = value === null ? 'Test natijasini kiriting' : cellProblem(row, column, text)
        if (problem) {
          problems.set(`${row.participantId}:${column.sectionId}`, problem)
          continue
        }
        if (wasTest && value === storedValue(row, column)) continue
        scores.push(
          isWeighted(column)
            ? { sectionId: column.sectionId, correct: value, useCertificate: false }
            : { sectionId: column.sectionId, points: value, useCertificate: false },
        )
        continue
      }
      if (drafts[row.participantId]?.[column.sectionId] === undefined) continue
      const text = drafts[row.participantId][column.sectionId]
      const problem = cellProblem(row, column, text)
      if (problem) {
        problems.set(`${row.participantId}:${column.sectionId}`, problem)
        continue
      }
      const value = parseCell(text)
      if (value === null || value === storedValue(row, column)) continue
      scores.push(isWeighted(column) ? { sectionId: column.sectionId, correct: value } : { sectionId: column.sectionId, points: value })
    }
    if (scores.length > 0) rows.push({ participantId: row.participantId, scores, absent: false })
  }
  return { problems, rows }
}

function serverMessage(err) {
  const m = err && err.body && typeof err.body.message === 'string' ? err.body.message.trim() : ''
  if (!m || m.startsWith('<') || m.length > 300) return null
  return m
}

/** `ApiError` → bitta o'zbekcha gap; serverning `{ message }` i ustun. */
export function blockExamErrorMessage(err) {
  const status = err && typeof err.status === 'number' ? err.status : -1
  if (status === 0) return "Serverga ulanib bo'lmadi. Internet aloqasini tekshiring."
  if (status >= 500) return "Serverda xatolik. Birozdan so'ng qayta urinib ko'ring."
  return serverMessage(err) || err?.message || 'Xatolik yuz berdi'
}
