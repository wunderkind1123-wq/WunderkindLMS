import { useEffect, useState } from 'react'
import type { Lead } from '@/types'
import { Modal } from '@/components/ui/Modal'
import { Button } from '@/components/ui/Button'
import { Input, Select, Textarea } from '@/components/ui/Input'
import { PhoneInput } from '@/components/ui/PhoneInput'
import { getSchoolYears } from '@/api/services/nextYear'
import { genderOptions, gradeOptions } from '@/config/constants'

export type LeadFormValues = Omit<Lead, 'id' | 'stage'>

interface Props {
  open: boolean
  onClose: () => void
  onSubmit: (values: LeadFormValues) => void
  /** Tahrirlash uchun mavjud lid, qo'shish uchun null */
  initial?: Lead | null
}

const empty: LeadFormValues = {
  fullName: '',
  gender: 'male',
  birthDate: '',
  parentFullName: '',
  parentPhone: '',
  targetGrade: 1,
  note: '',
  targetYear: '',
}

export function LeadFormModal({ open, onClose, onSubmit, initial }: Props) {
  const [form, setForm] = useState<LeadFormValues>(empty)
  const [years, setYears] = useState<string[]>([])

  useEffect(() => {
    if (!open) return
    getSchoolYears()
      .then((y) => setYears([y.current, y.next]))
      .catch(() => setYears([]))
  }, [open])

  useEffect(() => {
    if (!open) return
    // eslint-disable-next-line react-hooks/set-state-in-effect -- modal ochilganda formani initial bilan sinxronlash (maqsadli)
    setForm(
      initial
        ? {
            fullName: initial.fullName,
            gender: initial.gender,
            birthDate: initial.birthDate,
            parentFullName: initial.parentFullName,
            parentPhone: initial.parentPhone,
            targetGrade: initial.targetGrade,
            note: initial.note ?? '',
            targetYear: initial.targetYear ?? '',
          }
        : empty,
    )
  }, [open, initial])

  const update = <K extends keyof LeadFormValues>(key: K, value: LeadFormValues[K]) =>
    setForm((f) => ({ ...f, [key]: value }))

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault()
    if (!form.fullName.trim()) return
    onSubmit(form)
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title={initial ? 'Lidni tahrirlash' : 'Yangi lid'}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Bekor qilish
          </Button>
          <Button type="submit" form="lead-form">
            Saqlash
          </Button>
        </>
      }
    >
      <form id="lead-form" onSubmit={handleSubmit} className="space-y-4">
        <Input
          label="F.I.SH"
          required
          value={form.fullName}
          onChange={(e) => update('fullName', e.target.value)}
        />
        <div className="grid grid-cols-2 gap-4">
          <Select
            label="Jinsi"
            value={form.gender}
            onChange={(e) => update('gender', e.target.value as LeadFormValues['gender'])}
          >
            {genderOptions.map((g) => (
              <option key={g.value} value={g.value}>
                {g.label}
              </option>
            ))}
          </Select>
          <Input
            label="Tug'ilgan kun"
            type="date"
            value={form.birthDate}
            onChange={(e) => update('birthDate', e.target.value)}
          />
        </div>
        <Input
          label="Ota-onasi F.I.SH"
          value={form.parentFullName}
          onChange={(e) => update('parentFullName', e.target.value)}
        />
        <div className="grid grid-cols-2 gap-4">
          <PhoneInput
            label="Ota-onasi raqami"
            value={form.parentPhone}
            onChange={(v) => update('parentPhone', v)}
          />
          <Select
            label="Nechinchi sinfga"
            value={form.targetGrade}
            onChange={(e) => update('targetGrade', Number(e.target.value))}
          >
            {gradeOptions.map((g) => (
              <option key={g} value={g}>
                {g}-sinf
              </option>
            ))}
          </Select>
        </div>
        <Select
          label="O'quv yili"
          value={form.targetYear ?? ''}
          onChange={(e) => update('targetYear', e.target.value)}
        >
          <option value="">Belgilanmagan</option>
          {[...new Set([...years, form.targetYear])].filter(Boolean).map((y) => (
            <option key={y} value={y!}>
              {y}
            </option>
          ))}
        </Select>
        <Textarea
          label="Izoh"
          rows={3}
          value={form.note}
          onChange={(e) => update('note', e.target.value)}
        />
      </form>
    </Modal>
  )
}
