using Microsoft.EntityFrameworkCore;
using SchoolLms.Domain;

namespace SchoolLms.Application.Abstractions;

/// <summary>
/// Ma'lumotlar bazasi konteksti abstraksiyasi. Application qatlamidagi xizmatlar
/// (Services) konkret <c>AppDbContext</c> (Infrastructure) o'rniga shu interfeysga
/// bog'lanadi — bu bog'liqlik yo'nalishini ichkariga (Domain/Application tomon)
/// saqlaydi. Infrastructure'dagi <c>AppDbContext</c> shu interfeysni implement qiladi,
/// DI esa <c>IAppDbContext</c> ni o'sha scoped <c>AppDbContext</c> ga ulaydi.
/// </summary>
public interface IAppDbContext
{
    DbSet<AppUser> Users { get; }
    DbSet<Student> Students { get; }
    DbSet<Teacher> Teachers { get; }
    DbSet<TeacherAttendance> TeacherAttendances { get; }
    DbSet<TurnstileEvent> TurnstileEvents { get; }
    DbSet<Bus> Buses { get; }
    DbSet<BusLocation> BusLocations { get; }
    DbSet<Camera> Cameras { get; }
    DbSet<Subject> Subjects { get; }
    DbSet<SchoolClass> Classes { get; }
    DbSet<Lead> Leads { get; }
    DbSet<LeadStage> LeadStages { get; }
    DbSet<Dish> Dishes { get; }
    DbSet<JournalEntry> JournalEntries { get; }
    DbSet<QuarterGrade> QuarterGrades { get; }
    DbSet<LessonNote> LessonNotes { get; }
    DbSet<ScheduleTemplate> ScheduleTemplates { get; }
    DbSet<WeekAssignment> WeekAssignments { get; }
    DbSet<AbsenceReason> AbsenceReasons { get; }

    /// <summary>Kunlik davomat belgilangani — izoh: <see cref="DailyAttendanceMark"/>.</summary>
    DbSet<DailyAttendanceMark> DailyAttendanceMarks { get; }
    DbSet<QuarterPeriod> Quarters { get; }
    DbSet<LessonTime> LessonTimes { get; }
    DbSet<Holiday> Holidays { get; }
    DbSet<DisciplineReason> DisciplineReasons { get; }
    DbSet<DisciplinePoint> DisciplinePoints { get; }
    DbSet<EvaluationType> EvaluationTypes { get; }
    DbSet<EvaluationGrade> EvaluationGrades { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<SchoolMeta> SchoolMeta { get; }
    DbSet<SchoolYearArchive> SchoolYearArchives { get; }
    DbSet<ChatMessage> ChatMessages { get; }
    DbSet<Broadcast> Broadcasts { get; }
    DbSet<PickupRequest> PickupRequests { get; }
    DbSet<TelegramRegistration> TelegramRegistrations { get; }
    DbSet<Assignment> Assignments { get; }
    DbSet<AssignmentType> AssignmentTypes { get; }
    DbSet<AssignmentMaterial> AssignmentMaterials { get; }
    DbSet<TestQuestion> TestQuestions { get; }
    DbSet<AssignmentSubmission> AssignmentSubmissions { get; }
    DbSet<UserSettings> UserSettings { get; }
    DbSet<ContractTemplate> ContractTemplates { get; }
    DbSet<Contract> Contracts { get; }
    DbSet<Branch> Branches { get; }
    DbSet<Feedback> Feedbacks { get; }

    // ---------- Vasiylar (SPEC §3.2) va Telegram Mini App (SPEC §6 Faza 3) ----------
    // `students.parent_phone` HALI HAM bor va uni o'qiydigan kod o'zgarmadi;
    // bu to'plam uning ustiga ko'p-ko'pga bog'lanishni qo'shadi, o'rniga emas
    // (docs/PENDING_WIRING.md — `parent_phone` ni yopish alohida vazifa).
    DbSet<Guardian> Guardians { get; }
    DbSet<StudentGuardian> StudentGuardians { get; }
    DbSet<TelegramAccount> TelegramAccounts { get; }
    DbSet<TelegramSavedAccount> TelegramSavedAccounts { get; }
    DbSet<TelegramLinkCode> TelegramLinkCodes { get; }
    DbSet<ChatRead> ChatReads { get; }

    // LMS (Ta'lim)
    DbSet<LmsSubject> LmsSubjects { get; }
    DbSet<LmsTopic> LmsTopics { get; }
    DbSet<LmsMaterial> LmsMaterials { get; }
    DbSet<LmsProgress> LmsProgresses { get; }

    // ---------- Moliya (billing) — SPEC §3.7, P1-04 ----------
    // Eski yassi moliya jadvallari (`finance_transactions`, `monthly_charges`) va
    // o'quvchi qatoridagi saqlangan qoldiq P1-21 da olib tashlandi — pul haqidagi
    // YAGONA manba shu to'plam.
    //
    // DIQQAT: `Payments`, `PaymentAllocations`, `LedgerEntries` — FAQAT INSERT.
    // `app_rw` rolida ularga UPDATE/DELETE huquqi yo'q (SPEC §4.1), shuning uchun
    // bu DbSet'lardan olingan entity'ni o'zgartirib `SaveChanges` qilish ishlab
    // turgan ilovada 42501 bilan YIQILADI — tuzatish `reversal_of` orqali bo'ladi.
    DbSet<FeeCategory> FeeCategories { get; }
    DbSet<StudentSubscription> StudentSubscriptions { get; }
    DbSet<SubscriptionPlan> SubscriptionPlans { get; }
    DbSet<DiscountType> DiscountTypes { get; }
    DbSet<InvoiceAdjustment> InvoiceAdjustments { get; }
    DbSet<StudentWithdrawal> StudentWithdrawals { get; }
    DbSet<Discount> Discounts { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<Payment> Payments { get; }
    DbSet<PaymentAllocation> PaymentAllocations { get; }
    DbSet<CashShift> CashShifts { get; }
    DbSet<Expense> Expenses { get; }
    DbSet<LedgerEntry> LedgerEntries { get; }
    DbSet<BillingSettings> BillingSettings { get; }

    /// <summary>
    /// Tungi tekshiruv bayroqlari (SPEC §4.6, P1-14). O'CHIRIB BO'LMAYDI:
    /// <c>app_rw</c> da DELETE yo'q, UPDATE esa faqat uchta "yopish" ustuniga
    /// (<c>Migrations/Sql/anomaly_guards.sql</c>).
    /// </summary>
    DbSet<FinanceAnomalyFlag> FinanceAnomalyFlags { get; }

    // ---------- Kassa stoli (docs/modules/finance-parity.md §3.1, A to'plami) ----------
    // Sxema oldin keladi, ekranlar keyin: bu uchtasini hozircha HECH BIR xizmat
    // o'qimaydi (S2 — kassa, S3 — qaytarim).
    //
    // DIQQAT: uchalasi ham FAQAT INSERT — `app_rw` da UPDATE/DELETE yo'q
    // (`Migrations/Sql/finance_parity_guards.sql`), ya'ni bu DbSet'lardan olingan
    // entity'ni o'zgartirib `SaveChanges` qilish 42501 bilan YIQILADI.

    /// <summary>
    /// Kassadan pul chiqishi (F1.04). Tuzatish faqat <c>ReversalOf</c> bilan.
    /// </summary>
    DbSet<CashHandover> CashHandovers { get; }

    /// <summary>
    /// O'quvchiga qaytarim (F1.05). Yagona ruxsat etilgan UPDATE — to'rtta
    /// "qaror" ustuni (<c>approved_by</c>, <c>approved_at</c>,
    /// <c>cash_shift_id</c>, <c>rejected_reason</c>), va u ham FAQAT BIR MARTA:
    /// qaror qo'yilgach <c>student_refunds_locked</c> trigger'i har qanday
    /// keyingi UPDATE ni 23514 bilan rad etadi.
    /// </summary>
    DbSet<StudentRefund> StudentRefunds { get; }

    /// <summary>
    /// Chiqim hujjatlari (F1.08) — pul yozuvining dalili. SELECT va INSERT,
    /// boshqa hech narsa: dalilni almashtirish summani o'zgartirish bilan bir
    /// og'irlikda.
    /// </summary>
    DbSet<ExpenseAttachment> ExpenseAttachments { get; }

    // ---------- Bonus / jarima (finance-parity.md §3.2, Batch B, F11.01/F11.02) ----------
    // `hr_employees` hali yo'q (HR-01/02/03 qurilmagan) — xodim identifikatsiyasi
    // `TeacherId`/`UserId` orqali, `hr_employees` o'zi ishlatadigan naqsh bilan
    // bir xil (`PayrollAdjustments.cs` boshidagi izoh).

    /// <summary>Sabab katalogi (F11.02) — moliyaviy emas, to'liq CRUD.</summary>
    DbSet<AdjustmentReason> AdjustmentReasons { get; }

    /// <summary>
    /// Bonus/jarima registri (F11.01). FAQAT INSERT — `app_rw` da UPDATE/DELETE
    /// yo'q (<c>payroll_adjustments_guards.sql</c>). Tuzatish faqat <c>ReversalOf</c> bilan.
    /// </summary>
    DbSet<PayrollAdjustment> PayrollAdjustments { get; }

    // ---------- Ikkinchi to'lqin (docs/modules/existing-module-gaps.md) ----------
    // Sxema oldin keladi, ekranlar keyin: bu to'plamni hozircha HECH BIR xizmat
    // o'qimaydi. Ular shu yerda ro'yxatda turibdi, chunki ketma-ket keladigan
    // uchta modul (qarzdorlar §3.5, sertifikatlar §2.3, arxiv sabablari §2.2)
    // aks holda shu bitta faylga uch marta tegishga majbur bo'lardi.
    DbSet<DebtorStatus> DebtorStatuses { get; }
    DbSet<DebtorAction> DebtorActions { get; }
    DbSet<CertificateType> CertificateTypes { get; }
    DbSet<Certificate> Certificates { get; }
    DbSet<StudentArchiveReason> StudentArchiveReasons { get; }
    DbSet<StudentArchiveReasonGroup> StudentArchiveReasonGroups { get; }

    // ---------- O'quv guruhlari va sinf a'zoligi (students-parity.md §3.1) ----------
    // Sxema oldin keladi (M-slice), xizmatlar keyin (1-slice). `class_memberships`
    // migratsiya lahzasida `students.class_name` dan to'ldirilgan NUSXA: a'zolik
    // xizmati ikkalasini birga yuritmaguncha haqiqat manbai `class_name`.
    DbSet<StudyGroup> StudyGroups { get; }
    DbSet<StudyGroupClass> StudyGroupClasses { get; }
    DbSet<StudyGroupTeacher> StudyGroupTeachers { get; }
    DbSet<StudyGroupMember> StudyGroupMembers { get; }
    DbSet<ClassMembership> ClassMemberships { get; }

    /// <summary>Sinf rahbarlari, ko'p-ko'pga — <c>teachers.homeroom_class</c> o'rnida (2026-10-09).</summary>
    DbSet<ClassHomeroomTeacher> ClassHomeroomTeachers { get; }

    /// <summary>Kelmaganlik haqida ota-onaga yuborilgan Telegram xabarlari (2026-10-11).</summary>
    DbSet<AbsenceNotice> AbsenceNotices { get; }

    /// <summary>Sinf rahbarining kelmagan kunga izohi (2026-10-26).</summary>
    DbSet<AbsenceComment> AbsenceComments { get; }

    /// <summary>E'lonning har bir oluvchisi va yetkazilish holati (2026-10-11).</summary>
    DbSet<BroadcastRecipient> BroadcastRecipients { get; }

    /// <summary>Qo'shimcha qo'ng'iroq jadvallari, ularning darslari va egalari (2026-10-11).</summary>
    DbSet<BellSchedule> BellSchedules { get; }
    DbSet<BellSchedulePeriod> BellSchedulePeriods { get; }
    DbSet<BellScheduleOwner> BellScheduleOwners { get; }

    // ---------- O'quvchi kartochkasi (students-parity.md §3.2) ----------
    DbSet<StudentStatus> StudentStatuses { get; }
    DbSet<StudentComment> StudentComments { get; }
    DbSet<StudentContract> StudentContracts { get; }
    DbSet<Room> Rooms { get; }

    // ---------- O'quv bo'limi pariteti, P2 (students-parity.md §3.3) ----------
    // Sxema oldin keladi, ekranlar keyin: bu uchtasini hozircha HECH BIR
    // xizmat o'qimaydi. Hammasi oddiy CRUD — moliyaviy jadval emas, ya'ni
    // `app_rw` da to'liq huquq bor (`students_parity_p2_guards.sql`).

    /// <summary>
    /// Sertifikatning QO'SHIMCHA fanlari (Z-3). `certificates.subject_id`
    /// ("asosiy fan") JOYIDA qoladi va migratsiya shu jadvalni undan BIR
    /// MARTA to'ldirgan — ikkalasini birga yuritish sertifikat xizmatining ishi.
    /// </summary>
    DbSet<CertificateSubject> CertificateSubjects { get; }

    /// <summary>
    /// O'quvchining turlangan joylashuvlari (L-2) — har turdan bittadan.
    /// Eski `students.latitude/longitude/location_address` ustunlari
    /// TEGILMAGAN va hali ham o'qiladi.
    /// </summary>
    DbSet<StudentLocation> StudentLocations { get; }

    /// <summary>
    /// Foydalanuvchi × ekran jadval ko'rinishi (X-1). Mavjud
    /// <see cref="UserSettings"/> (foydalanuvchiga bitta qator) bilan
    /// ALMASHTIRILMAYDI — u til/tema uchun, bu ustunlar uchun.
    /// </summary>
    DbSet<UserTableSetting> UserTableSettings { get; }

    // ---------- Kassalar (cash boxes) — "smena" o'rnini bosadi (2026-09) ----------
    // `payments`/`ledger_entries` bilan bir xil qoida: `CashBoxTransactions` —
    // FAQAT INSERT (`app_rw` da UPDATE/DELETE yo'q,
    // `Migrations/Sql/cash_boxes_guards.sql`). `CashBoxes` esa oddiy kataloq —
    // rename/deactivate uchun UPDATE bor, faqat DELETE yopiq.
    DbSet<CashBox> CashBoxes { get; }
    DbSet<CashBoxTransaction> CashBoxTransactions { get; }

    /// <summary>The receiver's answer to a transfer that needs acceptance — insert-only (<c>cash_box_transfer_decisions_guards.sql</c>).</summary>
    DbSet<CashBoxTransferDecision> CashBoxTransferDecisions { get; }

    /// <summary>
    /// Rejalashtirilgan chiqim shablonlari (F6.01, finance-parity.md §2.6).
    /// Moliyaviy EMAS — to'liq CRUD (<c>students_parity_p1_guards.sql</c>
    /// naqshi, <c>Migrations/Sql/expense_templates_guards.sql</c>). Shablon
    /// hech qachon jurnalga o'z-o'zidan tushmaydi — batafsil: <c>ExpenseTemplates.cs</c>.
    /// </summary>
    DbSet<ExpenseTemplate> ExpenseTemplates { get; }

    /// <summary>
    /// Tranzaksiya turi katalogi (Kirim/Chiqim) — kassa kirim shaklidagi
    /// "Tranzaksiya turi" tanlovi va moliya sozlamalari ekranining
    /// kataloglari. Moliyaviy EMAS — to'liq CRUD (<c>transaction_types_guards.sql</c>).
    /// Bonus/Jarima uchun <see cref="AdjustmentReason"/> ishlatiladi —
    /// <c>TransactionTypes.cs</c> boshidagi izoh.
    /// </summary>
    DbSet<TransactionType> TransactionTypes { get; }

    /// <summary>
    /// Mini-magazin (<c>docs/modules/shop.md</c>, 2026-10-15): the product catalogue (plain CRUD) and
    /// the lines a cash-box Kirim sold — insert-only (<c>Migrations/Sql/shop_guards.sql</c>).
    /// </summary>
    DbSet<ShopProduct> ShopProducts { get; }
    DbSet<ShopSaleLine> ShopSaleLines { get; }

    /// <summary>
    /// Savdo va marketing (<c>docs/modules/sales-marketing.md</c> §4) — ommaviy
    /// ariza formasi va yangiliklar lentasi. Moliyaviy EMAS: to'liq CRUD,
    /// birorta <c>REVOKE</c> yo'q (<c>sales_marketing_guards.sql</c>).
    /// </summary>
    DbSet<Survey> Surveys { get; }
    DbSet<SurveySubmission> SurveySubmissions { get; }
    DbSet<NewsItem> News { get; }

    /// <summary>Who a news item's Telegram message reached or missed (2026-10-12).</summary>
    DbSet<NewsTelegramRecipient> NewsTelegramRecipients { get; }

    /// <summary>
    /// Lid → o'quvchi statistikasi. Aylantirilgan lid o'chiriladi (mijoz qarori,
    /// 2026-09-22), bu yerda esa faqat SON qoladi — shaxsiy ma'lumotsiz.
    /// </summary>
    DbSet<LeadConversion> LeadConversions { get; }
    DbSet<FirstGradePlan> FirstGradePlans { get; }
    DbSet<NotificationState> NotificationStates { get; }
    DbSet<BoardingAttendance> BoardingAttendance { get; }
    /// <summary>Kechki dars va yotoqxona ro'yxatlari — qo'lda, sanali (2026-10-11).</summary>
    DbSet<BoardingRosterEntry> BoardingRosters { get; }
    /// <summary>Automatic Telegram messages to parents: rules and their log (2026-10-13).</summary>
    DbSet<AutoMessageRule> AutoMessageRules { get; }
    DbSet<AutoMessageLogEntry> AutoMessageLog { get; }
    DbSet<WeeklyBestPupil> WeeklyBestPupils { get; }
    DbSet<MonthlyBestPupil> MonthlyBestPupils { get; }
    /// <summary>Pupils' leaderboard: reasons and points added by hand (2026-11-08).</summary>
    DbSet<LeaderboardReason> LeaderboardReasons { get; }
    DbSet<LeaderboardAward> LeaderboardAwards { get; }
    /// <summary>Track groups' weekly interim tests and their results (2026-11-10).</summary>
    DbSet<InterimTest> InterimTests { get; }
    DbSet<InterimTestResult> InterimTestResults { get; }
    /// <summary>Blocks: merged classes split into two groups per subject (2026-11-18, docs/modules/blocks.md).</summary>
    DbSet<Block> Blocks { get; }
    DbSet<BlockClass> BlockClasses { get; }
    DbSet<BlockGroup> BlockGroups { get; }
    DbSet<BlockGroupTeacher> BlockGroupTeachers { get; }
    /// <summary>Weekly teaching load per owner × subject and teacher unavailability — timetable generator input (2026-11-21).</summary>
    DbSet<TeachingLoad> TeachingLoads { get; }
    DbSet<TeacherUnavailability> TeacherUnavailability { get; }
    DbSet<OwnerStudyDays> OwnerStudyDays { get; }
    /// <summary>One rule's run per period: status, approval, counts (2026-10-15).</summary>
    DbSet<AutoMessageRun> AutoMessageRuns { get; }
    /// <summary>Teacher certificates and named allowances paid with the salary (2026-10-15).</summary>
    DbSet<TeacherAllowance> TeacherAllowances { get; }
    /// <summary>Management observations about teachers — never shown to teachers (2026-12-24).</summary>
    DbSet<TeacherObservation> TeacherObservations { get; }
    /// <summary>Thank-you / warning messages sent after a test, once per exam, pupil and kind (2026-10-15).</summary>
    DbSet<ExamAwardNotice> ExamAwardNotices { get; }
    /// <summary>Attendance red list: follow-up cases, their actions and the criteria row (2026-10-15).</summary>
    DbSet<AttendanceCase> AttendanceCases { get; }
    DbSet<AttendanceCaseAction> AttendanceCaseActions { get; }
    DbSet<AttendanceRedListSettings> AttendanceRedListSettings { get; }
    /// <summary>Pupils' arrivals, departures and returns — the student flow report (2026-10-15).</summary>
    DbSet<StudentEvent> StudentEvents { get; }

    /// <summary>
    /// Admission, block test and seasonal assessment
    /// (<c>docs/modules/admission-and-testing.md</c> §5): one question bank, one
    /// delivery engine, one scoring engine. Not financial — full CRUD
    /// (<c>exam_guards.sql</c>). <see cref="QuestionOptions"/> carries the answer
    /// key: anything served to a candidate is projected onto a DTO without it (§7.7).
    /// </summary>
    DbSet<QuestionBank> QuestionBanks { get; }
    DbSet<Question> Questions { get; }
    DbSet<QuestionOption> QuestionOptions { get; }
    DbSet<ExamType> ExamTypes { get; }
    DbSet<Exam> Exams { get; }
    DbSet<ExamSection> ExamSections { get; }
    DbSet<ExamParticipant> ExamParticipants { get; }
    DbSet<ExamSectionScore> ExamSectionScores { get; }
    DbSet<ExamInvitation> ExamInvitations { get; }
    DbSet<ExamAttempt> ExamAttempts { get; }
    DbSet<ExamAnswer> ExamAnswers { get; }
    DbSet<SeasonalMark> SeasonalMarks { get; }

    /// <summary>
    /// Dars tahlili (<c>docs/modules/lesson-analysis.md</c> §3): checklist sections and
    /// criteria, observations and their per-criterion answers. Not financial — full CRUD.
    /// </summary>
    DbSet<LessonObservationTemplate> LessonObservationTemplates { get; }
    DbSet<LessonObservationSection> LessonObservationSections { get; }
    DbSet<LessonObservationCriterion> LessonObservationCriteria { get; }
    DbSet<LessonObservation> LessonObservations { get; }
    DbSet<LessonObservationDetail> LessonObservationDetails { get; }

    /// <summary>
    /// HR topshiriqlari (<c>docs/modules/hr-tasks.md</c> §4): the WunderkindHR staff-task tables.
    /// Not financial — full CRUD.
    /// </summary>
    DbSet<HrPosition> HrPositions { get; }
    DbSet<HrEmployee> HrEmployees { get; }
    DbSet<HrEmployeeManager> HrEmployeeManagers { get; }
    DbSet<HrTaskTemplate> HrTaskTemplates { get; }
    DbSet<HrTask> HrTasks { get; }
    DbSet<HrTaskProof> HrTaskProofs { get; }
    DbSet<HrTaskProgress> HrTaskProgress { get; }
    DbSet<HrTaskAttachment> HrTaskAttachments { get; }
    DbSet<HrTaskReminder> HrTaskReminders { get; }
    DbSet<HrSettings> HrSettings { get; }
    DbSet<HrJobRun> HrJobRuns { get; }
    /// <summary>AI task proposals waiting for the director (docs/modules/hr-ai-tasks.md).</summary>
    DbSet<HrAiDraft> HrAiDrafts { get; }

    /// <summary>Taklif va shikoyatlar workflow: departments, their responsible people, item history.</summary>
    DbSet<FeedbackDepartment> FeedbackDepartments { get; }
    DbSet<FeedbackDepartmentMember> FeedbackDepartmentMembers { get; }
    DbSet<FeedbackEvent> FeedbackEvents { get; }

    /// <summary>O'rindosh ustoz: a lesson on a date taught by another teacher.</summary>
    DbSet<LessonSubstitution> LessonSubstitutions { get; }
    DbSet<ExternalSubstitute> ExternalSubstitutes { get; }

    /// <summary>So'rovnomalar va NPS (Polls.cs).</summary>
    DbSet<Poll> Polls { get; }
    DbSet<PollQuestion> PollQuestions { get; }
    DbSet<PollResponse> PollResponses { get; }
    DbSet<PollAnswer> PollAnswers { get; }
    /// <summary>KPI weights — one row.</summary>
    DbSet<KpiSettings> KpiSettings { get; }

    /// <summary>Ishga qabul va adaptatsiya (Recruitment.cs).</summary>
    DbSet<Vacancy> Vacancies { get; }
    DbSet<JobApplicant> JobApplicants { get; }
    DbSet<ApplicantStageResult> ApplicantStageResults { get; }
    DbSet<ApplicantEvent> ApplicantEvents { get; }
    DbSet<OnboardingStepTemplate> OnboardingStepTemplates { get; }
    DbSet<ApplicantOnboardingStep> ApplicantOnboardingSteps { get; }

    /// <summary>Bilimlar bazasi — xodimlarning shaxsiy eslatmalari (Wiki.cs, docs/modules/wiki.md).</summary>
    DbSet<WikiPage> WikiPages { get; }

    /// <summary>Ish reja va ichki monitoring (Curriculum.cs, Monitoring.cs — docs/modules/curriculum-monitoring.md).</summary>
    DbSet<CurriculumPlan> CurriculumPlans { get; }
    DbSet<CurriculumTopic> CurriculumTopics { get; }
    DbSet<CurriculumProgress> CurriculumProgress { get; }
    DbSet<MonitoringBank> MonitoringBanks { get; }
    DbSet<MonitoringQuestion> MonitoringQuestions { get; }
    DbSet<MonitoringTest> MonitoringTests { get; }
    DbSet<MonitoringItem> MonitoringItems { get; }
    DbSet<MonitoringParticipant> MonitoringParticipants { get; }
    DbSet<MonitoringSitting> MonitoringSittings { get; }
    DbSet<MonitoringSittingCode> MonitoringSittingCodes { get; }
    DbSet<MonitoringStudentCode> MonitoringStudentCodes { get; }

    /// <summary>Olimpiada (Olympiad.cs, docs/modules/olympiad.md).</summary>
    DbSet<OlympiadSettings> OlympiadSettings { get; }
    DbSet<OlympiadChannel> OlympiadChannels { get; }
    DbSet<OlympiadBotUser> OlympiadBotUsers { get; }
    DbSet<OlympiadParticipant> OlympiadParticipants { get; }
    DbSet<OlympiadEvent> OlympiadEvents { get; }
    DbSet<OlympiadRegistration> OlympiadRegistrations { get; }
    DbSet<OlympiadReminder> OlympiadReminders { get; }
    DbSet<OlympiadBroadcast> OlympiadBroadcasts { get; }
    DbSet<OlympiadDelivery> OlympiadDeliveries { get; }
    DbSet<OlympiadTemplate> OlympiadTemplates { get; }
    DbSet<OlympiadMediaCache> OlympiadMediaCache { get; }

    int SaveChanges();
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Aniq tranzaksiya ochadi — bir nechta <c>SaveChanges</c> ni BITTA atomar
    /// amalga birlashtirish uchun.
    ///
    /// <para>
    /// P1-07 da qo'shildi va moliya uchun MAJBURIY. To'lov qabul qilish
    /// (P1-11) to'rtta narsani yozadi: <c>payments</c>, <c>payment_allocations</c>,
    /// hisob-faktura statusi va ledger yozuvlari. <c>LedgerService.PostAsync</c>
    /// o'z <c>SaveChanges</c> ini chaqiradi, ya'ni tranzaksiyasiz bu ikki
    /// alohida commit bo'lardi — orada jarayon o'lsa, bazada LEDGERSIZ TO'LOV
    /// qolardi. Pulda bunday holat tuzatib bo'lmaydigan farq beradi.
    /// </para>
    /// </summary>
    Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default);
}
