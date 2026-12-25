import { Suspense, lazy, type ReactNode } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { AppLayout } from '@/components/layout/AppLayout'
import { ProtectedRoute, RootRedirect } from '@/components/auth/ProtectedRoute'
import { RequirePerm } from '@/components/auth/RequirePerm'
import { CategoriesPage } from '@/pages/admin/billing/CategoriesPage'
import { PlansPage } from '@/pages/admin/billing/PlansPage'
import { BillingSettingsPage } from '@/pages/admin/billing/BillingSettingsPage'
import { RefundsPage } from '@/pages/admin/finance/RefundsPage'
import { PnlExpectationPage } from '@/pages/admin/finance/PnlExpectationPage'
import { IntegrationsSettingsPage } from '@/pages/admin/settings/IntegrationsSettingsPage'
import { GeneralSettingsPage } from '@/pages/admin/settings/GeneralSettingsPage'
import { AdjustmentsPage } from '@/pages/admin/hr/AdjustmentsPage'
import { SubscriptionsPage } from '@/pages/admin/billing/SubscriptionsPage'
import { DiscountsPage } from '@/pages/admin/billing/DiscountsPage'
import { ExpensesPage } from '@/pages/admin/billing/ExpensesPage'
import { CashierPage } from '@/pages/cashier/CashierPage'
import { FinanceView } from '@/pages/portal/FinanceView'
import { SHOW_PARENT_FINANCE } from '@/config/flags'
import { LoginPage } from '@/pages/LoginPage'
import { AdminHome } from '@/pages/admin/AdminHome'
import { LeadsPage } from '@/pages/admin/leads/LeadsPage'
import { StudentsPage } from '@/pages/admin/students/StudentsPage'
import { StudentEvaluationPage } from '@/pages/admin/students/StudentEvaluationPage'
import { EvaluationTypesPage } from '@/pages/admin/students/EvaluationTypesPage'
import { StudentDetailPage } from '@/pages/admin/students/StudentDetailPage'
import { StudentFlowPage } from '@/pages/admin/students/StudentFlowPage'
import { AuditLogPage } from '@/pages/admin/audit/AuditLogPage'
import { StudentTurnstilePage } from '@/pages/admin/students/StudentTurnstilePage'
import { TeacherAttendancePage } from '@/pages/admin/teachers/TeacherAttendancePage'
import { SubstitutionsPage } from '@/pages/admin/teachers/SubstitutionsPage'
import { ClassesPage } from '@/pages/admin/classes/ClassesPage'
import { ClassDetailPage } from '@/pages/admin/classes/ClassDetailPage'
import { ClassRatingPage } from '@/pages/admin/classes/ClassRatingPage'
import { ClassSchedulePage } from '@/pages/admin/classes/ClassSchedulePage'
import { TemplateEditorPage } from '@/pages/admin/classes/TemplateEditorPage'
import { SchedulePage } from '@/pages/admin/schedule/SchedulePage'
import { SalaryCalcPage } from '@/pages/admin/schedule/SalaryCalcPage'
import { TeacherSchedulePage } from '@/pages/admin/schedule/TeacherSchedulePage'
import { ClassScheduleViewPage } from '@/pages/admin/schedule/ClassScheduleViewPage'
import { HolidaysPage } from '@/pages/admin/schedule/HolidaysPage'
import { TimetableBuilderPage } from '@/pages/admin/schedule/TimetableBuilderPage'
import { SchedulePrintPage } from '@/pages/admin/schedule/SchedulePrintPage'
import { ChatbotPage } from '@/pages/admin/chatbot/ChatbotPage'
import { BallarNazoratiPage } from '@/pages/admin/discipline/BallarNazoratiPage'
import { BallSabablarPage } from '@/pages/admin/discipline/BallSabablarPage'
import { LeaderboardPage } from '@/pages/admin/students/LeaderboardPage'
import { GradesReportPage } from '@/pages/admin/grades-report/GradesReportPage'
import { TeacherReportsPage } from '@/pages/admin/teacher-reports/TeacherReportsPage'
import { ContractsPage } from '@/pages/admin/contracts/ContractsPage'
import { BranchesPage } from '@/pages/admin/branches/BranchesPage'
import { EmployeesPage, TeachersRedirect } from '@/pages/admin/staff/EmployeesPage'
import { RolesPage } from '@/pages/admin/staff/RolesPage'
import { AiConnectionsPage } from '@/pages/admin/ai/AiConnectionsPage'
import { FeedbackPage } from '@/pages/admin/feedback/FeedbackPage'
import { PollsPage } from '@/pages/admin/polls/PollsPage'
import { PollResultsPage } from '@/pages/admin/polls/PollResultsPage'
import { KpiPage } from '@/pages/admin/polls/KpiPage'
import { AcademicYearPage } from '@/pages/admin/academic-year/AcademicYearPage'
import { SubjectsPage } from '@/pages/admin/subjects/SubjectsPage'
import { JournalPage } from '@/pages/admin/journal/JournalPage'
import { BoardingAttendancePage } from '@/pages/admin/attendance/BoardingAttendancePage'
import { SeasonalMarksPage } from '@/pages/admin/seasonal-marks/SeasonalMarksPage'
import { BySubjectsPage } from '@/pages/admin/seasonal-marks/BySubjectsPage'
import { SeasonalEntryPage } from '@/pages/admin/seasonal-marks/SeasonalEntryPage'
import { CoverageReportPage } from '@/pages/admin/seasonal-marks/CoverageReportPage'
import { JournalClassesPage } from '@/pages/admin/journal/JournalClassesPage'
import { JournalSubjectsPage } from '@/pages/admin/journal/JournalSubjectsPage'
import { HomeworkCompletionPage } from '@/pages/admin/journal/HomeworkCompletionPage'
import { MessagesPage } from '@/pages/admin/messages/MessagesPage'
import { GroupChatPage } from '@/pages/admin/messages/GroupChatPage'
import { AssignmentsPage } from '@/pages/admin/assignments/AssignmentsPage'
import { AssignmentScoresPage } from '@/pages/admin/assignment-scores/AssignmentScoresPage'
import { LmsClassesPage } from '@/pages/admin/lms/LmsClassesPage'
import { LmsSubjectsPage } from '@/pages/admin/lms/LmsSubjectsPage'
import { LmsModulesPage } from '@/pages/admin/lms/LmsModulesPage'
import { LmsTopicsPage } from '@/pages/admin/lms/LmsTopicsPage'
import { AttendancePage } from '@/pages/admin/attendance/AttendancePage'
import { LocationPage } from '@/pages/admin/locations/LocationPage'
import { GpsPage } from '@/pages/admin/gps/GpsPage'
import { CamerasPage } from '@/pages/admin/cameras/CamerasPage'
import { TeacherObservationsPage } from '@/pages/admin/teacher-observations/TeacherObservationsPage'
import { ParentsPage } from '@/pages/admin/parents/ParentsPage'
import { TeacherAppPage } from '@/pages/admin/parents/TeacherAppPage'
import { CanteenPage } from '@/pages/admin/canteen/CanteenPage'
import { FinancePage } from '@/pages/admin/finance/FinancePage'
import { ArrearsPage } from '@/pages/admin/finance/ArrearsPage'
import { CashDayPage } from '@/pages/admin/finance/CashDayPage'
import { FinancialReportsPage } from '@/pages/admin/finance/FinancialReportsPage'
import { DebtorStatusesPage } from '@/pages/admin/finance/DebtorStatusesPage'
import { LeadFunnelPage } from '@/pages/admin/leads-funnel/LeadFunnelPage'
import { NextYearPage } from '@/pages/admin/leads-next-year/NextYearPage'
import { SurveysPage } from '@/pages/admin/marketing/SurveysPage'
import { SubmissionsPage } from '@/pages/admin/marketing/SubmissionsPage'
import { NewsPage } from '@/pages/admin/marketing/NewsPage'
import { SurveyPage } from '@/pages/public/SurveyPage'
import { VacancyListPage, VacancyPage } from '@/pages/public/VacancyPage'
import { RecruitmentPage } from '@/pages/admin/recruitment/RecruitmentPage'
import { ReceiptVerifyPage } from '@/pages/public/ReceiptVerifyPage'
import { PollPublicPage } from '@/pages/public/PollPublicPage'
import { PortalNewsPage } from '@/pages/portal/PortalNewsPage'
import { CandidatesPage } from '@/pages/admin/admission/CandidatesPage'
import { CandidateCardPage } from '@/pages/admin/admission/CandidateCardPage'
import { BanksPage } from '@/pages/admin/admission/BanksPage'
import { BankDetailPage } from '@/pages/admin/admission/BankDetailPage'
import { ExamsPage } from '@/pages/admin/exams/ExamsPage'
import { ExamTypesPage } from '@/pages/admin/exams/ExamTypesPage'
import { ResultsPage } from '@/pages/admin/exams/ResultsPage'
import { ResultEntryPage } from '@/pages/admin/exams/ResultEntryPage'
import { InterimTestsPage } from '@/pages/admin/exams/InterimTestsPage'
import { AttendanceDisciplineReportPage } from '@/pages/admin/discipline/AttendanceDisciplineReportPage'
import { CertificatesPage } from '@/pages/admin/certificates/CertificatesPage'
import { CurriculumPlansPage } from '@/pages/admin/curriculum/CurriculumPlansPage'
import { CurriculumPlanPage } from '@/pages/admin/curriculum/CurriculumPlanPage'
import { CurriculumReportPage } from '@/pages/admin/curriculum/CurriculumReportPage'
import { TeacherCurriculumPage } from '@/pages/teacher/curriculum/TeacherCurriculumPage'
import { MonitoringTestsPage } from '@/pages/admin/monitoring/MonitoringTestsPage'
import { MonitoringTestPage } from '@/pages/admin/monitoring/MonitoringTestPage'
import { MonitoringSittingPage, MonitoringSittingsPage } from '@/pages/admin/monitoring/MonitoringSittingsPage'
import { MonitoringLivePage } from '@/pages/admin/monitoring/MonitoringLivePage'
import { MonitoringStudentCodesPage } from '@/pages/admin/monitoring/MonitoringStudentCodesPage'
import { MonitoringBanksPage } from '@/pages/admin/monitoring/MonitoringBanksPage'
import { MonitoringBankPage } from '@/pages/admin/monitoring/MonitoringBankPage'
import { MonitoringPublicPage } from '@/pages/public/MonitoringPublicPage'
import { GroupsPage } from '@/pages/admin/groups/GroupsPage'
import { RoomsPage } from '@/pages/admin/rooms/RoomsPage'
import { TransactionsPage } from '@/pages/admin/finance/TransactionsPage'
import { InvoicesPage } from '@/pages/admin/billing/InvoicesPage'
import { StudentStatusesPage } from '@/pages/admin/students/StudentStatusesPage'
import { GroupFormPage } from '@/pages/admin/groups/GroupFormPage'
import { GroupRosterPage } from '@/pages/admin/groups/GroupRosterPage'
import { BlocksPage } from '@/pages/admin/blocks/BlocksPage'
import { BlockFormPage } from '@/pages/admin/blocks/BlockFormPage'
import { BlockRosterPage } from '@/pages/admin/blocks/BlockRosterPage'
import { BlockMovesPage } from '@/pages/admin/blocks/BlockMovesPage'
import { BlockSchedulePage } from '@/pages/admin/blocks/BlockSchedulePage'
import { BlockReportPage } from '@/pages/admin/blocks/BlockReportPage'
import { ClassRosterPage } from '@/pages/admin/classes/ClassRosterPage'
import { CertificateTypesPage } from '@/pages/admin/certificates/CertificateTypesPage'
import { HarakatlarPage } from '@/pages/admin/discipline/HarakatlarPage'
import { AttendanceAnalyticsPage } from '@/pages/admin/attendance/AttendanceAnalyticsPage'
import { AttendanceAnalytics2Page } from '@/pages/admin/attendance/AttendanceAnalytics2Page'
import { DailyMarkingPage } from '@/pages/admin/attendance/DailyMarkingPage'
import { AttendanceRedListPage } from '@/pages/admin/attendance/AttendanceRedListPage'
import { TurnstileAnalyticsPage } from '@/pages/admin/turnstile/TurnstileAnalyticsPage'
import { TurnstileFlowPage } from '@/pages/admin/turnstile/TurnstileFlowPage'
import { DailyAttendanceReportPage } from '@/pages/admin/turnstile/DailyAttendanceReportPage'
import { SettingsPage } from '@/pages/admin/settings/SettingsPage'
import { AccountPage } from '@/pages/admin/account/AccountPage'
import { TeacherAppRedirect } from '@/components/TeacherAppRedirect'
import { LessonAnalysisLayout } from '@/pages/admin/lesson-analysis/LessonAnalysisLayout'
import { LaDashboardPage } from '@/pages/admin/lesson-analysis/LaDashboardPage'
import { LaObservationsPage } from '@/pages/admin/lesson-analysis/LaObservationsPage'
import { LaObservationFormPage } from '@/pages/admin/lesson-analysis/LaObservationFormPage'
import { LaObservationDetailPage } from '@/pages/admin/lesson-analysis/LaObservationDetailPage'
import { LaRatingPage } from '@/pages/admin/lesson-analysis/LaRatingPage'
import { LaTeacherProfilePage } from '@/pages/admin/lesson-analysis/LaTeacherProfilePage'
import { LaCriteriaPage } from '@/pages/admin/lesson-analysis/LaCriteriaPage'
import { MyLessonAnalysisPage } from '@/pages/teacher/lesson-analysis/MyLessonAnalysisPage'
import { HrDashboardPage } from '@/pages/admin/hr-tasks/HrDashboardPage'
import { HrTasksPage } from '@/pages/admin/hr-tasks/HrTasksPage'
import { HrTaskCreatePage } from '@/pages/admin/hr-tasks/HrTaskCreatePage'
import { HrTemplatesPage } from '@/pages/admin/hr-tasks/HrTemplatesPage'
import { HrEmployeesPage } from '@/pages/admin/hr-tasks/HrEmployeesPage'
import { HrReportsPage } from '@/pages/admin/hr-tasks/HrReportsPage'
import { HrSettingsPage } from '@/pages/admin/hr-tasks/HrSettingsPage'
import { HrMyTasksPage } from '@/pages/admin/hr-tasks/HrMyTasksPage'
import { MyObservationDetailPage } from '@/pages/teacher/lesson-analysis/MyObservationDetailPage'
import { Loader } from '@/components/ui/Loader'

// P1-26 — Pul aylanmasi (3D halqa). LAZY: sahifa Three.js'ga tayanadi, statik
// import qilinsa u butun ilovaning asosiy bundle'iga tushardi.
const MoneyFlowPage = lazy(() => import('@/pages/admin/finance/MoneyFlowPage'))
const SubscriptionAnalyticsPage = lazy(() => import('@/pages/admin/finance/subscriptions/SubscriptionAnalyticsPage'))
const SubscriptionClassPage = lazy(() => import('@/pages/admin/finance/subscriptions/SubscriptionClassPage'))
// Bilimlar bazasi (docs/modules/wiki.md) — LAZY: muharrir (BlockNote + Mantine) asosiy bundle'ga tushmasin.
const NotesPage = lazy(() => import('@/pages/admin/wiki/NotesPage').then((m) => ({ default: m.NotesPage })))
const WikiEntry = lazy(() => import('@/pages/admin/wiki/WikiEntry').then((m) => ({ default: m.WikiEntry })))
const lazyPage = (node: ReactNode) => <Suspense fallback={<Loader label="Yuklanmoqda…" />}>{node}</Suspense>
// Olimpiada (docs/modules/olympiad.md) — LAZY: QR skaner va diagrammalar asosiy bundle'ga tushmasin.
const OlympiadEventsPage = lazy(() => import('@/pages/admin/olympiad/EventsPage'))
const OlympiadEventPage = lazy(() => import('@/pages/admin/olympiad/EventPage'))
const OlympiadCheckinPage = lazy(() => import('@/pages/admin/olympiad/CheckinPage'))
const OlympiadParticipantsPage = lazy(() => import('@/pages/admin/olympiad/ParticipantsPage'))
const OlympiadBroadcastsPage = lazy(() => import('@/pages/admin/olympiad/BroadcastsPage'))
const OlympiadSettingsPage = lazy(() => import('@/pages/admin/olympiad/SettingsPage'))
const OlympiadScannerPage = lazy(() => import('@/pages/public/OlympiadScannerPage'))

export default function App() {
  return (
    <Routes>
      {/* Ochiq sahifa */}
      <Route path="/login" element={<LoginPage />} />
      {/* Ommaviy ariza formasi — tizimga kirmagan ota-ona uchun; o'z to'liq ekrani bor.
          Server `/ariza/` ni HAR QANDAY hostda shu SPA'ga beradi (sales-marketing.md D2). */}
      <Route path="/ariza/:slug" element={<SurveyPage />} />
      {/* Ochiq vakansiyalar va ariza (2026-10-07) — server `/vakansiya` ni har qanday hostda SPA'ga beradi. */}
      <Route path="/vakansiya" element={<VacancyListPage />} />
      <Route path="/vakansiya/:slug" element={<VacancyPage />} />
      {/* Chek QR kodi (2026-09-24) — login'siz. */}
      <Route path="/r/:token" element={<ReceiptVerifyPage />} />
      {/* So'rovnoma havolasi (2026-10-15) — login'siz; server `/sorovnoma/` ni har qanday hostda SPA'ga beradi. */}
      <Route path="/sorovnoma/:token" element={<PollPublicPage />} />
      {/* Olimpiada botidagi QR skaner (Telegram Mini App, 2026-11-18) — login'siz, Telegram initData bilan. */}
      <Route path="/olimpiada-skaner" element={lazyPage(<OlympiadScannerPage />)} />
      {/* Onlayn monitoring testi — o'quvchi shaxsiy kodi bilan (curriculum-monitoring.md §2). */}
      <Route path="/monitoring" element={<MonitoringPublicPage />} />

      <Route path="/" element={<RootRedirect />} />

      {/* Administrator paneli */}
      <Route element={<ProtectedRoute role="admin" />}>
        {/* Jadvalni chop etish — admin menyusisiz (2026-11-21) */}
        <Route path="/admin/schedule/print" element={<RequirePerm perm="schedule"><SchedulePrintPage /></RequirePerm>} />
        <Route path="/admin" element={<AppLayout />}>
          <Route index element={<AdminHome />} />
          <Route path="leads" element={<RequirePerm perm="leads"><LeadsPage /></RequirePerm>} />
          <Route path="leads/funnel" element={<RequirePerm perm="leads"><LeadFunnelPage /></RequirePerm>} />
          <Route path="leads/kelgusi-yil" element={<RequirePerm perm="leads"><NextYearPage /></RequirePerm>} />
          {/* Olimpiada (docs/modules/olympiad.md). Statik yo'llar `:id` dan ustun (React Router reytingi).
              «Kirish» — `olympiadCheckin` YOKI to'liq `olympiad`. */}
          <Route path="olimpiada" element={lazyPage(<RequirePerm perm="olympiad"><OlympiadEventsPage /></RequirePerm>)} />
          <Route path="olimpiada/kirish" element={lazyPage(<RequirePerm perm={['olympiadCheckin', 'olympiad']}><OlympiadCheckinPage /></RequirePerm>)} />
          <Route path="olimpiada/ishtirokchilar" element={lazyPage(<RequirePerm perm="olympiad"><OlympiadParticipantsPage /></RequirePerm>)} />
          <Route path="olimpiada/rassilka" element={lazyPage(<RequirePerm perm="olympiad"><OlympiadBroadcastsPage /></RequirePerm>)} />
          <Route path="olimpiada/sozlamalar" element={lazyPage(<RequirePerm perm="olympiad"><OlympiadSettingsPage /></RequirePerm>)} />
          <Route path="olimpiada/:id" element={lazyPage(<RequirePerm perm="olympiad"><OlympiadEventPage /></RequirePerm>)} />
          {/* `key` — ikki yo'l bitta komponent: menyudan o'tilganda sahifa qayta yaratilsin,
              aks holda ichki "Faol/Arxiv" holati eski qolib, ro'yxat almashmasdi. */}
          <Route path="students" element={<RequirePerm perm="students"><StudentsPage key="active" /></RequirePerm>} />
          <Route path="students/baholash" element={<RequirePerm perm="students"><StudentEvaluationPage /></RequirePerm>} />
          <Route path="students/baholash-turlari" element={<RequirePerm perm="students"><EvaluationTypesPage /></RequirePerm>} />
          <Route path="students/turniket" element={<RequirePerm perm="students"><StudentTurnstilePage /></RequirePerm>} />
          <Route path="students/arxiv" element={<RequirePerm perm="students"><StudentsPage key="archived" initialTab="archived" /></RequirePerm>} />
          <Route path="students/holatlar" element={<RequirePerm perm="students"><StudentStatusesPage /></RequirePerm>} />
          <Route path="students/turniket/analitika" element={<RequirePerm perm="students"><TurnstileAnalyticsPage /></RequirePerm>} />
          <Route path="students/turniket/kirish-chiqish" element={<RequirePerm perm="students"><TurnstileFlowPage /></RequirePerm>} />
          <Route path="students/turniket/kunlik-davomat" element={<RequirePerm perm="students"><DailyAttendanceReportPage /></RequirePerm>} />
          {/* O'quvchilar oqimi — kelgan, ketgan, qaytgan o'quvchilar (student-flow.md). */}
          <Route path="students/oqim" element={<RequirePerm perm="students"><StudentFlowPage /></RequirePerm>} />
          <Route path="students/:id" element={<RequirePerm perm="students"><StudentDetailPage /></RequirePerm>} />
          {/* O'qituvchilar ro'yxati Boshqaruv → Xodimlar ga qo'shildi (2026-09-26). Eski manzil
              (dashboard, global qidiruv `?q=&tab=`) o'sha sahifaga `?position=teacher` bilan o'tadi. */}
          <Route path="teachers" element={<TeachersRedirect />} />
          <Route path="teachers/attendance" element={<RequirePerm perm="teachers"><TeacherAttendancePage /></RequirePerm>} />
          <Route path="teachers/substitutions" element={<RequirePerm perm="teachers"><SubstitutionsPage /></RequirePerm>} />
          <Route path="hr/ishga-qabul" element={<RequirePerm perm="recruitment"><RecruitmentPage /></RequirePerm>} />
          <Route path="classes" element={<RequirePerm perm="classes"><ClassesPage /></RequirePerm>} />
          <Route path="classes/rating" element={<RequirePerm perm="classes"><ClassRatingPage /></RequirePerm>} />
          <Route path="classes/:id" element={<RequirePerm perm="classes"><ClassDetailPage /></RequirePerm>} />
          <Route path="classes/:id/roster" element={<RequirePerm perm="classes"><ClassRosterPage /></RequirePerm>} />
          {/* Kechki dars va yotoqxona davomati (2026-09-23). Ruxsat — sessiya bo'yicha, sahifa ichida. */}
          <Route path="attendance/boarding" element={<BoardingAttendancePage />} />
          {/* Imtihonlar — mavsumiy baholash (mijoz, 2026-09-23: menyuga ulandi). */}
          <Route path="seasonal-marks" element={<RequirePerm perm="seasonalMarks"><SeasonalMarksPage /></RequirePerm>} />
          <Route path="seasonal-marks/by-subjects" element={<RequirePerm perm="seasonalMarks"><BySubjectsPage /></RequirePerm>} />
          <Route path="seasonal-marks/entry" element={<RequirePerm perm="seasonalMarks"><SeasonalEntryPage /></RequirePerm>} />
          <Route path="seasonal-marks/report" element={<RequirePerm perm="seasonalMarks"><CoverageReportPage /></RequirePerm>} />
          <Route path="groups" element={<RequirePerm perm="classes"><GroupsPage /></RequirePerm>} />
          <Route path="groups/new" element={<RequirePerm perm="classes"><GroupFormPage /></RequirePerm>} />
          <Route path="groups/:id" element={<RequirePerm perm="classes"><GroupFormPage /></RequirePerm>} />
          <Route path="groups/:id/students" element={<RequirePerm perm="classes"><GroupRosterPage /></RequirePerm>} />
          {/* Bloklar — docs/modules/blocks.md (TZ 6.1–6.2). */}
          <Route path="blocks" element={<RequirePerm perm="classes"><BlocksPage /></RequirePerm>} />
          <Route path="blocks/new" element={<RequirePerm perm="classes"><BlockFormPage /></RequirePerm>} />
          <Route path="blocks/kochirishlar" element={<RequirePerm perm="classes"><BlockMovesPage /></RequirePerm>} />
          <Route path="blocks/hisobot" element={<RequirePerm perm="classes"><BlockReportPage /></RequirePerm>} />
          <Route path="blocks/:id" element={<RequirePerm perm="classes"><BlockFormPage /></RequirePerm>} />
          <Route path="blocks/:id/taqsimlash" element={<RequirePerm perm="classes"><BlockRosterPage /></RequirePerm>} />
          <Route path="blocks/:id/jadval" element={<RequirePerm perm="classes"><BlockSchedulePage /></RequirePerm>} />
          <Route path="schedule" element={<RequirePerm perm="schedule"><ClassScheduleViewPage /></RequirePerm>} />
          <Route path="schedule/teachers" element={<RequirePerm perm="schedule"><TeacherSchedulePage /></RequirePerm>} />
          <Route path="schedule/manage" element={<RequirePerm perm="schedule"><SchedulePage /></RequirePerm>} />
          <Route path="schedule/builder" element={<RequirePerm perm="schedule"><TimetableBuilderPage /></RequirePerm>} />
          {/* Ish haqi — Moliya ostida va endi har bir xodim uchun: `finance` ham ochadi (sahifa o'zi
              hasFinanceAccess bilan tekshiradi). */}
          <Route path="teachers/salary" element={<RequirePerm perm={['finance', 'teachers']}><SalaryCalcPage /></RequirePerm>} />
          <Route path="schedule/holidays" element={<RequirePerm perm="schedule"><HolidaysPage /></RequirePerm>} />
          <Route path="chatbot/*" element={<RequirePerm perm="chatbot"><ChatbotPage /></RequirePerm>} />
          <Route path="discipline" element={<RequirePerm perm="discipline"><BallarNazoratiPage /></RequirePerm>} />
          <Route path="discipline/reasons" element={<RequirePerm perm="discipline"><BallSabablarPage /></RequirePerm>} />
          <Route path="leaderboard" element={<RequirePerm perm="students"><LeaderboardPage /></RequirePerm>} />
          <Route path="discipline/incidents" element={<RequirePerm perm="discipline"><HarakatlarPage /></RequirePerm>} />
          <Route path="discipline/attendance-report" element={<RequirePerm perm="discipline"><AttendanceDisciplineReportPage /></RequirePerm>} />
          <Route path="schedule/manage/:id" element={<RequirePerm perm="schedule"><ClassSchedulePage /></RequirePerm>} />
          <Route path="schedule/manage/:id/template/:templateId" element={<RequirePerm perm="schedule"><TemplateEditorPage /></RequirePerm>} />
          <Route path="subjects" element={<RequirePerm perm="students"><SubjectsPage /></RequirePerm>} />
          <Route path="rooms" element={<RequirePerm perm="students"><RoomsPage /></RequirePerm>} />
          {/* Jurnal → sinf → fan (EduSchool oqimi, 2026-09-23). */}
          <Route path="journal" element={<RequirePerm perm="journal"><JournalClassesPage /></RequirePerm>} />
          <Route path="journal/:classId" element={<RequirePerm perm="journal"><JournalSubjectsPage /></RequirePerm>} />
          <Route path="journal/:classId/:subjectId" element={<RequirePerm perm="journal"><JournalPage /></RequirePerm>} />
          {/* Uy vazifasi bajarilishi (docs/modules/homework-completion.md) — the journal's key. */}
          <Route path="journal-homework" element={<RequirePerm perm="journal"><HomeworkCompletionPage scope="admin" /></RequirePerm>} />
          <Route path="assignments" element={<RequirePerm perm="app"><AssignmentsPage /></RequirePerm>} />
          <Route path="assignment-scores" element={<RequirePerm perm="app"><AssignmentScoresPage /></RequirePerm>} />
          <Route path="lms" element={<RequirePerm perm="app"><LmsClassesPage /></RequirePerm>} />
          <Route path="lms/:classId" element={<RequirePerm perm="app"><LmsSubjectsPage /></RequirePerm>} />
          <Route path="lms/:classId/:subjectId" element={<RequirePerm perm="app"><LmsModulesPage /></RequirePerm>} />
          <Route path="lms/:classId/:subjectId/:moduleId" element={<RequirePerm perm="app"><LmsTopicsPage /></RequirePerm>} />
          <Route path="messages" element={<RequirePerm perm="messages"><MessagesPage /></RequirePerm>} />
          {/* Guruh chati — Xabarlar'dan ajratildi, menyuda Future → Aloqa (2026-10-11). */}
          <Route path="chat" element={<RequirePerm perm="messages"><GroupChatPage /></RequirePerm>} />
          <Route path="grades-report" element={<Navigate to="/admin/grades-report/school" replace />} />
          <Route path="grades-report/:section" element={<RequirePerm perm="gradesReport"><GradesReportPage /></RequirePerm>} />
          <Route path="teacher-reports" element={<RequirePerm perm="teacherReports"><TeacherReportsPage /></RequirePerm>} />
          <Route path="contracts" element={<RequirePerm perm="contracts"><ContractsPage /></RequirePerm>} />
          <Route path="certificates" element={<RequirePerm perm="students"><CertificatesPage /></RequirePerm>} />
          <Route path="certificates/types" element={<RequirePerm perm="students"><CertificateTypesPage /></RequirePerm>} />
          {/* Ish reja va ichki monitoring (docs/modules/curriculum-monitoring.md). */}
          <Route path="curriculum" element={<RequirePerm perm="curriculum"><CurriculumPlansPage /></RequirePerm>} />
          <Route path="curriculum/report" element={<RequirePerm perm="curriculum"><CurriculumReportPage /></RequirePerm>} />
          <Route path="curriculum/:id" element={<RequirePerm perm="curriculum"><CurriculumPlanPage /></RequirePerm>} />
          <Route path="monitoring" element={<RequirePerm perm="monitoring"><MonitoringTestsPage /></RequirePerm>} />
          <Route path="monitoring/banks" element={<RequirePerm perm="monitoring"><MonitoringBanksPage /></RequirePerm>} />
          <Route path="monitoring/banks/:id" element={<RequirePerm perm="monitoring"><MonitoringBankPage /></RequirePerm>} />
          <Route path="monitoring/codes" element={<RequirePerm perm="monitoring"><MonitoringStudentCodesPage /></RequirePerm>} />
          <Route path="monitoring/sittings" element={<RequirePerm perm="monitoring"><MonitoringSittingsPage /></RequirePerm>} />
          <Route path="monitoring/sittings/:id" element={<RequirePerm perm="monitoring"><MonitoringSittingPage /></RequirePerm>} />
          <Route path="monitoring/sittings/:id/live" element={<RequirePerm perm="monitoring"><MonitoringLivePage kind="sitting" /></RequirePerm>} />
          <Route path="monitoring/:id/live" element={<RequirePerm perm="monitoring"><MonitoringLivePage kind="test" /></RequirePerm>} />
          <Route path="monitoring/:id" element={<RequirePerm perm="monitoring"><MonitoringTestPage /></RequirePerm>} />
          <Route path="attendance" element={<RequirePerm perm="attendance"><AttendancePage /></RequirePerm>} />
          <Route path="attendance/analytics" element={<RequirePerm perm="attendance"><AttendanceAnalyticsPage /></RequirePerm>} />
          {/* Davomat analitikasi 2.0 — kunduzgi + kechki dars + yotoqxona (mijoz, 2026-10-11). */}
          <Route path="attendance/analytics-2" element={<RequirePerm perm="attendance"><AttendanceAnalytics2Page /></RequirePerm>} />
          {/* Qizil ro'yxat (2026-10-15): ko'rish — `attendance`, navbatda ishlash — `attendanceCases`. */}
          <Route path="attendance/red-list" element={<RequirePerm perm={['attendance', 'attendanceCases']}><AttendanceRedListPage /></RequirePerm>} />
          {/* Davomat BELGILASH — mas'ul xodim ekrani (mijoz, 2026-09-18).
              Ruxsat o'sha `attendance`: xodimga shu bitta ruxsat beriladi. */}
          <Route path="attendance/mark" element={<RequirePerm perm="attendanceMark"><DailyMarkingPage /></RequirePerm>} />
          <Route path="locations" element={<RequirePerm perm="students"><LocationPage /></RequirePerm>} />
          <Route path="parents" element={<RequirePerm perm="students"><ParentsPage /></RequirePerm>} />
          <Route path="app/teachers" element={<RequirePerm perm="app"><TeacherAppPage /></RequirePerm>} />
          {/* Oshxona menyusi Umumiy sozlamalar ichida — `settings` ham ochadi (server: CanteenController). */}
          <Route path="canteen" element={<RequirePerm perm={['app', 'settings']}><CanteenPage /></RequirePerm>} />
          <Route path="finance" element={<RequirePerm perm="finance"><FinancePage key="finance" /></RequirePerm>} />
          {/* Rol tekshiruvi sahifaning ichida (SPEC §4.3: faqat admin/direktor) */}
          <Route path="finance/money-flow" element={<Suspense fallback={<Loader label="Yuklanmoqda…" />}><MoneyFlowPage /></Suspense>} />
          {/* Abonementlar analitikasi (mijoz, 2026-10-09). Rol tekshiruvi sahifaning ichida. */}
          <Route path="finance/subscription-analytics" element={<Suspense fallback={<Loader label="Yuklanmoqda…" />}><SubscriptionAnalyticsPage /></Suspense>} />
          <Route path="finance/subscription-analytics/:classId" element={<Suspense fallback={<Loader label="Yuklanmoqda…" />}><SubscriptionClassPage /></Suspense>} />
          {/* Rol tekshiruvi sahifaning ichida (SPEC §4.3: faqat admin/direktor) */}
          <Route path="finance/arrears" element={<ArrearsPage />} />
          <Route path="finance/debtor-statuses" element={<DebtorStatusesPage />} />
          <Route path="finance/cash-day" element={<CashDayPage />} />
          <Route path="finance/reports" element={<FinancialReportsPage />} />
          <Route path="finance/transactions" element={<RequirePerm perm="finance"><TransactionsPage /></RequirePerm>} />
          <Route path="billing/invoices" element={<RequirePerm perm="finance"><InvoicesPage /></RequirePerm>} />
          <Route path="billing/categories" element={<RequirePerm perm="finance"><CategoriesPage /></RequirePerm>} />
          <Route path="billing/plans" element={<RequirePerm perm="finance"><PlansPage /></RequirePerm>} />
          <Route path="billing/settings" element={<RequirePerm perm="finance"><BillingSettingsPage /></RequirePerm>} />
          <Route path="finance/refunds" element={<RequirePerm perm="finance"><RefundsPage /></RequirePerm>} />
          {/* EduSchool'da alohida menyu yozuvi — bizda bitta sahifaning tablari. */}
          <Route path="finance/debtors" element={<RequirePerm perm="finance"><FinancePage key="finance-debtors" initialTab="debtors" /></RequirePerm>} />
          <Route path="finance/pnl" element={<RequirePerm perm="finance"><FinancePage key="finance-pnl" initialTab="pnl" /></RequirePerm>} />
          <Route path="finance/pnl-2" element={<RequirePerm perm="finance"><PnlExpectationPage /></RequirePerm>} />
          <Route path="finance/cashflow" element={<RequirePerm perm="finance"><FinancePage key="finance-cashflow" initialTab="cashflow" /></RequirePerm>} />
          {/* Sozlamalar EduSchool tuzilishida: to'rtta sahifa, har biri ichida bo'limlar. */}
          <Route path="settings/integrations" element={<RequirePerm perm="settings"><IntegrationsSettingsPage /></RequirePerm>} />
          <Route path="settings/general" element={<RequirePerm perm="settings"><GeneralSettingsPage /></RequirePerm>} />
          {/* Sotuv va marketing — ariza formalari, topshirilganlar, yangiliklar. */}
          <Route path="marketing/arizalar" element={<RequirePerm perm="marketing"><SurveysPage /></RequirePerm>} />
          <Route path="marketing/topshirilganlar" element={<RequirePerm perm="marketing"><SubmissionsPage /></RequirePerm>} />
          <Route path="marketing/yangiliklar" element={<RequirePerm perm="marketing"><NewsPage /></RequirePerm>} />
          {/* Qabul va Blok Test (admission-and-testing.md). */}
          <Route path="admission/candidates" element={<RequirePerm perm="admission"><CandidatesPage /></RequirePerm>} />
          <Route path="admission/candidates/:leadId" element={<RequirePerm perm="admission"><CandidateCardPage /></RequirePerm>} />
          <Route path="admission/banks" element={<RequirePerm perm="admission"><BanksPage /></RequirePerm>} />
          <Route path="admission/banks/:bankId" element={<RequirePerm perm="admission"><BankDetailPage /></RequirePerm>} />
          <Route path="exams/list" element={<RequirePerm perm="exams"><ExamsPage /></RequirePerm>} />
          <Route path="exams/types" element={<RequirePerm perm="exams"><ExamTypesPage /></RequirePerm>} />
          <Route path="exams/results" element={<RequirePerm perm="exams"><ResultsPage /></RequirePerm>} />
          <Route path="exams/interim" element={<RequirePerm perm="exams"><InterimTestsPage /></RequirePerm>} />
          <Route path="exams/results/:examId/entry" element={<RequirePerm perm="exams"><ResultEntryPage /></RequirePerm>} />
          <Route path="finance/bonus" element={<RequirePerm perm="finance"><AdjustmentsPage key="finance-bonus" kind="bonus" /></RequirePerm>} />
          <Route path="finance/penalty" element={<RequirePerm perm="finance"><AdjustmentsPage key="finance-penalty" kind="penalty" /></RequirePerm>} />
          <Route path="billing/subscriptions" element={<RequirePerm perm="finance"><SubscriptionsPage /></RequirePerm>} />
          <Route path="billing/discounts" element={<RequirePerm perm="finance"><DiscountsPage /></RequirePerm>} />
          <Route path="billing/expenses" element={<RequirePerm perm="finance"><ExpensesPage /></RequirePerm>} />
          <Route path="academic-year" element={<RequirePerm perm="academicYear"><AcademicYearPage /></RequirePerm>} />
          <Route path="settings" element={<Navigate to="/admin/settings/school" replace />} />
          <Route path="settings/:section" element={<RequirePerm perm="settings"><SettingsPage /></RequirePerm>} />
          <Route path="account" element={<AccountPage />} />

          {/* Boshqaruv */}
          <Route path="boshqaruv/gps" element={<RequirePerm perm="gps"><GpsPage /></RequirePerm>} />
          <Route path="boshqaruv/cameras" element={<RequirePerm perm="cameras"><CamerasPage /></RequirePerm>} />
          <Route path="boshqaruv/kuzatuv" element={<RequirePerm perm="teacherObservations"><TeacherObservationsPage /></RequirePerm>} />
          {/* Xodimlar — o'qituvchilar + boshqa xodimlar bitta ro'yxatda; sahifa ruxsati yo'q qismini yashiradi. */}
          <Route path="boshqaruv/staff" element={<RequirePerm perm={['staff', 'teachers']}><EmployeesPage /></RequirePerm>} />
          <Route path="boshqaruv/feedback" element={<RequirePerm perm="feedback"><FeedbackPage /></RequirePerm>} />
          <Route path="boshqaruv/polls" element={<RequirePerm perm="polls"><PollsPage /></RequirePerm>} />
          <Route path="boshqaruv/polls/:id" element={<RequirePerm perm="polls"><PollResultsPage /></RequirePerm>} />
          <Route path="boshqaruv/kpi" element={<RequirePerm perm="kpi"><KpiPage /></RequirePerm>} />
          {/* Dars tahlili (docs/modules/lesson-analysis.md §7) — bitta menyu yozuvi, ichida tablar
              Umumiy · Tahlillar · Reyting · Mezonlar. Mezonlarni o'zgartirish va o'chirish —
              faqat admin/superadmin (sahifa ichida; server ham tekshiradi). */}
          <Route path="boshqaruv/dars-tahlili" element={<RequirePerm perm="lessonAnalysis"><LessonAnalysisLayout /></RequirePerm>}>
            <Route index element={<LaDashboardPage />} />
            <Route path="tahlillar" element={<LaObservationsPage />} />
            <Route path="tahlillar/yangi" element={<LaObservationFormPage />} />
            <Route path="tahlillar/:id" element={<LaObservationDetailPage />} />
            <Route path="tahlillar/:id/tahrir" element={<LaObservationFormPage />} />
            <Route path="reyting" element={<LaRatingPage />} />
            <Route path="oqituvchi/:teacherId" element={<LaTeacherProfilePage />} />
            <Route path="mezonlar" element={<LaCriteriaPage />} />
          </Route>
          {/* HR → TOPSHIRIQLAR (docs/modules/hr-tasks.md §8) — the WunderkindHR panel. Access: admin/superadmin
              or staff with `hrTasks`; the scope (manager subtree / whole organisation) is enforced by the server. */}
          <Route path="hr/topshiriqlar" element={<RequirePerm perm="hrTasks"><HrDashboardPage /></RequirePerm>} />
          <Route path="hr/topshiriqlar/royxat" element={<RequirePerm perm="hrTasks"><HrTasksPage /></RequirePerm>} />
          <Route path="hr/topshiriqlar/royxat/yangi" element={<RequirePerm perm="hrTasks"><HrTaskCreatePage /></RequirePerm>} />
          <Route path="hr/topshiriqlar/takroriy" element={<RequirePerm perm="hrTasks"><HrTemplatesPage /></RequirePerm>} />
          <Route path="hr/topshiriqlar/xodimlar" element={<RequirePerm perm="hrTasks"><HrEmployeesPage /></RequirePerm>} />
          <Route path="hr/topshiriqlar/hisobotlar" element={<RequirePerm perm="hrTasks"><HrReportsPage /></RequirePerm>} />
          <Route path="hr/topshiriqlar/sozlamalar" element={<RequirePerm perm="hrTasks"><HrSettingsPage /></RequirePerm>} />
          {/* Rollar — alohida sahifa (ruxsatlar rolga beriladi) */}
          <Route path="boshqaruv/roles" element={<RequirePerm perm="staff"><RolesPage /></RequirePerm>} />
          {/* O'zgarishlar tarixi (audit-log.md) — own key, read gated on the server too. */}
          <Route path="audit" element={<RequirePerm perm="audit"><AuditLogPage /></RequirePerm>} />
          <Route element={<ProtectedRoute role="superadmin" />}>
            <Route path="boshqaruv/branches" element={<BranchesPage />} />
            <Route path="boshqaruv/ai" element={<AiConnectionsPage />} />
          </Route>
        </Route>
      </Route>

      {/* Mening topshiriqlarim (hr-tasks.md §8) — ANY panel user with an HR employee row, cashier included.
          Hence outside the /admin tree (its role="admin" gate rejects the cashier); the exact path outranks
          the `/admin` branch. Without an HR row the page explains why it is empty. */}
      <Route element={<ProtectedRoute roles={['staff', 'admin', 'superadmin', 'cashier']} />}>
        <Route path="/admin/hr/mening-topshiriqlarim" element={<AppLayout />}>
          <Route index element={<HrMyTasksPage />} />
        </Route>
        {/* HR → Bilimlar bazasi (docs/modules/wiki.md): har bir xodim (kassir ham) o'z eslatmalarini yozadi —
            ruxsat kalitisiz, shuning uchun /admin daraxtidan tashqarida (xuddi "Mening topshiriqlarim" kabi).
            «Xodimlar» tabi — faqat rahbariyat; buni server hal qiladi (`isLeader`). */}
        <Route path="/admin/bilimlar" element={<AppLayout />}>
          <Route index element={lazyPage(<WikiEntry />)} />
          <Route path="eslatmalar" element={lazyPage(<NotesPage mode="mine" showTabs />)} />
          <Route path="eslatmalar/:pageId" element={lazyPage(<NotesPage mode="mine" showTabs />)} />
          <Route path="xodimlar" element={lazyPage(<NotesPage mode="team" showTabs />)} />
          <Route path="xodimlar/:userId" element={lazyPage(<NotesPage mode="team" showTabs />)} />
          <Route path="xodimlar/:userId/:pageId" element={lazyPage(<NotesPage mode="team" showTabs />)} />
        </Route>
      </Route>

      {/* Kassa — kassir ish o'rni (P1-16). ATAYLAB /admin daraxtidan tashqarida:
          u yerdagi role="admin" darvozasi `staff` ni kiritib, `cashier` ni
          chiqarib yuboradi — bu yerda aynan teskarisi kerak. */}
      <Route element={<ProtectedRoute roles={['cashier', 'admin', 'superadmin', 'staff']} />}>
        <Route path="/cashier" element={<AppLayout />}>
          <Route index element={<CashierPage />} />
        </Route>
      </Route>

      {/* Ota-ona va o'quvchi portali — hozircha moliya ko'rinishi.
          Moliya vaqtincha yopiq bo'lsa (config/flags.ts) bosh sahifa yangiliklarni ochadi. */}
      <Route element={<ProtectedRoute role="parent" />}>
        <Route path="/parent" element={<AppLayout />}>
          <Route index element={SHOW_PARENT_FINANCE ? <FinanceView /> : <Navigate to="yangiliklar" replace />} />
          <Route path="yangiliklar" element={<PortalNewsPage />} />
        </Route>
      </Route>
      <Route element={<ProtectedRoute role="student" />}>
        <Route path="/student" element={<AppLayout />}>
          <Route index element={SHOW_PARENT_FINANCE ? <FinanceView /> : <Navigate to="yangiliklar" replace />} />
          <Route path="yangiliklar" element={<PortalNewsPage />} />
        </Route>
      </Route>

      {/* O'qituvchi — alohida o'rnatiladigan PWA (/teacher/, wwwroot/teacher statik ilova).
          SPA shu manzilga kelsa (login redirect / RootRedirect) to'liq sahifa bilan o'sha ilovaga o'tamiz. */}
      {/* Dars tahlilim (lesson-analysis.md §7) — o'qituvchi portalining SPA ichidagi yagona sahifasi.
          Aniq yo'l `/teacher/*` dan ustun turadi (react-router eng aniq moslikni tanlaydi).
          DIQQAT: server `/teacher/*` ning hammasini PWA index.html ga beradi (Program.cs MapFallback) —
          bu yo'llar to'g'ridan-to'g'ri ochilishi uchun serverda SPA index.html ga istisno kerak. */}
      <Route element={<ProtectedRoute role="teacher" />}>
        <Route path="/teacher/dars-tahlili" element={<AppLayout />}>
          <Route index element={<MyLessonAnalysisPage />} />
          <Route path=":id" element={<MyObservationDetailPage />} />
        </Route>
        {/* Uy vazifasi bajarilishi — the same SPA exception as Dars tahlilim (Program.cs MapFallback);
            the PWA's Profil screen links here. Own class + subject only (server gate). */}
        <Route path="/teacher/uy-vazifasi" element={<AppLayout />}>
          <Route index element={<RequirePerm perm="journal"><HomeworkCompletionPage scope="teacher" /></RequirePerm>} />
        </Route>
        {/* Ish reja — the same SPA exception (Program.cs MapFallback), curriculum-monitoring.md §1. */}
        <Route path="/teacher/ish-reja" element={<AppLayout />}>
          <Route index element={<TeacherCurriculumPage />} />
          <Route path=":id" element={<CurriculumPlanPage teacher />} />
        </Route>
        {/* Test savollarim — monitoring banki, ustoz Word'dan yuklaydi (curriculum-monitoring.md §2.2). Same SPA exception. */}
        <Route path="/teacher/savollar" element={<AppLayout />}>
          <Route index element={<MonitoringBanksPage scope="teacher" />} />
          <Route path=":id" element={<MonitoringBankPage scope="teacher" />} />
        </Route>
        {/* Eslatmalarim (Bilimlar bazasi, docs/modules/wiki.md) — the same SPA exception (Program.cs MapFallback). */}
        <Route path="/teacher/eslatmalar" element={<AppLayout />}>
          <Route index element={lazyPage(<NotesPage mode="mine" basePath="/teacher/eslatmalar" />)} />
          <Route path=":pageId" element={lazyPage(<NotesPage mode="mine" basePath="/teacher/eslatmalar" />)} />
        </Route>
      </Route>
      <Route path="/teacher/*" element={<TeacherAppRedirect />} />

      <Route path="*" element={<RootRedirect />} />
    </Routes>
  )
}
