namespace SchoolLms.Application.Dtos;

// ===========================================================================
//  Sertifikatlar registri — docs/modules/existing-module-gaps.md §2.3.
// ===========================================================================
//
//  Alohida faylda (Dtos.cs ni shishirmaslik uchun). JSON standart sozlama bilan
//  camelCase'ga aylanadi; frontend tiplari `src/api/services/certificates.ts`
//  da AYNAN shu tartibda ko'chirilgan.
//
//  SANALAR — MATN ("yyyy-MM-dd"), `DateOnly` emas. Sabab: butun loyihada
//  sana simi shunday (Student.BirthDate, AttendanceDisciplineReport, ...) va
//  <input type="date"> ham aynan shu formatni beradi/kutadi. Bazada esa
//  ustun haqiqiy `date` — matn faqat SIM ustida.
// ===========================================================================

/// <summary>
/// Sertifikat turi — ro'yxat qatori.
/// </summary>
/// <param name="IsScored">Standart test (IELTS/SAT) — sertifikatda BALL bo'ladi.</param>
/// <param name="IsActive">false = yangi sertifikatda tanlanmaydi (eskilar joyida qoladi).</param>
/// <param name="CertificateCount">Shu turda nechta hujjat bor. SERVERDA sanaladi —
/// "o'chirib bo'lmaydi" tugmasini brauzer o'zi o'ylab topmasin.</param>
public record CertificateTypeDto(
    Guid Id, string Name, bool IsScored, bool IsActive, int CertificateCount,
    bool UsesLevel = false, IReadOnlyList<string>? LevelOptions = null, string? ExamCredits = null,
    bool IsOlympiad = false);

/// <summary>Tur formasi.</summary>
public record CertificateTypePayload(
    string Name, bool IsScored, bool IsActive, bool UsesLevel = false, string? LevelOptions = null,
    string? ExamCredits = null, bool IsOlympiad = false);

/// <summary>
/// Bitta sertifikat — ro'yxat va kartochka uchun.
///
/// <para>
/// O'quvchi/fan/o'qituvchi NOMI ham qo'shiladi: ro'yxat bitta so'rovda to'liq
/// ko'rinishi kerak, brauzer keyin yana uchta lug'at yuklab o'tirmasin.
/// </para>
/// </summary>
/// <param name="TypeIsScored">Turning bayrog'i — forma "Ball" maydonini shu bo'yicha ochadi.</param>
/// <param name="IsExpired">Muddati bugunga nisbatan o'tganmi. SERVERDA hisoblanadi
/// (maktab vaqti bilan, AppClock) — brauzerning soati boshqa mintaqada bo'lishi mumkin.</param>
/// <param name="SubjectId">ASOSIY (birinchi tanlangan) fan — eski, bitta-fanli ekranlar
/// va eksport ustuni shu maydonni o'qiydi. <c>certificates.subject_id</c> bilan bir xil.</param>
/// <param name="SubjectIds">Z-3 — hujjatning HAMMA fani, <c>certificate_subjects</c>
/// dan. <see cref="SubjectId"/> shu ro'yxatning birinchi elementi (bo'sh bo'lmasa).</param>
public record CertificateDto(
    Guid Id,
    string StudentId, string StudentName, string ClassName,
    Guid TypeId, string TypeName, bool TypeIsScored,
    string? SubjectId, string? SubjectName,
    string? TeacherId, string? TeacherName,
    string? Number, decimal? Score,
    string IssuedOn, string? ExpiresOn, bool IsExpired,
    string? FileUrl, string? Comment,
    List<string> SubjectIds, List<string> SubjectNames,
    string? Level = null, bool TypeUsesLevel = false,
    decimal? BlockPoints = null, string? BlockRole = null, decimal? BlockMandatoryPoints = null,
    bool TypeIsOlympiad = false, string? OlympiadStage = null, int? Place = null, string? OlympiadName = null,
    string? ParentsNotifiedAt = null);

/// <summary>
/// Sertifikat formasi. <see cref="Score"/> FAQAT turi <c>IsScored</c> bo'lganda
/// qabul qilinadi — bazada bu bog'liqlik tekshirilmaydi (ikki jadvalga tegishli),
/// uni <c>CertificateService</c> tekshiradi va o'qiladigan xato qaytaradi.
///
/// <para>
/// <b><see cref="SubjectIds"/> — Z-3</b> (bir nechta fan). <see cref="SubjectId"/>
/// (birlik) ESKI YO'L sifatida joyida qoladi: <c>SubjectIds</c> berilmasa/bo'sh
/// bo'lsa, xizmat qatlami shu bitta maydonni bitta fan sifatida oladi. Ikkalasi
/// birga kelsa — <c>SubjectIds</c> g'olib chiqadi.
/// </para>
/// </summary>
public record CertificatePayload(
    string StudentId, Guid TypeId, string? SubjectId, string? TeacherId,
    string? Number, decimal? Score, string IssuedOn, string? ExpiresOn,
    string? FileUrl, string? Comment,
    IReadOnlyList<string>? SubjectIds = null,
    string? Level = null,
    string? OlympiadStage = null, int? Place = null, string? OlympiadName = null,
    bool NotifyParents = false);

/// <summary>What the parents' message did.</summary>
public record CertificateNotifyDto(int Sent, int Failed, int NoTelegram, string? Error);

/// <summary>
/// "Natijalar" tab'ining bitta qatori — bitta o'quvchi, bitta ballik tur.
/// </summary>
/// <param name="BestScore">Eng yuqori ball (IELTS'ni ikki marta topshirgan bola bor).</param>
/// <param name="LatestScore">Eng oxirgi berilgan sertifikatdagi ball.</param>
/// <param name="LatestIssuedOn">O'sha oxirgi sertifikat sanasi.</param>
/// <param name="Count">Shu turdagi hujjatlar soni.</param>
public record CertificateResultRowDto(
    string StudentId, string StudentName, string ClassName,
    decimal? BestScore, decimal? LatestScore, string LatestIssuedOn, int Count,
    string? BestLevel = null, string? LatestLevel = null);

/// <summary>How many students hold each level (best per student) — a level type's "average".</summary>
public record CertificateLevelCountDto(string Level, int Students);

/// <summary>
/// "Natijalar" tab'i — bitta ballik tur bo'yicha o'quvchilar jadvali (§2.3).
/// <c>is_scored</c> ustuni AYNAN shuning uchun bor.
///
/// <para>
/// Yig'ma raqamlar (o'rtacha/eng yuqori/eng past) SERVERDA hisoblanadi: sahifalash
/// qo'shilganda brauzerdagi hisob yolg'on gapira boshlardi.
/// </para>
/// </summary>
public record CertificateResultsDto(
    Guid TypeId, string TypeName, int StudentCount, int CertificateCount,
    decimal? AverageScore, decimal? MaxScore, decimal? MinScore,
    List<CertificateResultRowDto> Rows,
    bool IsScored = true, bool UsesLevel = false, List<CertificateLevelCountDto>? Levels = null);

/// <summary>
/// A certificate as the student and the parent see it in the cabinet (client, 2026-10-07:
/// "o'quvchilarni hozircha necha balli borligi shaxsiy kabinetda ko'rinib turishi").
/// </summary>
public record PortalCertificateDto(
    Guid Id, string TypeName, List<string> SubjectNames, decimal? Score, string? Level,
    string IssuedOn, string? ExpiresOn, bool IsExpired, string? FileUrl);

/// <summary>
/// Certificate rating row (2026-11-06, curriculum-monitoring.md §3): count and total block-test
/// equivalent. <see cref="TotalPoints"/> null — the pupil has no track, so no 1st/2nd subject.
/// </summary>
public record CertificateRatingRowDto(
    string StudentId, string StudentName, string ClassName, string? TrackName,
    int CertificateCount, decimal? TotalPoints, List<CertificateRatingItemDto> Items);

/// <param name="Role"><c>first</c> (93) | <c>second</c> (63) | <c>mandatory</c> (11) | null.</param>
/// <param name="Counted">The best certificate of its subject — the one in the total.</param>
/// <param name="MandatoryPoints">11 when a 1st/2nd-subject certificate also covers the mandatory block (in <paramref name="Points"/>).</param>
public record CertificateRatingItemDto(
    Guid Id, string Label, string? SubjectName, decimal? Points, string? Role, bool Counted, bool IsExpired,
    decimal? MandatoryPoints = null);

/// <summary>A track group with its block 1st / 2nd subjects.</summary>
public record TrackBlockSubjectsDto(Guid Id, string Name, string? Subject1Id, string? Subject2Id, int MemberCount);

public record TrackBlockSubjectsPayload(string? Subject1Id, string? Subject2Id);
