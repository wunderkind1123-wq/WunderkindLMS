namespace SchoolLms.Domain;

// ===========================================================================
//  RAHBARIYAT KUZATUVI — o'qituvchi haqida rahbariyat yozuvlari (mijoz, 2026-12-24)
//  docs/modules/teacher-observations.md
// ===========================================================================
//
//  Mijoz: "kamera kuzatuv natijalarini o'qituvchi profiliga yozib borish, lekin o'qituvchida
//  ko'rinmasin — faqat rahbariyat uchun". Rahbariyat kamerani O'Z qurilmasida (telefon, kompyuter,
//  televizor) ko'radi; LMS faqat natijani yozadigan joy — kamera moduliga bog'lanmaydi.
//
//  MAXFIYLIK — asosiy qoida: o'qituvchiga HECH QAYERDA ko'rinmaydi (o'qituvchi kabineti, Mini App,
//  o'qituvchi API'lari, hisobotlar, umumiy qidiruv, AI ulanish). Faqat admin, superadmin va
//  `teacherObservations` kalitli xodim. O'qituvchi hisobiga bog'langan xodim o'zi haqidagi
//  yozuvlarni ko'rmaydi. Hozircha faqat QAYD: maosh, jarima, reytingga ulanmagan.
// ===========================================================================

/// <summary>Who may read and write management observations about teachers.</summary>
public static class TeacherObservationAccess
{
    /// <summary>
    /// Admin-panel permission key (Boshqaruv → Rahbariyat kuzatuvi). Full — read and write;
    /// <c>teacherObservations:view</c> — read only. Admin/superadmin always pass. Never a
    /// teacher role key (<see cref="TeacherPermissions"/>), so a teacher account cannot carry it.
    /// </summary>
    public const string PermissionKey = "teacherObservations";
}

/// <summary>One observation a manager recorded about a teacher.</summary>
public class TeacherObservation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string TeacherId { get; set; } = string.Empty;

    /// <summary>The day it was seen (school-local).</summary>
    public DateOnly ObservedOn { get; set; }

    /// <summary>"HH:mm" — when it was seen; null — not given.</summary>
    public string? ObservedTime { get; set; }

    /// <summary><see cref="TeacherObservationCategories"/> key.</summary>
    public string Category { get; set; } = TeacherObservationCategories.Other;

    /// <summary>Room, corridor or camera name as the manager wrote it ("3-qavat, 12-xona").</summary>
    public string? Place { get; set; }

    public string? Note { get; set; }

    /// <summary>
    /// Photo under <c>uploads/private/observations/</c> — never served statically; read back only
    /// through the gated admin endpoint.
    /// </summary>
    public string? PhotoPath { get; set; }

    /// <summary>Author's user id.</summary>
    public string CreatedBy { get; set; } = string.Empty;

    /// <summary>Author's name at the time of writing (a deleted account keeps its rows readable).</summary>
    public string CreatedByName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Kind of an observation — shown as a colour and counted apart in the summary.</summary>
public static class TeacherObservationKinds
{
    public const string Negative = "negative";
    public const string Positive = "positive";
    public const string Neutral = "neutral";
}

/// <summary>One category of the fixed catalog.</summary>
public sealed record TeacherObservationCategory(string Key, string Label, string Kind);

/// <summary>
/// The starting catalog (mijoz: "o'zing tayyorla", 2026-12-24). Fixed in code for now; a key is
/// stored on the row, so a label can be reworded later without touching the data. Do not
/// remove or rename a KEY — old rows keep it.
/// </summary>
public static class TeacherObservationCategories
{
    public const string Other = "other";

    public static readonly IReadOnlyList<TeacherObservationCategory> All =
    [
        new("late", "Darsga kech kirdi", TeacherObservationKinds.Negative),
        new("early_leave", "Darsdan erta chiqdi", TeacherObservationKinds.Negative),
        new("left_class", "Dars vaqtida sinfni tashlab chiqdi", TeacherObservationKinds.Negative),
        new("phone", "Dars vaqtida telefon bilan band", TeacherObservationKinds.Negative),
        new("off_task", "Darsdan boshqa ish bilan band", TeacherObservationKinds.Negative),
        new("no_order", "Sinfda tartib yo'q", TeacherObservationKinds.Negative),
        new("rude", "O'quvchilarga qo'pol muomala", TeacherObservationKinds.Negative),
        new("dress_code", "Kiyinish qoidasi buzildi", TeacherObservationKinds.Negative),
        new("duty", "Navbatchilikda joyida yo'q", TeacherObservationKinds.Negative),
        new("good_lesson", "Faol, qiziqarli dars", TeacherObservationKinds.Positive),
        new("good_order", "Sinfda namunali tartib", TeacherObservationKinds.Positive),
        new("care", "O'quvchilarga alohida e'tibor", TeacherObservationKinds.Positive),
        new(Other, "Boshqa", TeacherObservationKinds.Neutral),
    ];

    private static readonly Dictionary<string, TeacherObservationCategory> ByKey =
        All.ToDictionary(c => c.Key, StringComparer.Ordinal);

    public static TeacherObservationCategory? Find(string? key) =>
        key is not null && ByKey.TryGetValue(key, out var c) ? c : null;

    /// <summary>Label of a stored key; an unknown key is shown as it is.</summary>
    public static string LabelOf(string key) => Find(key)?.Label ?? key;

    /// <summary>Kind of a stored key; an unknown key is neutral.</summary>
    public static string KindOf(string key) => Find(key)?.Kind ?? TeacherObservationKinds.Neutral;

    /// <summary>Keys of one kind — for filtering in SQL.</summary>
    public static string[] KeysOfKind(string kind) => [.. All.Where(c => c.Kind == kind).Select(c => c.Key)];
}
