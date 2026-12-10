/**
 * E'lon (Telegram) va Push (Firebase) bo'limlari uchun umumiy tayyor xabar andozalari va
 * o'rinbosarlar. O'rinbosarlar yuborishda har bir o'quvchiga moslab to'ldiriladi (backend).
 */
export const messageTemplates: { label: string; text: string }[] = [
  {
    label: "Ota-onalar yig'ilishi",
    text: "Hurmatli ota-ona! {sinf} sinf ota-onalar yig'ilishi ___ kuni soat ___ da bo'lib o'tadi. Farzandingiz {fish}ning ishtiroki muhim. Iltimos, keling.",
  },
  {
    label: 'Darsga kelmayapti',
    text: "Hurmatli ota-ona! Farzandingiz {fish} ({sinf}) so'nggi kunlarda darslarga qatnashmayapti. Iltimos, sababini maktabga ma'lum qiling.",
  },
  {
    label: "O'zlashtirish pasaymoqda",
    text: "Hurmatli ota-ona! Farzandingiz {fish} ({sinf})ning o'zlashtirishi pasaymoqda. Iltimos, qulay vaqtda maktabga tashrif buyuring.",
  },
  {
    label: 'Qarzdorlik eslatmasi',
    text: "Hurmatli ota-ona! Farzandingiz {fish} ({sinf}) bo'yicha to'lov qarzi: {qarzdorlik}. Iltimos, to'lovni amalga oshiring.",
  },
  // Rahbariyat tasdiqlagan matnlar (2026-12-03 sinovi, tasdiq 2026-12-10). Rasmlarni E'lonning
  // rasm tanlagichidan qo'shing; ___ joylarini yuborishdan oldin to'ldiring.
  {
    label: '📸 Foto-hisobot: tadbir',
    text: "**Maktab hayotidan: ___**\n\nHurmatli ota-onalar! **___** kuni maktabimizda **___** bo'lib o'tdi.\nO'quvchilarimiz **___**.\n\nEng yorqin lahzalarni yuqoridagi rasmlarda ko'ring 👆\nFarzandlarimiz bilan faxrlanamiz!",
  },
  {
    label: '📸 Foto-hisobot: yutuqlar',
    text: "**Yutuqlarimiz**\n\nHurmatli ota-onalar! **___** yakunlandi.\nMaktabimizdan **___** nafar o'quvchi sovrinli o'rinlarni egalladi:\n• **___** (___) — ___, ___-o'rin\n• **___** (___) — ___, ___-o'rin\n\nG'oliblarni va ularning ustozlarini tabriklaymiz! 🎉",
  },
  {
    label: '📸 Foto-hisobot: sayohat',
    text: "**Sayohat: ___**\n\nHurmatli ota-onalar! **___** kuni **___** o'quvchilari **___** bo'ylab ekskursiyada bo'lishdi.\nBolalar **___**. Kun qiziqarli va mazmunli o'tdi!\n\nYuqoridagi rasmlarda — sayohatdan lavhalar 👆",
  },
  {
    label: '💬 Maslahat: imtihon',
    text: "**Ota-onalar uchun maslahat: imtihonga tayyorgarlik**\n\nHurmatli ota-onalar! Chorak yakuniga oz qoldi. Farzandingizga yordam berish uchun:\n• Kun tartibini saqlang — har kuni bir xil vaqtda dars qilish odat bo'lsin;\n• Katta mavzuni kichik qismlarga bo'lib takrorlang;\n• Tunda ko'p o'tirmasin — yaxshi uyqu xotirani mustahkamlaydi;\n• Natija emas, harakatini maqtang: \"Bugun ko'p ishlading, barakalla\".\n\nSavollaringiz bo'lsa, sinf rahbariga murojaat qiling.\nHurmat bilan, maktab psixologi **Akbarova Yodgoraxon**.",
  },
  {
    label: '💬 Maslahat: uyqu va telefon',
    text: "**Ota-onalar uchun maslahat: uyqu va telefon**\n\nHurmatli ota-onalar! Maktab yoshidagi bola kuniga 9–10 soat uxlashi kerak.\n• Uxlashdan 1 soat oldin telefon va planshetni yig'ishtiring;\n• Telefonni yotoq xonasida emas, boshqa xonada quvvatlang;\n• O'zingiz ham o'rnak bo'ling — oilaviy \"telefonsiz kechki ovqat\" odatini kiriting.\n\nYaxshi uxlagan bola darsda diqqatli va kayfiyati yaxshi bo'ladi.\nHurmat bilan, maktab psixologi **Akbarova Yodgoraxon**.",
  },
  {
    label: "💬 Maslahat: o'smir bilan muloqot",
    text: "**Ota-onalar uchun maslahat: o'smir bilan muloqot**\n\nHurmatli ota-onalar! O'smirlik davrida bola ko'pincha kamgap bo'lib qoladi — bu tabiiy holat.\n• \"Bugun nima bo'ldi?\" o'rniga aniqroq so'rang: \"Bugun nima qiziq bo'ldi?\";\n• Tinglang, darhol nasihat qilmang;\n• Birga vaqt o'tkazing — ovqat, sayr, umumiy mashg'ulot;\n• Xatosi uchun emas, harakati uchun gapiring.\n\nHurmat bilan, maktab psixologi **Akbarova Yodgoraxon**.",
  },
]

/** Matnga qo'yiladigan o'rinbosarlar — har o'quvchiga moslab to'ldiriladi. */
export const messageTokens: { token: string; label: string }[] = [
  { token: '{fish}', label: 'F.I.SH' },
  { token: '{sinf}', label: 'Sinf' },
  { token: '{qarzdorlik}', label: 'Qarzdorlik' },
  { token: '{balans}', label: 'Balans' },
  { token: '{tarkib}', label: 'Oy hisobi tarkibi' },
  { token: '{ota-ona}', label: 'Ota-ona' },
  { token: '{telefon}', label: 'Telefon' },
]
