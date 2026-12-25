import type { LucideIcon } from 'lucide-react'
import {
  Megaphone,
  FileBadge,
  CalendarCheck,
  FlaskConical,
  LayoutDashboard,
  GraduationCap,
  NotebookText,
  CalendarRange,
  ClipboardList,
  Wallet,
  MessageSquare,
  ClipboardCheck,
  Settings,
  BarChart3,
  Building2,
  BookOpen,
  ShieldAlert,
  Newspaper,
  ListChecks,
  NotebookPen,
  Trophy,
  FileQuestion,
} from 'lucide-react'
import type { Role } from '@/types'
import { SHOW_PARENT_FINANCE } from './flags'

export interface NavChild {
  label: string
  to: string
  /**
   * Yonga ochiladigan panel ichidagi ustun sarlavhasi (EduSchool naqshi:
   * "O'QUV JARAYONI", "O'QUVCHILAR", "HUJJATLAR"). Berilmasa — bolalar
   * bitta ustunda, sarlavhasiz chiqadi.
   */
  group?: string
  /** NavLink exact match (faqat shu manzilda faol) */
  end?: boolean
  /** Faqat shu rollarga ko'rinadi (yo'q = barcha rollarga) */
  roles?: Role[]
  /** Ruxsat kaliti — xodim (staff) shu bo'limga ega bo'lsagina ko'rinadi */
  perm?: string
}

export interface NavItem {
  label: string
  to: string
  icon: LucideIcon
  children?: NavChild[]
  /** Bo'lim ruxsat kaliti (o'qituvchi/xodim filtri uchun; yo'q = har doim ko'rinadi) */
  perm?: string
  /** Faqat shu rollarga ko'rinadi (yo'q = barcha rollarga) */
  roles?: Role[]
}

/** Har bir rol uchun yon menyu (sidebar) elementlari */
export const navByRole: Record<Role, NavItem[]> = {
  // ==========================================================================
  //  TARTIB EDUSCHOOL BILAN BIR XIL (mijoz talabi, 2026-09-13).
  //  Maqsad ro'yxati va farqlar: docs/MENU-PARITY.md
  //
  //  Hali qurilmagan modullar (Topshiriqlar/xodim vazifalari, Imtihonlar,
  //  Qabul, Gamifikatsiya, Blok Test, WareHouse) bu yerda YO'Q — bo'sh menyu
  //  yozuvi ishlamaydigan sahifaga olib borardi. Har biri o'z o'rniga
  //  qo'shiladi; o'rni MENU-PARITY.md da belgilangan.
  // ==========================================================================
  admin: [
    // TARTIB EduSchool'ning yon menyusidan olingan (mijoz ko'rsatgan ekran,
    // 2026-09-18): Dashboard · Lidlar · Moliya · Jurnal · O'quv bo'limi ·
    // Dars jadvali · Chat · HR · Analitika · Boshqaruv · Xulq-atvor ·
    // Sozlamalar. Ularda bor-u bizda hali qurilmagan bo'limlar (Topshiriqlar,
    // Gamifikatsiya, Qabul, Imtihonlar, Blok Test) menyuda YO'Q — bo'sh
    // sahifaga olib boradigan yozuv yo'q yozuvdan battar (MENU-PARITY.md).
    //
    // Bizda bor-u ularda yo'q uchtasi (Davomat, Keldi-ketdi, Ilova) OXIRIGA,
    // Sozlamalardan oldin qo'yilgan — shunda EduSchool ketma-ketligi
    // boshidan Xulq-atvorgacha uzilmay o'qiladi.
    // Mijoz, 2026-09-24: "bosh sahifa ham role uchun ... bazilarga u sahifa uchun ham dostup bo'lmaydi".
    { label: 'Bosh sahifa', to: '/admin', icon: LayoutDashboard, perm: 'dashboard' },
    // Own HR tasks as a SEPARATE menu of everyone's own panel (client, 2026-09-28: tasks sit
    // beside the usual menus, not instead of them). No key: every employee has an HR row
    // (auto-sync); without one the page explains. Not part of the role catalog.
    { label: 'Mening topshiriqlarim', to: '/admin/hr/mening-topshiriqlarim', icon: ListChecks, roles: ['staff', 'admin', 'superadmin'] },
    // Mijoz, 2026-09-22: "leadlar bo'limi uchun voronka kerakmas" — menyuda faqat
    // doska, ichki ro'yxatsiz. `/admin/leads/funnel` sahifasi o'chirilmadi (manzil
    // ishlaydi), faqat menyudan olindi; voronka bosh sahifada vidjet sifatida qoladi.
    // Mijoz, 2026-11-04: Lidlar va Chatbot bitta «Marketing» bo'limi ichida (ikki ustun).
    // Sahifa manzillari va ruxsat kalitlari (`leads`, `chatbot`) o'zgarmagan — rollardagi
    // sahifa ruxsatlari ham shu manzillarga bog'langan. `to` — faollik prefiksi uchun; ataylab
    // `/admin/marketing` emas, aks holda Sozlamalardagi «Sotuv va marketing» ham bu bo'limni yoqardi.
    // Chatbot — Instagram/Telegram AI sotuv agenti, panel ramkada (docs/modules/chatbot.md);
    // Sozlamalar-turidagi sahifalarni panelning o'zi faqat chatbot `admin`iga ochadi.
    {
      label: 'Marketing',
      to: '/admin/leads',
      icon: Megaphone,
      children: [
        { label: 'Lidlar', to: '/admin/leads', end: true, perm: 'leads', group: 'LIDLAR' },
        { label: 'Kelgusi yil', to: '/admin/leads/kelgusi-yil', perm: 'leads', group: 'LIDLAR' },
        { label: 'Umumiy ko\'rinish', to: '/admin/chatbot', end: true, perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Suhbatlar', to: '/admin/chatbot/inbox', perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Leadlar', to: '/admin/chatbot/leads', perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Voronka', to: '/admin/chatbot/funnel', perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Formalar', to: '/admin/chatbot/forms', perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Bilim bazasi', to: '/admin/chatbot/knowledge', perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Bot menyusi', to: '/admin/chatbot/bot-menu', perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Sinov', to: '/admin/chatbot/playground', perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Sozlamalar', to: '/admin/chatbot/settings', perm: 'chatbot', group: 'CHATBOT' },
        { label: 'Foydalanuvchilar', to: '/admin/chatbot/users', perm: 'chatbot', group: 'CHATBOT' },
      ],
    },
    // Olimpiada (docs/modules/olympiad.md, 2026-11-16): tashqi bolalar uchun bepul olimpiadalar — alohida bot,
    // QR bilan kirish, natija va sertifikat. «Kirish (QR)» — o'z kaliti (`olympiadCheckin`): imtihon kuni
    // eshikdagi xodimga faqat shu sahifa beriladi.
    {
      label: 'Olimpiada',
      to: '/admin/olimpiada',
      icon: Trophy,
      children: [
        { label: 'Tadbirlar', to: '/admin/olimpiada', end: true, perm: 'olympiad', group: 'TADBIRLAR' },
        { label: 'Kirish (QR)', to: '/admin/olimpiada/kirish', perm: 'olympiadCheckin', group: 'TADBIRLAR' },
        { label: 'Ishtirokchilar', to: '/admin/olimpiada/ishtirokchilar', perm: 'olympiad', group: 'BAZA' },
        { label: 'Rassilka', to: '/admin/olimpiada/rassilka', perm: 'olympiad', group: 'ALOQA' },
        { label: 'Sozlamalar', to: '/admin/olimpiada/sozlamalar', perm: 'olympiad', group: 'SOZLAMALAR' },
      ],
    },
    {
      label: 'Moliya',
      to: '/admin/finance',
      icon: Wallet,
      perm: 'finance',
      children: [
        // BU RO'YXAT EduSchool'ning Moliya menyusining AYNAN O'ZI — mijoz
        // 2026-09-18 da: "eduschool bilan bir xil bo'lsin". O'zimiz qo'shgan
        // yozuvlar (Umumiy, To'lov toifalari, Obunalar, Chegirmalar,
        // Chiqimlar, Qarzdor holatlari, Qaytarimlar, Moliya sozlamalari,
        // Kassa kuni) menyudan OLIB TASHLANDI. Ekranlarning o'zi va
        // marshrutlari joyida — EduSchool ham ularni katalog sifatida
        // "Moliya sozlamalari" ichidan ochadi (finance-parity.md §2.14),
        // menyuda alohida yozuv qilmaydi.
        //
        // YANGI YOZUV QO'SHMANG. Bu ro'yxat EduSchool ekranidan nusxa.
        // Yagona istisno — "Abonementlar analitikasi": mijoz 2026-10-09 da uni aynan shu yerga,
        // birinchi ustunning boshiga so'radi ("Moliya bo'limi ichida birinchi ustuniga").
        { label: 'Abonementlar analitikasi', to: '/admin/finance/subscription-analytics', roles: ['admin', 'superadmin', 'staff'], group: 'AMALLAR' },
        { label: 'Kassa', to: '/cashier', roles: ['admin', 'superadmin', 'staff'], group: 'AMALLAR' },
        { label: 'Qarzdorlar bilan ishlash', to: '/admin/finance/debtors', roles: ['admin', 'superadmin', 'staff'], group: 'AMALLAR' },
        { label: 'Tranzaksiyalar', to: '/admin/finance/transactions', roles: ['admin', 'superadmin', 'staff'], group: 'AMALLAR' },
        { label: 'Abonement tranzaksiyalari', to: '/admin/billing/invoices', roles: ['admin', 'superadmin', 'staff'], group: 'AMALLAR' },
        { label: 'Abonement tranzaksiyalari (Qarzdorlik oyma oy)', to: '/admin/finance/arrears', roles: ['admin', 'superadmin', 'staff'], group: 'AMALLAR' },

        { label: 'Ish haqi', to: '/admin/teachers/salary', roles: ['admin', 'superadmin', 'staff'], group: 'ISH HAQI' },
        { label: 'Bonus', to: '/admin/finance/bonus', roles: ['admin', 'superadmin', 'staff'], group: 'ISH HAQI' },
        { label: 'Jarima', to: '/admin/finance/penalty', roles: ['admin', 'superadmin', 'staff'], group: 'ISH HAQI' },

        { label: 'Moliya hisobotlari', to: '/admin/finance/reports', roles: ['admin', 'superadmin', 'staff'], group: 'HISOBOTLAR' },
        { label: 'Moliya hisobotlari (P&L)', to: '/admin/finance/pnl', roles: ['admin', 'superadmin', 'staff'], group: 'HISOBOTLAR' },
        // P&L 2.0 (beta) — ilgari rad etilgan edi (existing-module-gaps.md
        // §3.6), mijoz 2026-09-18 da qaytardi. Ekranda hali qurilmagan
        // qismlari OCHIQ yozilgan, soxta tab qo'yilmagan.
        { label: 'Moliya hisobotlari (P&L) 2.0', to: '/admin/finance/pnl-2', roles: ['admin', 'superadmin', 'staff'], group: 'HISOBOTLAR' },
        { label: 'Pul oqimi', to: '/admin/finance/cashflow', roles: ['admin', 'superadmin', 'staff'], group: 'HISOBOTLAR' },
        { label: 'Moliya analitikasi', to: '/admin/finance/money-flow', roles: ['admin', 'superadmin', 'staff'], group: 'HISOBOTLAR' },
      ],
    },
    {
      // "Uy vazifasi bajarilishi" sits UNDER the journal (client, 2026-10-15; homework-completion.md):
      // same `journal` key, same data (the journal cell's homework mark). The journal itself keeps
      // its address; the new page is its own catalog entry in the role editor.
      label: 'Jurnal',
      to: '/admin/journal',
      icon: NotebookText,
      perm: 'journal',
      children: [
        { label: 'Jurnal', to: '/admin/journal', group: 'JURNAL' },
        { label: 'Uy vazifasi bajarilishi', to: '/admin/journal-homework', group: 'JURNAL' },
      ],
    },
    {
      label: "O'quv bo'limi",
      to: '/admin/students',
      icon: BookOpen,
      // Bo'limning O'ZIDA `perm` YO'Q — ataylab. Ilgari u `students` edi va
      // faqat `classes` ruxsatli xodim (Sinflar va Guruhlar aynan uniki)
      // bo'limni UMUMAN ko'rmasdi. Endi ko'rinishni bolalar hal qiladi:
      // Sidebar bolalarni filtrlaydi va bolasi qolmagan bo'limni yashiradi,
      // ya'ni hech bir ekraniga ruxsati yo'q xodimga bo'lim baribir chiqmaydi.
      // Ota-satr — tugma, u hech qayerga o'tkazmaydi (faqat panelni ochadi),
      // shuning uchun `to` ning ruxsati bu yerda ahamiyatsiz.
      children: [
        // TARTIB EduSchool'ning O'quv bo'limi menyusidan AYNAN olingan
        // (mijoz ko'rsatgan ekran, 2026-09-17): Sinflar · Guruhlar · Fanlar ·
        // Xonalar || O'quvchilar · Arxiv o'quvchilar · O'quvchilar manzili ·
        // Ota onalar || Sertifikatlar · Shartnomalar.
        // Mijoz 2026-09-17 da: "eduschoolda bor menular bo'lsa yetadi" —
        // BAHOLASH guruhi (ikkita feedback yozuvi) va "O'quvchi holatlari"
        // menyudan OLIB TASHLANDI. Sahifalari va marshrutlari joyida qoldi,
        // ya'ni funksiya o'chmadi, faqat menyuda ko'rinmaydi.
        // `Sertifikat turlari` qoldi: u EduSchool'da BOR, faqat Sozlamalar
        // ostida turadi — bizda esa o'sha marshrut `settings` ruxsatiga,
        // API esa `students` ga bog'langani uchun u yerga qo'yib bo'lmaydi.
        //
        // HAR BIR YOZUVDA `perm` BOR — VA U SAHIFANI HAQIQATDA QO'RIQLAYDIGAN
        // KALIT. Bo'lim bitta (`O'quv bo'limi`), lekin ichidagi ekranlar TO'RT
        // xil ruxsat ostida turadi: sinf va guruh `classes`, fan va xona
        // `schedule`, manzil va ota-ona `app`, qolgani `students`.
        // Avval bolalarda `perm` yo'q edi va Sidebar ularni HAMMAGA ko'rsatardi:
        // `students` ruxsatli xodim to'liq menyuni ko'rib, Fanlar yoki Xonalarni
        // bosganda "ruxsat yo'q" sahifasiga tushardi. Menyu ocholmaydigan
        // yozuvni ko'rsatmasligi kerak — Sidebar bolalarni ham filtrlaydi va
        // bolasi qolmagan bo'limni butunlay yashiradi.
        { label: 'Sinflar', to: '/admin/classes', end: true, perm: 'classes', group: "O'QUV JARAYONI" },
        { label: 'Guruhlar', to: '/admin/groups', perm: 'classes', group: "O'QUV JARAYONI" },
        // Bloklar — ingliz tili va matematikada birlashgan Katta/Kichik guruhlar (docs/modules/blocks.md).
        { label: 'Bloklar', to: '/admin/blocks', perm: 'classes', group: "O'QUV JARAYONI" },
        { label: 'Fanlar', to: '/admin/subjects', perm: 'students', group: "O'QUV JARAYONI" },
        { label: 'Xonalar', to: '/admin/rooms', perm: 'students', group: "O'QUV JARAYONI" },
        { label: "O'quvchilar", to: '/admin/students', end: true, perm: 'students', group: "O'QUVCHILAR" },
        { label: "Arxiv o'quvchilar", to: '/admin/students/arxiv', perm: 'students', group: "O'QUVCHILAR" },
        // Kelgan / ketgan o'quvchilar va ketish sabablari (client, 2026-10-15; student-flow.md).
        { label: "O'quvchilar oqimi", to: '/admin/students/oqim', perm: 'students', group: "O'QUVCHILAR" },
        // O'quvchilar leaderboardi — butun o'quv yili (client, 2026-11-08), O'quv bo'limida.
        { label: 'Leaderboard', to: '/admin/leaderboard', perm: 'students', group: "O'QUVCHILAR" },
        // Manzil va Ota-onalar `app` ("Ilova") dan `students` ga KO'CHDI —
        // menyu, marshrut va controller bir vaqtda. `app` mobil ilova davridan
        // qolgan kalit edi; ikkala ekran endi O'quv bo'limida turibdi, shuning
        // uchun bo'limning kalitiga bo'ysunadi.
        { label: "O'quvchilar manzili", to: '/admin/locations', perm: 'students', group: "O'QUVCHILAR" },
        { label: 'Ota-onalar', to: '/admin/parents', perm: 'students', group: "O'QUVCHILAR" },
        { label: 'Sertifikatlar', to: '/admin/certificates', end: true, perm: 'students', group: 'HUJJATLAR' },
        { label: 'Shartnomalar', to: '/admin/contracts', perm: 'contracts', group: 'HUJJATLAR' },
        // Sertifikat turlari SOZLAMALAR ostida emas: u yerdagi marshrut `settings`
        // ruxsatiga bog'langan, API esa `students` ga — menyu va server zid bo'lardi.
        { label: 'Sertifikat turlari', to: '/admin/certificates/types', perm: 'students', group: 'HUJJATLAR' },
        // O'QUV REJA VA NAZORAT (mijoz, 2026-11-06 — docs/modules/curriculum-monitoring.md): ish reja
        // (yuklash, o'tildi belgisi, hisobot) va ichki monitoring (faqat o'quv bo'limi ko'radi).
        { label: 'Ish rejalar', to: '/admin/curriculum', end: true, perm: 'curriculum', group: "O'QUV REJA VA NAZORAT" },
        { label: 'Ish reja hisoboti', to: '/admin/curriculum/report', perm: 'curriculum', group: "O'QUV REJA VA NAZORAT" },
        { label: 'Ichki monitoring', to: '/admin/monitoring', end: true, perm: 'monitoring', group: "O'QUV REJA VA NAZORAT" },
        { label: 'Monitoring savollari', to: '/admin/monitoring/banks', perm: 'monitoring', group: "O'QUV REJA VA NAZORAT" },
      ],
    },
    {
      label: 'Dars jadvali',
      to: '/admin/schedule',
      icon: CalendarRange,
      perm: 'schedule',
      children: [
        // FAQAT JADVAL. Choraklar, Dars vaqtlari, Davomat sabablari va
        // Bayram kunlari SOZLAMALAR bo'limiga ("Umumiy sozlamalar") ko'chdi —
        // mijoz qoidasi: ishchi bo'limlar ichida sozlama turmaydi.
        // Eski manzillar (`/admin/settings/quarters` va h.k.) ishlashda qoladi.
        { label: 'Dars jadvali', to: '/admin/schedule', end: true, group: 'JADVAL' },
        { label: "O'qituvchi jadvali", to: '/admin/schedule/teachers', group: 'JADVAL' },
        { label: 'Dars jadvali yaratish', to: '/admin/schedule/manage', group: 'JADVAL' },
        { label: 'Yuklama va avtomatik tuzish', to: '/admin/schedule/builder', group: 'JADVAL' },
      ],
    },
    { label: 'Xabarlar', to: '/admin/messages', icon: MessageSquare, perm: 'messages' },
    {
      // Davomat EduSchool'da yo'q, lekin mijoz uni yuqorida qoldirishni
      // so'radi (2026-09-18) — kundalik ishlatiladigan bo'lim, `Future`
      // ichiga tiqib qo'yish uni uzoqlashtirardi. Shu bois EduSchool
      // ketma-ketligi aynan shu bitta yozuvda uziladi, ataylab.
      label: 'Davomat',
      to: '/admin/attendance',
      icon: CalendarCheck,
      // Ruxsat bolalarda (2026-09-23): kechki/yotoqxona xodimi kunduzgi davomatni ko'rmasdan
      // ham o'z bo'limini ko'rishi kerak. Bola qolmasa — bo'lim o'zi yashiriladi.
      children: [
        // Belgilash BIRINCHI: mas'ul xodim bu bo'limga har kuni AYNAN shu ish
        // uchun kiradi (mijoz, 2026-09-18), hisobot esa keyin o'qiladi.
        // Belgilash — faqat `attendanceMark` (hamshira), 2026-10-11.
        { label: 'Davomat belgilash', to: '/admin/attendance/mark', perm: 'attendanceMark', group: 'DAVOMAT' },
        { label: 'Kunlik davomat', to: '/admin/attendance', end: true, perm: 'attendance', group: 'DAVOMAT' },
        { label: 'Davomat analitikasi', to: '/admin/attendance/analytics', perm: 'attendance', group: 'DAVOMAT' },
        // Kechki dars va yotoqxona statistikasi bilan (mijoz, 2026-10-11).
        { label: 'Davomat analitikasi 2.0', to: '/admin/attendance/analytics-2', perm: 'attendance', group: 'DAVOMAT' },
        // Ketma-ket / sababsiz qoldirganlar va ota-ona bilan aloqa navbati (mijoz, 2026-10-15). Ko'rish —
        // `attendance`; amal yozish — `attendanceCases` (access.ts PAGE_EXTRA_SECTIONS).
        { label: "Qizil ro'yxat", to: '/admin/attendance/red-list', perm: 'attendance', group: 'DAVOMAT' },
        { label: 'Kechki dars', to: '/admin/attendance/boarding?session=evening', perm: 'attendanceEvening', group: 'KECHKI' },
        { label: 'Yotoqxona', to: '/admin/attendance/boarding?session=dorm', perm: 'attendanceDorm', group: 'KECHKI' },
      ],
    },
    {
      // EduSchool'dagi "Imtihonlar" (mijoz, 2026-09-23). Sahifalar ilgari yozilgan, lekin
      // menyuga ulanmagan edi ("parked"). "Baholash" (kiritish) ro'yxatning o'z tugmasidan ochiladi.
      label: 'Imtihonlar',
      to: '/admin/seasonal-marks',
      icon: FileBadge,
      perm: 'seasonalMarks',
      children: [
        { label: 'Mavsumiy baholash', to: '/admin/seasonal-marks', end: true, group: 'BAHOLASH' },
        { label: "Mavsumiy baholash (fanlar bo'yicha)", to: '/admin/seasonal-marks/by-subjects', group: 'BAHOLASH' },
      ],
    },
    {
      label: 'HR',
      to: '/admin/teachers/attendance',
      icon: GraduationCap,
      // No section-level `perm` (2026-09-27, HR tasks): the section mixes three kinds of access —
      // `teachers` (attendance), `hrTasks` (task panel) and anyone with an HR row
      // ("Mening topshiriqlarim"). The key sits on each child; a section with no visible child is
      // hidden (the O'quv bo'limi pattern). "O'qituvchilar davomati" keeps its `teachers` key.
      children: [
        // "O'qituvchilar" ro'yxati Boshqaruv → Xodimlar ga qo'shildi (mijoz, 2026-09-26:
        // o'qituvchi va boshqa xodimlar BITTA ro'yxatda, farqi "Lavozim" ustunida).
        // `/admin/teachers` manzili o'sha sahifaga `?position=teacher` bilan yo'naltiradi.
        { label: "O'qituvchilar davomati", to: '/admin/teachers/attendance', perm: 'teachers', group: 'XODIMLAR' },
        // O'rindosh ustoz (client, 2026-10-07) — same key: whoever marks absence names the cover.
        { label: "O'rindosh ustozlar", to: '/admin/teachers/substitutions', perm: 'teachers', group: 'XODIMLAR' },
        // Ishga qabul va adaptatsiya (client, 2026-10-07): arizalar → 5 bosqich → 30 kunlik adaptatsiya.
        { label: 'Ishga qabul', to: '/admin/hr/ishga-qabul', perm: 'recruitment', group: 'XODIMLAR' },
        // 'Oylik hisoblash' MOLIYA ostiga ko'chdi — EduSchool'da Ish haqi
        // aynan o'sha yerda turadi. Ikki joyda ko'rsatish menyuni chalkashtirardi.
        //
        // HR tasks (docs/modules/hr-tasks.md §8) — the WunderkindHR panel moved here. Each entry is
        // its own page in the role editor (section key `hrTasks`). Scope is server-side: a manager
        // sees their subtree, a director/admin the whole organisation.
        { label: 'Boshqaruv paneli', to: '/admin/hr/topshiriqlar', end: true, perm: 'hrTasks', group: 'TOPSHIRIQLAR' },
        { label: 'Topshiriqlar', to: '/admin/hr/topshiriqlar/royxat', perm: 'hrTasks', group: 'TOPSHIRIQLAR' },
        { label: 'Takroriy topshiriqlar', to: '/admin/hr/topshiriqlar/takroriy', perm: 'hrTasks', group: 'TOPSHIRIQLAR' },
        { label: 'Xodimlar', to: '/admin/hr/topshiriqlar/xodimlar', perm: 'hrTasks', group: 'TOPSHIRIQLAR' },
        { label: 'Hisobotlar', to: '/admin/hr/topshiriqlar/hisobotlar', perm: 'hrTasks', group: 'TOPSHIRIQLAR' },
        // Settings — non-directors see "directors only" (server 403).
        { label: 'Sozlamalar', to: '/admin/hr/topshiriqlar/sozlamalar', perm: 'hrTasks', group: 'TOPSHIRIQLAR' },
        // "Mening topshiriqlarim" is a top-level item now (see under "Bosh sahifa").
        // Bilimlar bazasi (docs/modules/wiki.md, 2026-11-03): har bir xodimning shaxsiy eslatmalari. Ruxsat kaliti
        // YO'Q — hammaga ko'rinadi (rol oynasida ham chiqmaydi); xodimlarnikini faqat rahbariyat ko'radi (server).
        { label: 'Bilimlar bazasi', to: '/admin/bilimlar', group: 'BILIMLAR BAZASI' },
      ],
    },
    {
      label: 'Analitika',
      to: '/admin/grades-report/school',
      icon: BarChart3,
      perm: 'gradesReport',
      children: [
        { label: "Maktab bo'yicha baholar", to: '/admin/grades-report/school', group: "O'QUV" },
        { label: "Sinf bo'yicha baholar", to: '/admin/grades-report/class', group: "O'QUV" },
        { label: "O'quvchi bo'yicha baholar", to: '/admin/grades-report/student', group: "O'QUV" },
        { label: "Fanlar bo'yicha baholar", to: '/admin/grades-report/subjects', group: "O'QUV" },
        { label: 'Sinflar reytingi', to: '/admin/classes/rating', group: "O'QUV" },
        { label: "O'qituvchilar hisoboti", to: '/admin/teacher-reports', perm: 'teacherReports', group: 'XODIMLAR' },
        { label: 'Mavsumiy baholash hisoboti', to: '/admin/seasonal-marks/report', perm: 'seasonalMarks', group: 'XODIMLAR' },
      ],
    },
    {
      label: 'Boshqaruv',
      to: '/admin/boshqaruv/staff',
      icon: Building2,
      children: [
        { label: 'Filiallar', to: '/admin/boshqaruv/branches', roles: ['superadmin'], group: 'TASHKILOT' },
        // Mijoz, 2026-09-25: xodimlar va rollar alohida — ruxsat rolga beriladi, xodimga rol biriktiriladi.
        // 2026-09-26: o'qituvchilar ham shu ro'yxatda — sahifa `teachers` bo'limini ham beradi
        // (lib/access.ts `PAGE_EXTRA_SECTIONS`).
        { label: 'Xodimlar', to: '/admin/boshqaruv/staff', perm: 'staff', group: 'TASHKILOT' },
        { label: 'Rollar', to: '/admin/boshqaruv/roles', perm: 'staff', group: 'TASHKILOT' },
        // AI (MCP) ulanishlari va ularning jurnali — faqat superadmin, rol bilan berilmaydi
        // (lib/access.ts katalogi `roles` li bandlarni o'tkazib yuboradi, Filiallar kabi).
        { label: 'AI ulanishlar', to: '/admin/boshqaruv/ai', roles: ['superadmin'], group: 'TASHKILOT' },
        { label: 'Avtobus-gps', to: '/admin/boshqaruv/gps', perm: 'gps', group: 'KUZATUV' },
        { label: 'Kameralar', to: '/admin/boshqaruv/cameras', perm: 'cameras', group: 'KUZATUV' },
        // Rahbariyat kuzatuvi (mijoz, 2026-12-24): kamerani o'z qurilmasida ko'rib, natijani o'qituvchiga yozadi.
        // Own key `teacherObservations` with a GATED read — the page is never open to every staff member.
        { label: 'Rahbariyat kuzatuvi', to: '/admin/boshqaruv/kuzatuv', perm: 'teacherObservations', group: 'KUZATUV' },
        // Kim, qachon, nimani o'zgartirdi — butun maktab bo'yicha (client, 2026-10-15; audit-log.md).
        // Own key `audit`: the whole history is not a page every staff member may read.
        { label: "O'zgarishlar tarixi", to: '/admin/audit', perm: 'audit', group: 'KUZATUV' },
        { label: 'Taklif va shikoyatlar', to: '/admin/boshqaruv/feedback', perm: 'feedback', group: 'FIKR' },
        // So'rovnomalar va NPS, KPI (client, 2026-10-07).
        { label: "So'rovnomalar va NPS", to: '/admin/boshqaruv/polls', perm: 'polls', group: 'FIKR' },
        { label: 'Xodimlar KPI', to: '/admin/boshqaruv/kpi', perm: 'kpi', group: "TA'LIM SIFATI" },
        // Dars tahlili (lesson-analysis.md §7, mijoz 2026-09-27) — eski rating.wunderkindedu.uz
        // o'rnida. Bitta yozuv, ichida tablar (Umumiy · Tahlillar · Reyting · Mezonlar).
        // `end` YO'Q — ichki sahifalarda ham yozuv faol turadi, ruxsat ham prefiks bo'yicha.
        { label: 'Dars tahlili', to: '/admin/boshqaruv/dars-tahlili', perm: 'lessonAnalysis', group: "TA'LIM SIFATI" },
      ],
    },
    {
      // Client, 2026-10-30: the section is called "Gamifikatsiya" (was "Xulq-atvor").
      label: 'Gamifikatsiya',
      to: '/admin/discipline',
      icon: ShieldAlert,
      perm: 'discipline',
      children: [
        { label: 'Ballar nazorati', to: '/admin/discipline', end: true },
        { label: 'Harakatlar', to: '/admin/discipline/incidents' },
        { label: 'Davomat intizomi', to: '/admin/discipline/attendance-report' },
        { label: 'Ball sabablar', to: '/admin/discipline/reasons' },
      ],
    },
    {
      // EduSchool'da #16 — Xulq-atvordan keyin, Sozlamalardan oldin (MENU-PARITY.md).
      // Hozircha qog'ozda o'tkaziladi, natija qo'lda kiritiladi (EduSchool ham shunday).
      label: 'Blok Test',
      to: '/admin/exams/list',
      icon: ClipboardCheck,
      perm: 'exams',
      children: [
        { label: 'Imtihonlar', to: '/admin/exams/list', group: 'BLOK TEST' },
        { label: 'Imtihon turi', to: '/admin/exams/types', group: 'BLOK TEST' },
        { label: 'Natijalar', to: '/admin/exams/results', group: 'BLOK TEST' },
        // Yo'nalishlarning haftalik oraliq testi (2026-11-10).
        { label: 'Oraliq testlar', to: '/admin/exams/interim', group: 'BLOK TEST' },
      ],
    },
    {
      label: 'Sozlamalar',
      to: '/admin/settings/school',
      icon: Settings,
      // BO'LIM DARAJASIDA `perm` YO'Q — ATAYLAB. `Sidebar.tsx` ota-yozuv
      // `canSee` dan o'tmasa BOLALARINI ham yashiradi, shuning uchun faqat
      // `marketing` ruxsati bor xodim `settings` gate ortida qolib ketardi.
      // Ruxsat har bir bolaga ko'chirildi; 2026-09-17 da O'quv bo'limida
      // aynan shu nuqson shunday tuzatilgan (MENU-PARITY.md).
      children: [
        // EduSchool'ning Sozlamalar menyusi AYNAN to'rtta yozuvdan iborat
        // (mijoz ko'rsatgan ekran, 2026-09-18). Har biri — ichida bo'limlari
        // bor bitta sahifa, menyuda esa o'nta yassi yozuv emas.
        // Eski manzillar (`/admin/settings/telegram` va h.k.) ishlashda
        // qoladi — hub qo'shimcha yo'l, almashtiruvchi emas.
        { label: 'Moliya sozlamalari', to: '/admin/billing/settings', roles: ['admin', 'superadmin', 'staff'], perm: 'finance', group: 'SOZLAMALAR' },
        { label: 'Integratsiyalar', to: '/admin/settings/integrations', perm: 'settings', group: 'SOZLAMALAR' },
        { label: 'Umumiy sozlamalar', to: '/admin/settings/general', perm: 'settings', group: 'SOZLAMALAR' },
        // Sotuv va marketing — EduSchool'da ham Sozlamalar ichida, `Umumiy
        // sozlamalar` dan keyin. Ariza formasi lid yaratadi, taxtaning O'ZI
        // esa tegilmaydi (CLAUDE.md). Spetsifikatsiya:
        // docs/modules/sales-marketing.md §6.4.
        { label: 'Sotuv va marketing', to: '/admin/marketing/arizalar', perm: 'marketing', group: 'SOZLAMALAR' },
        //
        // `Yangi o'quv yiliga o'tish` ham bu yerda emas: u sozlama emas,
        // yiliga bir marta bajariladigan va ORQAGA QAYTMAYDIGAN amal
        // (o'quvchilarni ko'chiradi, baho va jadvalni tozalaydi).
        { label: "Yangi o'quv yiliga o'tish", to: '/admin/academic-year', perm: 'academicYear', group: 'AMALLAR' },
      ],
    },
    {
      // ---------------------------------------------------------------------
      //  FUTURE — bizda bor, EduSchool'da yo'q bo'limlar vaqtincha shu yerda.
      //
      //  Mijoz taklifi (2026-09-18): asosiy menyu EduSchool bilan bir xil
      //  bo'lib tursin, o'zimiz qo'shgan qismlar esa eng pastda bitta joyda
      //  yig'ilsin — keyinchalik yo asosiy menyuga qaytariladi, yo o'chiriladi.
      //
      //  Ekranlar va marshrutlar TEGILMAGAN — bu faqat menyudagi joylashuv.
      //  Qaytarish kerak bo'lsa: bu blokni o'chirib, uchta bo'limni
      //  (Davomat / Keldi-ketdi / Ilova) o'z holida qaytarish kifoya —
      //  git tarixida ular shu ko'rinishda turibdi.
      // ---------------------------------------------------------------------
      label: 'Future',
      to: '/admin/attendance',
      icon: FlaskConical,
      children: [
        { label: 'Jonli turniket', to: '/admin/students/turniket', end: true, perm: 'students', group: 'KELDI-KETDI' },
        { label: 'Turniket analitikasi', to: '/admin/students/turniket/analitika', perm: 'students', group: 'KELDI-KETDI' },
        { label: 'Kirib-chiqish statistikasi', to: '/admin/students/turniket/kirish-chiqish', perm: 'students', group: 'KELDI-KETDI' },
        { label: 'Kunlik davomat hisoboti', to: '/admin/students/turniket/kunlik-davomat', perm: 'students', group: 'KELDI-KETDI' },
        { label: 'Topshiriqlar', to: '/admin/assignments', perm: 'app', group: 'ILOVA' },
        { label: 'Topshiriqlar bali', to: '/admin/assignment-scores', perm: 'app', group: 'ILOVA' },
        { label: "Ta'lim (LMS)", to: '/admin/lms', perm: 'app', group: 'ILOVA' },
        // Oshxona — Sozlamalar → Umumiy sozlamalar → "Oshxona menyusi" ga ko'chdi (mijoz, 2026-10-07).
        { label: "O'qituvchilar", to: '/admin/app/teachers', perm: 'app', group: 'ILOVA' },
        // Qabul hozircha ishlatilmaydi (mijoz, 2026-09-23) — asosiy menyudan shu yerga ko'chdi.
        // Sahifalar va manzillar o'zgarmagan.
        { label: 'Nomzodlar', to: '/admin/admission/candidates', end: true, perm: 'admission', group: 'QABUL' },
        { label: 'Test bazasi', to: '/admin/admission/banks', perm: 'admission', group: 'QABUL' },
        // Guruh chati "Xabarlar"dan shu yerga ko'chdi (mijoz, 2026-10-11) — Xabarlar endi faqat e'lon.
        { label: 'Guruh chati', to: '/admin/chat', perm: 'messages', group: 'ALOQA' },
      ],
    },
  ],
  teacher: [
    { label: 'Bosh sahifa', to: '/teacher', icon: LayoutDashboard },
    { label: 'Jurnal', to: '/teacher/journal', icon: NotebookText, perm: 'journal' },
    // Uy vazifasi bajarilishi (homework-completion.md) — a SPA page like Dars tahlilim; same `journal` key.
    { label: 'Uy vazifasi', to: '/teacher/uy-vazifasi', icon: ClipboardCheck, perm: 'journal' },
    { label: 'Ish reja', to: '/teacher/ish-reja', icon: ListChecks },
    // Test savollarim — monitoring banki, ustoz Word'dan yuklaydi (curriculum-monitoring.md §2.2).
    { label: 'Test savollarim', to: '/teacher/savollar', icon: FileQuestion },
    { label: 'Feedback', to: '/teacher/evaluation', icon: ClipboardList },
    // Dars tahlilim — o'z yakunlangan dars kuzatuvlari va ko'rsatkichi (lesson-analysis.md §7).
    { label: 'Dars tahlilim', to: '/teacher/dars-tahlili', icon: ListChecks },
    // Eslatmalarim (Bilimlar bazasi, docs/modules/wiki.md) — SPA page like Dars tahlilim; no permission key.
    { label: 'Eslatmalarim', to: '/teacher/eslatmalar', icon: NotebookPen },
    { label: 'Topshiriqlar', to: '/teacher/assignments', icon: ClipboardCheck, perm: 'assignments' },
    { label: "Ta'lim (LMS)", to: '/teacher/lms', icon: BookOpen },
    { label: 'Dars jadvali', to: '/teacher/schedule', icon: CalendarRange, perm: 'schedule' },
    // "Xabarlar" (guruh chati) olib tashlandi (mijoz, 2026-10-11): chat faqat admin panelida.
    // No 'Maosh' (client, 2026-09-28): teachers do not see their salary; /api/teacher/salary is 403.
  ],
  // "Bosh sahifa" is the finance screen; while it is hidden (config/flags.ts) only the news stay.
  student: [
    ...(SHOW_PARENT_FINANCE ? [{ label: 'Bosh sahifa', to: '/student', icon: LayoutDashboard }] : []),
    { label: 'Yangiliklar', to: '/student/yangiliklar', icon: Newspaper },
  ],
  parent: [
    ...(SHOW_PARENT_FINANCE ? [{ label: 'Bosh sahifa', to: '/parent', icon: LayoutDashboard }] : []),
    { label: 'Yangiliklar', to: '/parent/yangiliklar', icon: Newspaper },
  ],
  // Superadmin admin bilan bir xil nav'ni ishlatadi (qo'shimcha menyusiz, faqat ruxsat farqli)
  superadmin: [],
  // Xodim ham admin nav'ini ishlatadi — Sidebar uni permissions bo'yicha filtrlaydi
  staff: [],
  // Kassir (P1-04) — ATAYLAB admin nav'idan MUSTAQIL va qisqa. SPEC §4.3 ga ko'ra
  // u moliyaning qolgan qismini ko'rmaydi: storno, chegirma, chiqim va kassirlar
  // kesimidagi hisobot unga yopiq. To'liq kassir ish joyi P1-16 da, marshrutlar
  // esa P1-20 da ulanadi — shu ikkisigacha bu ro'yxat bitta elementdan iborat.
  cashier: [
    { label: 'Kassa', to: '/cashier', icon: Wallet },
    // HR tasks (hr-tasks.md §8): a cashier can be an HR employee too — own tasks only.
    { label: 'Mening topshiriqlarim', to: '/admin/hr/mening-topshiriqlarim', icon: ListChecks },
    // Bilimlar bazasi (docs/modules/wiki.md): a cashier writes own notes too.
    { label: 'Bilimlar bazasi', to: '/admin/bilimlar', icon: BookOpen },
  ],
}

// Superadmin va xodim admin nav'ini qayta ishlatadi (Sidebar rol/ruxsat bo'yicha filtrlaydi).
navByRole.superadmin = navByRole.admin
navByRole.staff = navByRole.admin

/** Rol bo'yicha asosiy sahifa manzili */
export const homeByRole: Record<Role, string> = {
  superadmin: '/admin',
  admin: '/admin',
  teacher: '/teacher',
  // Mobil ilova bekor qilindi (SPEC §8.1) — web portal asosiy kanal.
  student: '/student',
  parent: '/parent',
  staff: '/admin',
  // Kassir uchun boshlang'ich sahifa. Marshrutning o'zi P1-20 da qo'shiladi.
  cashier: '/cashier',
}

export const roleLabels: Record<Role, string> = {
  superadmin: 'Tizim egasi',
  admin: 'Administrator',
  teacher: "O'qituvchi",
  student: "O'quvchi",
  parent: 'Ota-ona',
  staff: 'Xodim',
  cashier: 'Kassir',
}
