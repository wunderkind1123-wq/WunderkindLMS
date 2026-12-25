using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Domain;

namespace SchoolLms.Infrastructure.Data;

/// <summary>
/// Maktab ma'lumotlar bazasi (bitta maktab — multi-tenant emas).
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IAppDbContext
{
    // Maktab ma'lumotlari
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AccessRole> AccessRoles => Set<AccessRole>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<TeacherAttendance> TeacherAttendances => Set<TeacherAttendance>();
    public DbSet<TurnstileEvent> TurnstileEvents => Set<TurnstileEvent>();
    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<BusLocation> BusLocations => Set<BusLocation>();
    public DbSet<Camera> Cameras => Set<Camera>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadStage> LeadStages => Set<LeadStage>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<QuarterGrade> QuarterGrades => Set<QuarterGrade>();
    public DbSet<LessonNote> LessonNotes => Set<LessonNote>();
    public DbSet<ScheduleTemplate> ScheduleTemplates => Set<ScheduleTemplate>();
    public DbSet<WeekAssignment> WeekAssignments => Set<WeekAssignment>();
    public DbSet<AbsenceReason> AbsenceReasons => Set<AbsenceReason>();

    /// <summary>Kunlik davomat belgilangani — izoh: <see cref="DailyAttendanceMark"/>.</summary>
    public DbSet<DailyAttendanceMark> DailyAttendanceMarks => Set<DailyAttendanceMark>();
    public DbSet<QuarterPeriod> Quarters => Set<QuarterPeriod>();
    public DbSet<LessonTime> LessonTimes => Set<LessonTime>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<DisciplineReason> DisciplineReasons => Set<DisciplineReason>();
    public DbSet<DisciplinePoint> DisciplinePoints => Set<DisciplinePoint>();
    public DbSet<EvaluationType> EvaluationTypes => Set<EvaluationType>();
    public DbSet<EvaluationGrade> EvaluationGrades => Set<EvaluationGrade>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SchoolMeta> SchoolMeta => Set<SchoolMeta>();
    public DbSet<SchoolYearArchive> SchoolYearArchives => Set<SchoolYearArchive>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<Broadcast> Broadcasts => Set<Broadcast>();
    public DbSet<PickupRequest> PickupRequests => Set<PickupRequest>();
    public DbSet<TelegramRegistration> TelegramRegistrations => Set<TelegramRegistration>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentType> AssignmentTypes => Set<AssignmentType>();
    public DbSet<AssignmentMaterial> AssignmentMaterials => Set<AssignmentMaterial>();
    public DbSet<TestQuestion> TestQuestions => Set<TestQuestion>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();
    public DbSet<ContractTemplate> ContractTemplates => Set<ContractTemplate>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();

    // Vasiylar (SPEC §3.2) va Telegram Mini App bog'lanishi (SPEC §6 Faza 3).
    // Konfiguratsiya: GuardianModel.cs.
    public DbSet<Guardian> Guardians => Set<Guardian>();
    public DbSet<StudentGuardian> StudentGuardians => Set<StudentGuardian>();
    public DbSet<TelegramAccount> TelegramAccounts => Set<TelegramAccount>();
    public DbSet<TelegramSavedAccount> TelegramSavedAccounts => Set<TelegramSavedAccount>();
    public DbSet<TelegramLinkCode> TelegramLinkCodes => Set<TelegramLinkCode>();
    public DbSet<ChatRead> ChatReads => Set<ChatRead>();

    // LMS (Ta'lim)
    public DbSet<LmsSubject> LmsSubjects => Set<LmsSubject>();
    public DbSet<LmsModule> LmsModules => Set<LmsModule>();
    public DbSet<LmsTopic> LmsTopics => Set<LmsTopic>();
    public DbSet<LmsMaterial> LmsMaterials => Set<LmsMaterial>();
    public DbSet<LmsProgress> LmsProgresses => Set<LmsProgress>();

    // Moliya (billing) — SPEC §3.7, P1-04. Eski yassi moliya jadvallari P1-21 da
    // olib tashlandi; bu to'plam YAGONA pul manbai. Konfiguratsiya BillingModel.cs da.
    public DbSet<FeeCategory> FeeCategories => Set<FeeCategory>();
    public DbSet<StudentSubscription> StudentSubscriptions => Set<StudentSubscription>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<DiscountType> DiscountTypes => Set<DiscountType>();
    public DbSet<InvoiceAdjustment> InvoiceAdjustments => Set<InvoiceAdjustment>();
    public DbSet<StudentWithdrawal> StudentWithdrawals => Set<StudentWithdrawal>();
    public DbSet<Discount> Discounts => Set<Discount>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<CashShift> CashShifts => Set<CashShift>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<BillingSettings> BillingSettings => Set<BillingSettings>();

    // Tungi tekshiruv bayroqlari — SPEC §4.6, P1-14. Konfiguratsiya: AnomalyModel.cs.
    public DbSet<FinanceAnomalyFlag> FinanceAnomalyFlags => Set<FinanceAnomalyFlag>();

    // Kassa stoli — moliya pariteti, A to'plami (finance-parity.md §3.1).
    // Konfiguratsiya: FinanceParityModel.cs. Sxema oldin keladi, ekranlar keyin:
    // bu uchtasini hozircha HECH BIR xizmat o'qimaydi (S2 va S3 yozadi).
    //
    // DIQQAT: uchalasi ham FAQAT INSERT. `app_rw` da UPDATE/DELETE yo'q
    // (finance_parity_guards.sql), yagona istisno — `StudentRefunds` ning
    // to'rtta "qaror" ustuni, va ular ham bir marta yozilgach trigger bilan
    // qulflanadi.
    public DbSet<CashHandover> CashHandovers => Set<CashHandover>();
    public DbSet<StudentRefund> StudentRefunds => Set<StudentRefund>();
    public DbSet<ExpenseAttachment> ExpenseAttachments => Set<ExpenseAttachment>();

    // Bonus / jarima — moliya pariteti, Batch B (finance-parity.md §3.2, F11.01/F11.02).
    // Konfiguratsiya: PayrollAdjustmentsModel.cs.
    //
    // DIQQAT: `PayrollAdjustments` FAQAT INSERT. `app_rw` da UPDATE/DELETE yo'q
    // (payroll_adjustments_guards.sql) — xato yozuv `ReversalOf` bilan tuzatiladi.
    // `AdjustmentReasons` esa oddiy katalog — to'liq CRUD.
    public DbSet<AdjustmentReason> AdjustmentReasons => Set<AdjustmentReason>();
    public DbSet<PayrollAdjustment> PayrollAdjustments => Set<PayrollAdjustment>();

    // Ikkinchi to'lqin (docs/modules/existing-module-gaps.md): qarzdorlar ish oqimi
    // (§3.5), sertifikatlar (§2.3) va arxivlash sabablari katalogi (§2.2).
    // Konfiguratsiya: ParityModel.cs. Hozircha ilovadan HECH KIM o'qimaydi —
    // sxema oldin keladi, ekranlar keyin.
    public DbSet<DebtorStatus> DebtorStatuses => Set<DebtorStatus>();
    public DbSet<DebtorAction> DebtorActions => Set<DebtorAction>();
    public DbSet<CertificateType> CertificateTypes => Set<CertificateType>();
    public DbSet<Certificate> Certificates => Set<Certificate>();
    public DbSet<StudentArchiveReason> StudentArchiveReasons => Set<StudentArchiveReason>();
    public DbSet<StudentArchiveReasonGroup> StudentArchiveReasonGroups => Set<StudentArchiveReasonGroup>();

    // O'quv guruhlari va sinf a'zoligi (docs/modules/students-parity.md §3.1).
    // Konfiguratsiya: StudyGroupModel.cs. Hozircha ilovadan HECH KIM o'qimaydi —
    // `students.class_name` haqiqat manbai bo'lib qoladi (1-slice xizmati chiqmaguncha).
    public DbSet<StudyGroup> StudyGroups => Set<StudyGroup>();
    public DbSet<StudyGroupClass> StudyGroupClasses => Set<StudyGroupClass>();
    public DbSet<StudyGroupTeacher> StudyGroupTeachers => Set<StudyGroupTeacher>();
    public DbSet<StudyGroupMember> StudyGroupMembers => Set<StudyGroupMember>();
    public DbSet<ClassMembership> ClassMemberships => Set<ClassMembership>();

    // Sinf rahbarlari, ko'p-ko'pga (2026-10-09). Konfiguratsiya: HomeroomModel.cs.
    public DbSet<ClassHomeroomTeacher> ClassHomeroomTeachers => Set<ClassHomeroomTeacher>();

    // Kelmaganlik haqida ota-onaga Telegram xabarlari (2026-10-11). Konfiguratsiya: AbsenceNoticeModel.cs.
    public DbSet<AbsenceNotice> AbsenceNotices => Set<AbsenceNotice>();
    // Sinf rahbarining kelmagan kunga izohi (2026-10-26). Konfiguratsiya: AbsenceNoticeModel.cs.
    public DbSet<AbsenceComment> AbsenceComments => Set<AbsenceComment>();
    public DbSet<BroadcastRecipient> BroadcastRecipients => Set<BroadcastRecipient>();

    // Qo'shimcha qo'ng'iroq jadvallari (2026-10-11). Konfiguratsiya: BellScheduleModel.cs.
    public DbSet<BellSchedule> BellSchedules => Set<BellSchedule>();
    public DbSet<BellSchedulePeriod> BellSchedulePeriods => Set<BellSchedulePeriod>();
    public DbSet<BellScheduleOwner> BellScheduleOwners => Set<BellScheduleOwner>();

    // O'quvchi kartochkasining qo'shimcha qismlari (students-parity.md §3.2).
    // Sxema oldin, ekranlar keyin — hozircha ilovadan hech kim o'qimaydi.
    public DbSet<StudentStatus> StudentStatuses => Set<StudentStatus>();
    public DbSet<StudentComment> StudentComments => Set<StudentComment>();
    public DbSet<StudentContract> StudentContracts => Set<StudentContract>();
    public DbSet<Room> Rooms => Set<Room>();

    // O'quv bo'limi pariteti, P2 (students-parity.md §3.3). Konfiguratsiya:
    // StudentsParityP2Model.cs. Sxema oldin, ekranlar keyin — hozircha
    // ilovadan hech kim o'qimaydi (§4.4 dagi kichik slice'lar o'qiydi).
    public DbSet<CertificateSubject> CertificateSubjects => Set<CertificateSubject>();
    public DbSet<StudentLocation> StudentLocations => Set<StudentLocation>();
    public DbSet<UserTableSetting> UserTableSettings => Set<UserTableSetting>();

    // Kassalar (cash boxes) — "smena" o'rnini bosadi (2026-09). Konfiguratsiya:
    // CashBoxModel.cs. `CashBoxTransactions` FAQAT INSERT (finance-parity
    // naqshi), `CashBoxes` — oddiy kataloq (DELETE yopiq, UPDATE ochiq).
    public DbSet<CashBox> CashBoxes => Set<CashBox>();
    public DbSet<CashBoxTransaction> CashBoxTransactions => Set<CashBoxTransaction>();
    public DbSet<CashBoxTransferDecision> CashBoxTransferDecisions => Set<CashBoxTransferDecision>();

    // Rejalashtirilgan chiqim shablonlari (F6.01, finance-parity.md §2.6).
    // Konfiguratsiya: ExpenseTemplateModel.cs.
    public DbSet<ExpenseTemplate> ExpenseTemplates => Set<ExpenseTemplate>();

    // Tranzaksiya turi katalogi (Kirim/Chiqim) — kassa kirim shakli va moliya
    // sozlamalari ekrani. Konfiguratsiya: TransactionTypeModel.cs.
    public DbSet<TransactionType> TransactionTypes => Set<TransactionType>();

    // Mini-magazin (shop.md, 2026-10-15): catalogue + insert-only sale lines. Configuration: ShopModel.cs.
    public DbSet<ShopProduct> ShopProducts => Set<ShopProduct>();
    public DbSet<ShopSaleLine> ShopSaleLines => Set<ShopSaleLine>();

    // Savdo va marketing (sales-marketing.md §4): ommaviy ariza formasi va
    // yangiliklar. Konfiguratsiya: SalesMarketingModel.cs — `Lead` ning uchta
    // yangi ustuni ham o'sha yerda.
    public DbSet<Survey> Surveys => Set<Survey>();
    public DbSet<SurveySubmission> SurveySubmissions => Set<SurveySubmission>();
    public DbSet<NewsItem> News => Set<NewsItem>();
    public DbSet<NewsTelegramRecipient> NewsTelegramRecipients => Set<NewsTelegramRecipient>();
    /// <summary>Lid → o'quvchi statistikasi (lid o'zi o'chiriladi, son qoladi).</summary>
    public DbSet<LeadConversion> LeadConversions => Set<LeadConversion>();
    public DbSet<FirstGradePlan> FirstGradePlans => Set<FirstGradePlan>();
    public DbSet<NotificationState> NotificationStates => Set<NotificationState>();
    public DbSet<BoardingAttendance> BoardingAttendance => Set<BoardingAttendance>();
    // Kechki dars va yotoqxona ro'yxatlari — qo'lda, sanali (2026-10-11).
    public DbSet<BoardingRosterEntry> BoardingRosters => Set<BoardingRosterEntry>();
    // Automatic Telegram messages to parents (auto-messages.md, 2026-10-13).
    public DbSet<AutoMessageRule> AutoMessageRules => Set<AutoMessageRule>();
    public DbSet<AutoMessageLogEntry> AutoMessageLog => Set<AutoMessageLogEntry>();
    public DbSet<WeeklyBestPupil> WeeklyBestPupils => Set<WeeklyBestPupil>();
    public DbSet<MonthlyBestPupil> MonthlyBestPupils => Set<MonthlyBestPupil>();
    public DbSet<AutoMessageRun> AutoMessageRuns => Set<AutoMessageRun>();
    // O'quvchilar leaderboardi — qo'lda qo'shilgan ballar (2026-11-08). Konfiguratsiya: LeaderboardModel.cs.
    public DbSet<LeaderboardReason> LeaderboardReasons => Set<LeaderboardReason>();
    public DbSet<LeaderboardAward> LeaderboardAwards => Set<LeaderboardAward>();
    // Yo'nalishlarning haftalik oraliq testlari (2026-11-10). Konfiguratsiya: InterimTestModel.cs.
    public DbSet<InterimTest> InterimTests => Set<InterimTest>();
    public DbSet<InterimTestResult> InterimTestResults => Set<InterimTestResult>();
    // Bloklar — birlashgan va daraja guruhlari (2026-11-18). Konfiguratsiya: BlockModel.cs.
    public DbSet<Block> Blocks => Set<Block>();
    public DbSet<BlockClass> BlockClasses => Set<BlockClass>();
    public DbSet<BlockGroup> BlockGroups => Set<BlockGroup>();
    public DbSet<BlockGroupTeacher> BlockGroupTeachers => Set<BlockGroupTeacher>();
    // Yuklama va ustoz bandligi — avtomatik jadval tuzish (2026-11-21). Konfiguratsiya: TeachingLoadModel.cs.
    public DbSet<TeachingLoad> TeachingLoads => Set<TeachingLoad>();
    public DbSet<TeacherUnavailability> TeacherUnavailability => Set<TeacherUnavailability>();
    public DbSet<OwnerStudyDays> OwnerStudyDays => Set<OwnerStudyDays>();
    // Teacher certificates and named allowances paid with the salary (teacher-allowances.md, 2026-10-15).
    public DbSet<TeacherAllowance> TeacherAllowances => Set<TeacherAllowance>();
    // Rahbariyat kuzatuvi — o'qituvchiga ko'rinmaydi (teacher-observations.md, 2026-12-24).
    public DbSet<TeacherObservation> TeacherObservations => Set<TeacherObservation>();
    // Thank-you / warning messages after a test (exam-awards.md, 2026-10-15).
    public DbSet<ExamAwardNotice> ExamAwardNotices => Set<ExamAwardNotice>();
    // Attendance red list: follow-up cases with parents (attendance-red-list.md, 2026-10-15).
    public DbSet<AttendanceCase> AttendanceCases => Set<AttendanceCase>();
    public DbSet<AttendanceCaseAction> AttendanceCaseActions => Set<AttendanceCaseAction>();
    public DbSet<AttendanceRedListSettings> AttendanceRedListSettings => Set<AttendanceRedListSettings>();
    // Pupils' arrivals, departures and returns (student-flow.md, 2026-10-15).
    public DbSet<StudentEvent> StudentEvents => Set<StudentEvent>();

    // Admission, block test and seasonal assessment (admission-and-testing.md §5).
    // Configuration: ExamModel.cs — `leads.admission_status` and
    // `school_meta.admission_show_answers_to_candidate` are configured there too.
    // Not financial: full CRUD for `app_rw` (exam_guards.sql).
    public DbSet<QuestionBank> QuestionBanks => Set<QuestionBank>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<ExamType> ExamTypes => Set<ExamType>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<ExamSection> ExamSections => Set<ExamSection>();
    public DbSet<ExamParticipant> ExamParticipants => Set<ExamParticipant>();
    public DbSet<ExamSectionScore> ExamSectionScores => Set<ExamSectionScore>();
    public DbSet<ExamInvitation> ExamInvitations => Set<ExamInvitation>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<ExamAnswer> ExamAnswers => Set<ExamAnswer>();
    public DbSet<SeasonalMark> SeasonalMarks => Set<SeasonalMark>();

    // Read-only MCP server for AI clients (docs/modules/mcp-readonly.md). Configuration:
    // McpModel.cs. Written ONLY by the OAuth/audit path on this (app_rw) context — the
    // MCP tools themselves read through ReadOnlyDatabase (app_ro) and never see these.
    public DbSet<McpClient> McpClients => Set<McpClient>();
    public DbSet<McpGrant> McpGrants => Set<McpGrant>();
    public DbSet<McpAuthCode> McpAuthCodes => Set<McpAuthCode>();
    public DbSet<McpToken> McpTokens => Set<McpToken>();
    public DbSet<McpAuditEntry> McpAudit => Set<McpAuditEntry>();

    // Dars tahlili — lesson observation checklist + teacher rating
    // (docs/modules/lesson-analysis.md §3). Configuration: LessonAnalysisModel.cs.
    public DbSet<LessonObservationTemplate> LessonObservationTemplates => Set<LessonObservationTemplate>();
    public DbSet<LessonObservationSection> LessonObservationSections => Set<LessonObservationSection>();
    public DbSet<LessonObservationCriterion> LessonObservationCriteria => Set<LessonObservationCriterion>();
    public DbSet<LessonObservation> LessonObservations => Set<LessonObservation>();
    public DbSet<LessonObservationDetail> LessonObservationDetails => Set<LessonObservationDetail>();

    // HR topshiriqlari — staff tasks, the WunderkindHR port (docs/modules/hr-tasks.md §4).
    // Configuration: HrTasksModel.cs.
    public DbSet<HrPosition> HrPositions => Set<HrPosition>();
    public DbSet<HrEmployee> HrEmployees => Set<HrEmployee>();
    public DbSet<HrEmployeeManager> HrEmployeeManagers => Set<HrEmployeeManager>();
    public DbSet<HrTaskTemplate> HrTaskTemplates => Set<HrTaskTemplate>();
    public DbSet<HrTask> HrTasks => Set<HrTask>();
    public DbSet<HrTaskProof> HrTaskProofs => Set<HrTaskProof>();
    public DbSet<HrTaskProgress> HrTaskProgress => Set<HrTaskProgress>();
    public DbSet<HrTaskAttachment> HrTaskAttachments => Set<HrTaskAttachment>();
    public DbSet<HrTaskReminder> HrTaskReminders => Set<HrTaskReminder>();
    public DbSet<HrSettings> HrSettings => Set<HrSettings>();
    public DbSet<HrJobRun> HrJobRuns => Set<HrJobRun>();
    // AI task drafts (docs/modules/hr-ai-tasks.md). Configuration: HrAiModel.cs.
    public DbSet<HrAiDraft> HrAiDrafts => Set<HrAiDraft>();

    // Taklif va shikoyatlar workflow (FeedbackWorkflow.cs). Configuration: FeedbackModel.cs.
    public DbSet<FeedbackDepartment> FeedbackDepartments => Set<FeedbackDepartment>();
    public DbSet<FeedbackDepartmentMember> FeedbackDepartmentMembers => Set<FeedbackDepartmentMember>();
    public DbSet<FeedbackEvent> FeedbackEvents => Set<FeedbackEvent>();

    // O'rindosh ustoz (LessonSubstitution.cs). Configuration: FeedbackModel.cs → LessonSubstitutionModel.
    public DbSet<LessonSubstitution> LessonSubstitutions => Set<LessonSubstitution>();
    public DbSet<ExternalSubstitute> ExternalSubstitutes => Set<ExternalSubstitute>();

    // So'rovnomalar va NPS, KPI (Polls.cs). Configuration: PollModel.cs.
    public DbSet<Poll> Polls => Set<Poll>();
    public DbSet<PollQuestion> PollQuestions => Set<PollQuestion>();
    public DbSet<PollResponse> PollResponses => Set<PollResponse>();
    public DbSet<PollAnswer> PollAnswers => Set<PollAnswer>();
    public DbSet<KpiSettings> KpiSettings => Set<KpiSettings>();

    // Ishga qabul va adaptatsiya (Recruitment.cs). Configuration: RecruitmentModel.cs.
    public DbSet<Vacancy> Vacancies => Set<Vacancy>();
    public DbSet<JobApplicant> JobApplicants => Set<JobApplicant>();
    public DbSet<ApplicantStageResult> ApplicantStageResults => Set<ApplicantStageResult>();
    public DbSet<ApplicantEvent> ApplicantEvents => Set<ApplicantEvent>();
    public DbSet<OnboardingStepTemplate> OnboardingStepTemplates => Set<OnboardingStepTemplate>();
    public DbSet<ApplicantOnboardingStep> ApplicantOnboardingSteps => Set<ApplicantOnboardingStep>();

    // Bilimlar bazasi — shaxsiy eslatmalar (Wiki.cs). Configuration: WikiModel.cs.
    public DbSet<WikiPage> WikiPages => Set<WikiPage>();

    // Ish reja va ichki monitoring (CurriculumMonitoringModel.cs).
    public DbSet<CurriculumPlan> CurriculumPlans => Set<CurriculumPlan>();
    public DbSet<CurriculumTopic> CurriculumTopics => Set<CurriculumTopic>();
    public DbSet<CurriculumProgress> CurriculumProgress => Set<CurriculumProgress>();
    public DbSet<MonitoringBank> MonitoringBanks => Set<MonitoringBank>();
    public DbSet<MonitoringQuestion> MonitoringQuestions => Set<MonitoringQuestion>();
    public DbSet<MonitoringTest> MonitoringTests => Set<MonitoringTest>();
    public DbSet<MonitoringItem> MonitoringItems => Set<MonitoringItem>();
    public DbSet<MonitoringParticipant> MonitoringParticipants => Set<MonitoringParticipant>();
    public DbSet<MonitoringSitting> MonitoringSittings => Set<MonitoringSitting>();
    public DbSet<MonitoringSittingCode> MonitoringSittingCodes => Set<MonitoringSittingCode>();
    public DbSet<MonitoringStudentCode> MonitoringStudentCodes => Set<MonitoringStudentCode>();

    // Olimpiada (Olympiad.cs, docs/modules/olympiad.md). Configuration: OlympiadModel.cs.
    public DbSet<OlympiadSettings> OlympiadSettings => Set<OlympiadSettings>();
    public DbSet<OlympiadChannel> OlympiadChannels => Set<OlympiadChannel>();
    public DbSet<OlympiadBotUser> OlympiadBotUsers => Set<OlympiadBotUser>();
    public DbSet<OlympiadParticipant> OlympiadParticipants => Set<OlympiadParticipant>();
    public DbSet<OlympiadEvent> OlympiadEvents => Set<OlympiadEvent>();
    public DbSet<OlympiadRegistration> OlympiadRegistrations => Set<OlympiadRegistration>();
    public DbSet<OlympiadReminder> OlympiadReminders => Set<OlympiadReminder>();
    public DbSet<OlympiadBroadcast> OlympiadBroadcasts => Set<OlympiadBroadcast>();
    public DbSet<OlympiadDelivery> OlympiadDeliveries => Set<OlympiadDelivery>();
    public DbSet<OlympiadTemplate> OlympiadTemplates => Set<OlympiadTemplate>();
    public DbSet<OlympiadMediaCache> OlympiadMediaCache => Set<OlympiadMediaCache>();

    /// <inheritdoc />
    public Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default) =>
        Database.BeginTransactionAsync(cancellationToken);

    // ---------------------------------------------------------------------
    //  Password change ⇒ AI (MCP) connections end (docs/modules/mcp-readonly.md, review M4).
    //  Done HERE, not in each controller: every path that sets a password (account page,
    //  staff/teacher reset, restore, Telegram link, future ones) goes through SaveChanges.
    // ---------------------------------------------------------------------

    /// <summary><c>mcp_grants.revoked_by</c> value for grants ended by a password change.</summary>
    public const string McpRevokedByPasswordChange = "system:password-change";

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        foreach (var g in PendingMcpRevocations(ids => McpGrants.Where(g => ids.Contains(g.UserId) && g.RevokedAt == null).ToList()))
            Revoke(g);
        BlockStamping.ApplyAsync(this, CancellationToken.None).GetAwaiter().GetResult();
        AttendanceAudit.ApplyAsync(this, CancellationToken.None).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var ids = PasswordChangedUserIds();
        if (ids.Count > 0)
            foreach (var g in await McpGrants.Where(g => ids.Contains(g.UserId) && g.RevokedAt == null).ToListAsync(cancellationToken))
                Revoke(g);
        // Blok darsi qatorlari blok guruhi va manba sinfini oladi (BlockStamping.cs izohi).
        await BlockStamping.ApplyAsync(this, cancellationToken);
        // Davomat belgisi o'zgarishi — audit jurnaliga (AttendanceAudit.cs izohi).
        await AttendanceAudit.ApplyAsync(this, cancellationToken);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private List<string> PasswordChangedUserIds() =>
        ChangeTracker.Entries<AppUser>()
            .Where(e => e.State == EntityState.Modified && e.Property(u => u.PasswordHash).IsModified)
            .Select(e => e.Entity.Id)
            .ToList();

    private IEnumerable<McpGrant> PendingMcpRevocations(Func<List<string>, List<McpGrant>> load)
    {
        var ids = PasswordChangedUserIds();
        return ids.Count == 0 ? [] : load(ids);
    }

    private static void Revoke(McpGrant g)
    {
        g.RevokedAt = DateTimeOffset.UtcNow;
        g.RevokedBy = McpRevokedByPasswordChange;
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Login (Email) unikal — DB darajasidagi unique indeks TOCTOU poyga holatida ham dublikatni
        // bloklaydi (parallel ro'yxatdan o'tish login'ni buzmasin).
        b.Entity<AppUser>().HasIndex(u => u.Email).IsUnique();

        // Staff access roles: name is unique; a role with members cannot be deleted
        // (the controller refuses first, RESTRICT is the last line).
        b.Entity<AccessRole>().HasIndex(r => r.Name).IsUnique();
        b.Entity<AppUser>().HasOne<AccessRole>().WithMany()
            .HasForeignKey(u => u.AccessRoleId).OnDelete(DeleteBehavior.Restrict);

        // Eski (Faza 0) pul maydonlari uchun aniqlik. Yangi moliya jadvallari
        // numeric(14,2) da — BillingModel.cs ga qarang.
        b.Entity<SchoolClass>().Property(c => c.MonthlyFee).HasPrecision(18, 2);
        b.Entity<Teacher>().Property(t => t.Salary).HasPrecision(18, 2);

        // ScheduleTemplate -> Lessons (egasiz/owned emas, oddiy bog'liqlik)
        b.Entity<ScheduleTemplate>()
            .HasMany(t => t.Lessons)
            .WithOne()
            .HasForeignKey(l => l.TemplateId)
            .OnDelete(DeleteBehavior.Cascade);

        // Tez-tez ishlatiladigan filtrlar uchun indekslar
        b.Entity<JournalEntry>().HasIndex(e => new { e.ClassId, e.SubjectId, e.Quarter });
        b.Entity<QuarterGrade>().HasIndex(g => new { g.ClassId, g.SubjectId, g.Quarter, g.StudentId }).IsUnique();
        b.Entity<LessonNote>().HasIndex(e => new { e.ClassId, e.SubjectId, e.Quarter });
        b.Entity<WeekAssignment>().HasIndex(e => new { e.ClassId, e.Quarter });
        b.Entity<Dish>().HasIndex(d => d.Date);
        b.Entity<ScheduleTemplate>().HasIndex(t => t.ClassId);
        b.Entity<AuditLog>().HasIndex(a => new { a.EntityType, a.EntityId });
        b.Entity<AuditLog>().HasIndex(a => a.Timestamp);
        b.Entity<AuditLog>().HasIndex(a => a.StudentId);
        b.Entity<AuditLog>().HasIndex(a => a.TeacherId);

        // Turniket hodisalari — (qurilma ID, hodisa vaqti).
        //
        // NEGA KERAK. Uchala turniket hisoboti ham (`TurnstileAnalyticsQueries`)
        // `event_at` oralig'i bo'yicha filtrlaydi, `TurnstileService.IngestAsync`
        // esa dublikatni aniqlash uchun butun jadvaldan `device_user_id|event_at`
        // juftliklarini o'qiydi. Indekssiz ikkalasi ham TO'LIQ SKAN edi, shuning
        // uchun hisobotlardagi oraliq `MaxRangeDays = 92` kun bilan cheklab
        // qo'yilgan. Ustun tartibi ataylab shunday: (1) dedup so'rovi aynan shu
        // ikki ustunni o'qiydi va endi u index-only scan bo'ladi, (2) bitta
        // xodim/o'quvchining o'tish tarixi — `device_user_id` bo'yicha aniq
        // qidiruv.
        //
        // `event_at` — `text` (ISO "yyyy-MM-ddTHH:mm:ss"), ya'ni leksikografik
        // tartib xronologik tartib bilan mos tushadi va oraliq so'rovi btree'da
        // to'g'ri ishlaydi.
        b.Entity<TurnstileEvent>().HasIndex(e => new { e.DeviceUserId, e.EventAt });

        // Xabarlar (chat/e'lon/telegram)
        b.Entity<ChatMessage>().HasIndex(m => new { m.ClassName, m.CreatedAt });
        b.Entity<Broadcast>().HasIndex(x => new { x.ClassName, x.CreatedAt });
        b.Entity<TelegramRegistration>().HasIndex(r => new { r.StudentId, r.ChatId }).IsUnique();
        b.Entity<TelegramRegistration>().HasIndex(r => r.ChatId);

        // Qo'shimcha topshiriqlar
        b.Entity<Assignment>().HasIndex(a => new { a.ClassId, a.SubjectId, a.Quarter });
        b.Entity<Assignment>().HasIndex(a => a.CreatedByUserId);
        b.Entity<Assignment>()
            .HasMany(a => a.Materials).WithOne().HasForeignKey(m => m.AssignmentId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<Assignment>()
            .HasMany(a => a.Questions).WithOne().HasForeignKey(q => q.AssignmentId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<AssignmentSubmission>().HasIndex(x => new { x.AssignmentId, x.StudentId }).IsUnique();
        b.Entity<AssignmentSubmission>().HasIndex(x => x.StudentId);

        // Davomat belgisi — bir sinfning bir DARSI uchun bitta qator (izoh:
        // `DailyAttendance.cs`). Unikal indeks qayta saqlashda yangi qator
        // qo'shilib ketishiga yo'l qo'ymaydi; ro'yxat sana bo'yicha o'qiladi,
        // shuning uchun kalit (date, class_id, ...) tartibida.
        b.Entity<DailyAttendanceMark>()
            .HasIndex(m => new { m.Date, m.ClassId, m.SubjectId, m.Period }).IsUnique();

        // Foydalanuvchi sozlamalari va qurilma tokenlari
        b.Entity<UserSettings>().HasKey(s => s.UserId);

        // Shartnomalar
        b.Entity<ContractTemplate>().HasIndex(t => t.Target);
        b.Entity<Contract>().HasIndex(c => new { c.Target, c.RecipientKey });

        // Boshqaruv: filiallar va taklif/shikoyatlar
        b.Entity<Feedback>().HasIndex(f => new { f.Status, f.CreatedAt });

        // LMS (Ta'lim)
        b.Entity<LmsSubject>().HasIndex(s => s.ClassId);
        b.Entity<LmsSubject>()
            .HasMany(s => s.Modules).WithOne(m => m.Subject)
            .HasForeignKey(m => m.SubjectId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<LmsModule>()
            .HasMany(m => m.Topics).WithOne(t => t.Module)
            .HasForeignKey(t => t.ModuleId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<LmsTopic>()
            .HasMany(t => t.Materials).WithOne(m => m.Topic)
            .HasForeignKey(m => m.TopicId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<LmsTopic>()
            .HasMany(t => t.Progresses).WithOne(p => p.Topic)
            .HasForeignKey(p => p.TopicId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<LmsProgress>()
            .HasIndex(p => new { p.StudentId, p.TopicId }).IsUnique();
        b.Entity<LmsProgress>()
            .HasIndex(p => p.StudentId);
        b.Entity<LmsModule>()
            .HasIndex(m => new { m.SubjectId, m.Order });
        b.Entity<LmsTopic>()
            .HasIndex(t => new { t.ModuleId, t.Order });

        // ----- Moliya (billing) — SPEC §3.7, §4 -----
        // Aniqlik, unikal indekslar, FK'lar va check constraint'lar alohida faylda
        // (BillingModel.cs): Faza 1.C da beshta agent moliya kodini parallel yozadi,
        // shu fayl ularning umumiy konflikt maydoniga aylanmasin.
        BillingModel.Apply(b);

        // ----- Tungi tekshiruv (SPEC §4.6) va audit_log ning jsonb ustunlari -----
        // Yana bitta alohida fayl, yuqoridagi bilan bir xil sabab: P1-14 moliya
        // kodini boshqa agentlar bilan parallel yozadi.
        AnomalyModel.Apply(b);

        // ----- Vasiylar (SPEC §3.2) va Telegram Mini App (SPEC §6 Faza 3) -----
        // Uchinchi alohida fayl, yuqoridagilar bilan bir xil sabab.
        GuardianModel.Apply(b);

        // ----- Ikkinchi to'lqin (docs/modules/existing-module-gaps.md) -----
        // Qarzdorlar ish oqimi (§3.5), sertifikatlar (§2.3), arxivlash sabablari
        // (§2.2), `discipline_reasons` ning yangi ustunlari (§6.3) va
        // `school_meta` ning to'rtta bayrog'i (§5.5). To'rtinchi alohida fayl.
        ParityModel.Apply(b);

        // ----- O'quv guruhlari va sinf a'zoligi (students-parity.md §3.1) -----
        // Beshinchi alohida fayl. `owner_kind` (beshta dars jadvali),
        // `subjects.is_groupable` va `school_meta.group_lessons_enabled` ham shu yerda.
        StudyGroupModel.Apply(b);

        // ----- Sinf rahbarlari, ko'p-ko'pga (2026-10-09) -----
        HomeroomModel.Apply(b);

        // ----- Kelmaganlik haqida ota-onaga xabar (2026-10-11) -----
        AbsenceNoticeModel.Apply(b);

        // ----- Qo'shimcha qo'ng'iroq jadvallari (2026-10-11) -----
        BellScheduleModel.Apply(b);

        // ----- O'quvchi kartochkasi: status, izoh, shartnoma, xonalar (§3.2) -----
        StudentsParityModel.Apply(b);

        // ----- O'quv bo'limi pariteti, P2 (§3.3) -----
        // Yettinchi alohida fayl. Sinf sig'imi, fan rangi/faolligi, mo'ljaldagi
        // sinf, sertifikat fanlari, joylashuvlar, jadval sozlamalari, shartnoma
        // raqamlash rejimi, topshiriq egasi va `rooms.is_active`.
        StudentsParityP2Model.Apply(b);

        // ----- Kassa stoli: A to'plami (finance-parity.md §3.1) -----
        // Oltinchi alohida fayl. `expenses.cash_shift_id` (A1) ham shu yerda —
        // o'zgarish qaysi hujjatdan kelgan bo'lsa, o'sha faylda turadi.
        FinanceParityModel.Apply(b);

        // ----- Bonus / jarima: Batch B (finance-parity.md §3.2, F11.01/F11.02) -----
        // Sakkizinchi alohida fayl — HR-01/02/03 (to'liq `hr_employees` va
        // qolgan 22 jadval) hali qurilmagan, shuning uchun bu yerda faqat
        // Bonus/Jarima registri va sabab katalogi (PayrollAdjustmentsModel.cs
        // boshidagi izoh).
        PayrollAdjustmentsModel.Apply(b);

        // ----- Kassalar (cash boxes): "smena" o'rnini bosadi (2026-09) -----
        // Ettinchi alohida fayl. `payments`/`expenses`/`student_refunds` ning
        // yangi `cash_box_id` ustuni ham shu yerda (o'zgarish qaysi
        // migratsiyadan kelgan bo'lsa, o'sha faylda turadi — yuqoridagi
        // FinanceParityModel izohidagi qoida).
        CashBoxModel.Apply(b);

        // ----- Rejalashtirilgan chiqim shabloni (finance-parity.md §2.6, F6.01) -----
        // To'qqizinchi alohida fayl, yuqoridagilar bilan bir xil sabab.
        ExpenseTemplateModel.Apply(b);

        // ----- Tranzaksiya turi katalogi (Kirim/Chiqim) -----
        // O'ninchi alohida fayl. `cash_box_transactions.transaction_type_id`
        // ham shu yerda (o'zgarish qaysi migratsiyadan kelgan bo'lsa, o'sha
        // faylda turadi — yuqoridagi FinanceParityModel izohidagi qoida).
        TransactionTypeModel.Apply(b);

        // ----- Savdo va marketing (sales-marketing.md §4) -----
        // O'n birinchi alohida fayl. `leads` ning uchta yangi ustuni
        // (`source`, `survey_id`, `created_at`) ham shu yerda — o'zgarish
        // qaysi migratsiyadan kelgan bo'lsa, o'sha faylda turadi (yuqoridagi
        // FinanceParityModel izohidagi qoida).
        SalesMarketingModel.Apply(b);
        LeadEnrolModel.Apply(b);
        NextYearIntakeModel.Apply(b);
        NotificationStateModel.Apply(b);
        BoardingAttendanceModel.Apply(b);
        AutoMessagesModel.Apply(b);
        LeaderboardModel.Apply(b);
        InterimTestModel.Apply(b);
        TeacherAllowancesModel.Apply(b);
        TeacherObservationsModel.Apply(b);
        ExamAwardsModel.Apply(b);
        // Ish reja, ichki monitoring, yo'nalish blok fanlari (curriculum-monitoring.md, 2026-11-06).
        CurriculumMonitoringModel.Apply(b);
        AttendanceRedListModel.Apply(b);
        // Audit screen indexes + student_events (audit-log.md, student-flow.md, 2026-10-15).
        AuditAndStudentFlowModel.Apply(b);
        // Mini-magazin: shop_products, shop_sale_lines (shop.md, 2026-10-15).
        ShopModel.Apply(b);

        // ----- Admission, block test, seasonal assessment (admission-and-testing.md §5) -----
        // Twelve tables plus `leads.admission_status` and one `school_meta` flag,
        // all in ExamModel.cs (the rule above: a change lives in the file of the
        // migration that introduced it).
        ExamModel.Apply(b);

        // ----- Staff salary (employees-unified.md): users salary columns + expenses.employee_user_id -----
        StaffSalaryModel.Apply(b);

        // ----- Read-only MCP server: OAuth clients, grants, codes, tokens, audit -----
        McpModel.Apply(b);

        // ----- Dars tahlili: sections, criteria, observations, details (lesson-analysis.md §3) -----
        LessonAnalysisModel.Apply(b);

        // ----- HR topshiriqlari: positions, employees, templates, tasks, proofs, jobs (hr-tasks.md §4) -----
        HrTasksModel.Apply(b);
        HrAiModel.Apply(b);

        // Taklif va shikoyatlar: bo'limlar, mas'ullar, tarix (client, 2026-10-07).
        FeedbackModel.Apply(b);

        // O'rindosh ustoz — one lesson on one date taught by another teacher (2026-10-07).
        LessonSubstitutionModel.Apply(b);

        // So'rovnomalar va NPS, KPI weights (2026-10-07).
        PollModel.Apply(b);

        // Ishga qabul va adaptatsiya (2026-10-07).
        RecruitmentModel.Apply(b);

        // Bilimlar bazasi — shaxsiy eslatmalar (2026-11-03, docs/modules/wiki.md).
        WikiModel.Apply(b);

        // Olimpiada (2026-11-16, docs/modules/olympiad.md).
        OlympiadModel.Apply(b);

        // Bloklar — birlashgan va daraja guruhlari (2026-11-18, docs/modules/blocks.md).
        BlockModel.Apply(b);

        // Yuklama, ustoz bandligi va dars xonasi (2026-11-21).
        TeachingLoadModel.Apply(b);

        // ----- PostgreSQL: vaqt turi -----
        // Tizim sanalarni Toshkent "devor soati" sifatida saqlaydi (AppClock.Now — Kind=Unspecified),
        // UTC sifatida emas. Npgsql sukut bo'yicha DateTime'ni `timestamptz` ga moslaydi va
        // Kind=Unspecified qiymatni yozishdan bosh tortadi. Shuning uchun BARCHA DateTime ustunlarini
        // `timestamp without time zone` ga o'tkazamiz — bu mavjud semantikaga aynan mos keladi.
        //
        // MOLIYA ISTISNOSI: yangi billing entity'lari `DateTimeOffset` ishlatadi (SPEC §7 —
        // `timestamptz`). Quyidagi tsikl faqat `DateTime` ni qidiradi, shuning uchun ularga
        // TEGMAYDI. Moliyada mintaqasiz vaqt yaramaydi: smena chegarasi va `received_at`
        // ofsetsiz bo'lsa Z-hisobotni qayta hisoblab bo'lmaydi.
        foreach (var entityType in b.Model.GetEntityTypes())
            foreach (var property in entityType.GetProperties())
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                    property.SetColumnType("timestamp without time zone");
    }
}
