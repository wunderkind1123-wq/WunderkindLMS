import { api } from '../client'

/** O'quv yillari "2027-2028" ko'rinishida; joriysini server aytadi. */
export interface SchoolYears {
  current: string
  next: string
}

export interface NextYearGrade {
  grade: number
  /** null — sig'imi kiritilmagan sinf bor. */
  seats: number | null
  staying: number
  applied: number
  left: number | null
}

export interface NextYearLead {
  id: string
  fullName: string
  birthDate: string
  parentFullName: string
  parentPhone: string
  targetGrade: number
  note: string | null
  stageTitle: string
  rejected: boolean
}

export interface NextYearIntake {
  currentYear: string
  nextYear: string
  firstGradeSeatsPlanned: boolean
  leadsWithoutYear: number
  grades: NextYearGrade[]
  leads: NextYearLead[]
}

export async function getSchoolYears(): Promise<SchoolYears> {
  return (await api.get<SchoolYears>('/admin/leads/next-year/years')).data
}

export async function getNextYearIntake(): Promise<NextYearIntake> {
  return (await api.get<NextYearIntake>('/admin/leads/next-year')).data
}

export async function setFirstGradeSeats(seats: number): Promise<void> {
  await api.put('/admin/leads/next-year/first-grade-seats', { seats })
}
