# Kelgusi yilga yozilish

Mijoz qarori, 2026-12-25: pulsiz, faqat yangi bolalar (hozirgi o'quvchilar tasdig'i so'ralmaydi).

- `leads.target_year` — "2027-2028"; NULL = belgilanmagan. Formada joriy va kelgusi yil tanlanadi, kartada belgi chiqadi.
- Sahifa: `/admin/leads/kelgusi-yil`, ruxsat `leads`. API: `GET /api/admin/leads/next-year`,
  `GET …/years`, `PUT …/first-grade-seats`.
- Joriy yil: `school_meta.current_year` ("Yangi o'quv yiliga o'tish" yozadi), bo'sh bo'lsa sana bo'yicha (1-sentabrdan).
- N-sinf joyi = bugungi (N−1)-sinflar sig'imi − faol o'quvchilari − yozilganlar. Sig'imi yo'q sinf bo'lsa "—".
- 1-sinf joyi `first_grade_plans` da; yozilmagan bo'lsa bugungi 1-sinflar sig'imi.
- Nomida "rad" so'zi bor ustundagi va qabuldan rad etilgan lid ro'yxatda ko'rinadi, joy egallamaydi.
- Kelgusi yil lidini "O'quvchiga aylantirish" oldidan ogohlantirish chiqadi; taqiq emas.

Hisobga olinmagan: ketadigan o'quvchilar, sinf qo'shilishi yoki bo'linishi.
