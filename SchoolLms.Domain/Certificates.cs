namespace SchoolLms.Domain;

// ===========================================================================
//  Sertifikatlar — docs/modules/existing-module-gaps.md §2.3.
// ===========================================================================
//
//  NEGA KERAK BO'LDI
//  -----------------
//  Tashqi imtihon topshiradigan maktabda (IELTS, SAT, olimpiada) bolaning
//  sertifikatlari hozir hech qayerda saqlanmaydi. §2.3 buni "genuinely
//  missing" deb belgilaydi va ikkita kichik jadval taklif qiladi.
//
//  IKKI JADVAL, BIRI MA'LUMOTNOMA
//  ------------------------------
//  `certificate_types` — sertifikat TURI (admin Sozlamalardan boshqaradi).
//  `certificates`      — bitta hujjat: kimga, qaysi turda, qachon berilgan.
//
//  `is_scored` — ENG MUHIM USTUN (§2.3 dagi `certificate.is_sat_hint` shundan
//  ochiladi). Turni "standart test" deb belgilash mumkin, ya'ni unda BALL
//  bo'ladi. Shu bitta bayroq tufayli "Natijalar" tab'i (o'quvchi × ball)
//  keyinchalik EKRAN bo'ladi, migratsiya emas — mijoz savoli Q7 ning javobi
//  aynan shu: "register first, scores second".
//
//  TIPLAR: yangi jadval → haqiqiy tiplar (Billing.cs qoidasi): id `uuid`,
//  sana `date`, vaqt belgisi `timestamptz`, ball `numeric(6,2)`. O'quvchi,
//  fan, o'qituvchi va foydalanuvchiga havolalar `text` — ota-jadvallarning
//  PK turi shu.
//
//  FAYL: mavjud `UploadsController` + `UploadGuard` orqali yuklanadi, bu yerda
//  faqat manzil (`/uploads/...`) saqlanadi — `Student.BirthCertificateUrl`
//  bilan bir xil yondashuv.
// ===========================================================================

/// <summary>
/// Sertifikat turi — "IELTS", "Matematika olimpiadasi", "Ichki imtihon" (§2.3).
/// </summary>
public class CertificateType
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Ko'rsatiladigan nom. Unikal.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// true = standart test, ya'ni sertifikatda BALL bo'ladi (IELTS 7.5, SAT 1340).
    /// false = shunchaki hujjat (ishtirok, g'olib, malaka).
    /// "Natijalar" tab'i faqat shunday turlarni ko'rsatadi.
    /// </summary>
    public bool IsScored { get; set; }

    /// <summary>
    /// true = the result is a LEVEL, not (only) a number — CEFR "B2", Cambridge "A*", "Merit"
    /// (client, 2026-10-07: "sertifikat faqat raqamli emas harfli holatda"). Can go with
    /// <see cref="IsScored"/> (a test with both a band and a level).
    /// </summary>
    public bool UsesLevel { get; set; }

    /// <summary>
    /// The allowed levels, lowest first, comma-separated ("A1,A2,B1,B2,C1,C2"). The order ranks
    /// them in "Natijalar". Null — any short text is accepted and nothing is ranked.
    /// </summary>
    public string? LevelOptions { get; set; }

    /// <summary>
    /// Block-test credit (client, 2026-10-31): a pupil holding this certificate in a subject is
    /// exempt from that subject's block and gets a share of its ceiling. "key=percent" pairs,
    /// semicolon-separated: a level for a level type ("A+=100;A=93.3"), a minimum score for a
    /// scored type ("7=100;6.5=90" — the highest threshold reached wins). Null — no credit.
    /// </summary>
    public string? ExamCredits { get; set; }

    /// <summary>
    /// An olympiad type (2026-12-10): its certificates carry a place and a stage or the olympiad's name, and
    /// the parents' message is the olympiad one (<see cref="AutoMessageKind.OlympiadStage"/> /
    /// <see cref="AutoMessageKind.OlympiadOther"/>) instead of <see cref="AutoMessageKind.Certificate"/>.
    /// </summary>
    public bool IsOlympiad { get; set; }

    /// <summary>false = yangi sertifikatda tanlanmaydi; eski hujjatlar joyida qoladi.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// O'quvchiga berilgan bitta sertifikat (§2.3).
///
/// <para>
/// <b><see cref="Score"/> — faqat <see cref="CertificateType.IsScored"/> turlarda.</b>
/// Bazada bu bog'liqlik TEKSHIRILMAYDI (u ikkita jadvalga tegishli bo'lgani
/// uchun CHECK bilan ifodalanmaydi); baza faqat "ball manfiy emas" ni
/// kafolatlaydi, qolganini ilova qatlami tekshiradi.
/// </para>
/// </summary>
public class Certificate
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Kimga berilgan (students.id — `text`).</summary>
    public string StudentId { get; set; } = string.Empty;

    public Guid TypeId { get; set; }

    /// <summary>Qaysi fan bo'yicha (subjects.id). null = fanga bog'liq emas.</summary>
    public string? SubjectId { get; set; }

    /// <summary>Tayyorlagan/imzolagan o'qituvchi (teachers.id). null = ko'rsatilmagan.</summary>
    public string? TeacherId { get; set; }

    /// <summary>Hujjat raqami (blank raqami, sertifikat kodi).</summary>
    public string? Number { get; set; }

    /// <summary>Ball — standart testlarda (IELTS 7.5). Manfiy bo'la olmaydi.</summary>
    public decimal? Score { get; set; }

    /// <summary>Level result ("B2", "A*") — only on a type with <see cref="CertificateType.UsesLevel"/>.</summary>
    public string? Level { get; set; }

    /// <summary>Berilgan sana — MAJBURIY (ro'yxat shu bo'yicha saralanadi).</summary>
    public DateOnly IssuedOn { get; set; }

    /// <summary>
    /// Amal qilish muddati. null = muddatsiz. IELTS ikki yil amal qiladi —
    /// "muddati tugayapti" filtri shu ustundan ishlaydi.
    /// </summary>
    public DateOnly? ExpiresOn { get; set; }

    /// <summary>Skanerlangan hujjat (`/uploads/...`), UploadsController orqali.</summary>
    public string? FileUrl { get; set; }

    public string? Comment { get; set; }

    /// <summary>Kim kiritgan (users.id) — JWT'dan (SPEC §4.4).</summary>
    public string CreatedBy { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    // --- Olympiad results and the parents' message (client, 2026-12-10) ---

    /// <summary>
    /// Olympiad type only: <see cref="OlympiadStages"/> — tuman | shahar | viloyat | respublika. Null — a
    /// named olympiad (<see cref="OlympiadName"/>), whose message has no stage.
    /// </summary>
    public string? OlympiadStage { get; set; }

    /// <summary>Olympiad type only: the place won (1, 2, 3 …).</summary>
    public int? Place { get; set; }

    /// <summary>Olympiad type only, without a stage: «Yosh fiziklar». Null — the type's name.</summary>
    public string? OlympiadName { get; set; }

    /// <summary>When the parents were last sent the message about it (null — never).</summary>
    public DateTimeOffset? ParentsNotifiedAt { get; set; }
}

/// <summary>Olympiad stages (<see cref="Certificate.OlympiadStage"/>) and how the message names them.</summary>
public static class OlympiadStages
{
    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>
    {
        ["tuman"] = "Tuman",
        ["shahar"] = "Shahar",
        ["viloyat"] = "Viloyat",
        ["respublika"] = "Respublika",
    };
}
