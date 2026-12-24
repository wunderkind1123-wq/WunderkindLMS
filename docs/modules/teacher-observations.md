# Rahbariyat kuzatuvi (teacher observations)

Mijoz, 2026-12-24: *"kamera kuzatuv natijalarini o'qituvchi profiliga yozib borish, lekin o'qituvchida
ko'rinmasin — faqat rahbariyat uchun"*. Rahbariyat kamerani **o'z qurilmasida** (telefon, kompyuter,
televizor) ko'radi; LMS faqat natijani yozadigan joy. Kameralar moduliga bog'lanmagan.

## Qarorlar (mijoz, 2026-12-24)

| Savol | Javob |
|---|---|
| Kim ko'radi/yozadi | direktor, o'rinbosarlar, adminlar; yana kimdir — rol orqali dostup |
| Telefondan yozish | moslashtirilgan forma yetadi (Telegram bot yo'q) |
| Toifalar | boshlang'ich ro'yxatni biz tayyorladik — `TeacherObservationCategories` (kodda) |
| Rasm | ixtiyoriy, bitta |
| Oqibati | hozircha faqat qayd; keyin jarima/maosh/reytingga ulanishi mumkin |

## Ruxsat

- Kalit: `teacherObservations` (Boshqaruv → Rollar → Boshqaruv → «Rahbariyat kuzatuvi»).
  To'liq — o'qish va yozish; `teacherObservations:view` — faqat o'qish.
- admin / superadmin — doim.
- Controller `[AdminPerm(..., GatedRead = true)]`: odatiy "har qanday xodim o'qiy oladi" qoidasi
  bu yerda **ishlamaydi**. O'qituvchi roli umuman o'tmaydi; kalit o'qituvchi rol kalitlarida yo'q.
- Yozuvni o'zgartirish/o'chirish — muallif yoki admin/superadmin.
- **O'zi haqida:** `teachers.user_id` = chaqiruvchi bo'lsa, o'sha o'qituvchi haqidagi yozuvlar unga
  ko'rinmaydi (ro'yxat, hisob, rasm), u o'zi haqida yoza olmaydi.

## Maxfiylik — qayerda YO'Q

O'qituvchi kabineti, Mini App, o'qituvchi API'lari, hisobotlar, KPI, umumiy qidiruv, AI (MCP — `app_ro`
allow-list'ida jadval yo'q). Audit jurnali (`TeacherObservation` qatorlari) — `AuditAccess.Apply`
ularni sukut bo'yicha yashiradi, faqat ruxsati borlarga ko'rsatadi.

Rasm: `uploads/private/observations/` — statik berilmaydi, faqat `GET .../{id}/photo`.

## API — `/api/admin/teacher-observations`

| Amal | Yo'l |
|---|---|
| Toifalar | `GET categories` |
| Ro'yxat + o'qituvchilar bo'yicha hisob | `GET ?teacherId&from&to&category&kind` (≤ 500 qator) |
| Yaratish (multipart, `photo` ixtiyoriy) | `POST` |
| Tahrirlash (`removePhoto`) | `PUT {id}` |
| O'chirish | `DELETE {id}` |
| Rasm | `GET {id}/photo` |

Jadval: `teacher_observations` (migratsiya `TeacherObservations`). Testlar: `TeacherObservationsTests`.

## Ekranlar

- Boshqaruv → «Rahbariyat kuzatuvi» (`/admin/boshqaruv/kuzatuv`) — davr, o'qituvchi, tur, toifa filtrlari;
  o'qituvchilar bo'yicha hisob; yozuvlar.
- O'qituvchi kartochkasi → «Kuzatuv» tab'i (faqat ruxsat bilan).
- O'qituvchini tanlash — yozib qidiriladi (`TeacherPicker`).
