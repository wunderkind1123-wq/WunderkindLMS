using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Application.Dtos;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  DAVOMAT — sinf tanlanadi, DARS SOATI tanlanadi, uchta belgi qo'yiladi
//  ---------------------------------------------------------------------------
//  Mijoz, 2026-09-18: "bir kishi doimiy sinflar davomatini qiloladigan
//  bo'lsin ... barcha sinflarni eng qulay usulda davomatini qilolsin", va
//  o'sha kuni ikkinchi xat: "sinf tanlansa o'sha soatda darsiga ko'ra sinfni
//  davomat qilish mumkin bo'lsin ... shunchaki keldi-yashil, kelmadi-qizil,
//  sababli-sariq".
//
//  ISH OQIMI: kun → sinf → DARS SOATI → har o'quvchida uchta doira:
//  KELDI (yashil) · KELMADI (qizil) · SABABLI (sariq). Ustunni to'liq
//  belgilaydigan tugma ham bor (ekranda).
//
//  ---------------------------------------------------------------------------
//  UCHTA QAROR, VA NEGA
//  ---------------------------------------------------------------------------
//  1) YO'QLIK JURNALGA YOZILADI, YANGI JOYGA EMAS.
//     Har bir belgi `journal_entries.reason_id` ga tushadi — o'qituvchi qo'li
//     bilan yozganidek, AYNAN o'sha dars (fan + soat) qatoriga. Davomat foizi,
//     intizomiy ball, ota-onaning jurnali va barcha hisobotlar SHU qatordan
//     o'qiydi; ikkinchi manba ochilsa ikkitasi bir kun kelib bir-biriga zid
//     javob berardi.
//
//  2) UCHTA BELGI — KATALOGDAGI SABABGA BOG'LANADI.
//     Ekranda uchta tugma, bazada esa hamon mavjud "Davomat sabablari"
//     katalogi (`absence_reasons`) ishlatiladi: QIZIL → "Sababsiz" turi,
//     SARIQ → sababli turi (kasal/ruxsat/oilaviy). Katalogni tashlab,
//     "absent/excused" degan yangi ikkilik ustun qo'shish — jurnal, hisobot
//     va intizomiy ball o'qiydigan ma'noni ikkiga bo'lish bo'lardi.
//     Qaysi tur tanlanishi — <see cref="ResolveReasons"/> da, nomga qarab.
//
//  3) BAHOGA TEGILMAYDI.
//     Yozuv FAQAT `reason_id` ni o'zgartiradi. `JournalService.SetEntryAsync`
//     bahoni, uyga vazifani va xulqni ham ustiga yozadi — shuning uchun u
//     ISHLATILMAYDI. Darsni "o'tildi" (`lesson_notes.conducted`) deb ham
//     belgilamaymiz: buni O'QITUVCHI aytadi.
//
//  YO'NALISH GURUHLARI (2026-09-26): ro'yxatda 9–11-sinflar o'rnida yo'nalish
//  guruhlari turadi; ular sinf kabi belgilanadi — ro'yxat guruh a'zolari,
//  jurnal qatori `owner_kind = 'group'`, belgi `daily_attendance_marks.class_id`
//  da guruh id'si bilan (docs/modules/track-groups-as-classes.md).
//
//  PUSH YUBORILMAYDI: mahsulot qoidasi — barcha xabar Telegram orqali
//  (CLAUDE.md, 2026-09-16). Eski FCM yo'li bu yerda chaqirilmaydi.
// ===========================================================================

/// <summary>Ro'yxatdagi bitta sinf — mas'ul xodim ko'radigan holat.</summary>
/// <param name="LessonCount">Shu kunda jadval bo'yicha nechta dars bor.</param>
/// <param name="MarkedLessons">Shulardan nechtasi belgilab bo'lingan.</param>
/// <param name="OwnerKind"><c>class</c> yoki <c>group</c> — yo'nalish guruhi o'zini boqadigan
/// sinflar (9–11) o'rnida turadi (docs/modules/track-groups-as-classes.md).</param>
/// <param name="AbsentCount">PEOPLE who did not come that day — one per student, not per lesson (2026-10-07).</param>
/// <param name="LateCount">People who came and were late at least once.</param>
/// <param name="PartialCount">People who came but missed some lessons.</param>
public record DailyAttendanceClassDto(
    string ClassId, string ClassName, int StudentCount,
    int LessonCount, int MarkedLessons, int AbsentCount, int LateCount,
    string OwnerKind = LessonOwnerKind.Class, bool IsTrack = false, int PartialCount = 0);

/// <summary>Kunning ro'yxati: sinflar va umumiy yakun.</summary>
/// <param name="MarkedLessons">Shu kunda belgilangan DARS SOATLARI soni.</param>
/// <param name="TotalLessons">
/// Shu kunda jadval bo'yicha o'tiladigan jami dars soati. Sinf hisobi yetarli
/// emas: bitta sinfda 5 ta soat bo'ladi va "0/10 sinf" ish qay darajada
/// bitganini ko'rsatmaydi (mijoz, 2026-09-19).
/// </param>
public record DailyAttendanceOverviewDto(
    string Date, IReadOnlyList<DailyAttendanceClassDto> Classes,
    int MarkedClasses, int TotalClasses, int AbsentTotal, int LateTotal,
    int MarkedLessons, int TotalLessons, int PartialTotal = 0);

/// <summary>Bitta dars soati va undagi belgilar.</summary>
/// <param name="SubGroup">
/// Bo'linish: 0 — butun sinf, 1/2 — faqat shu guruh (<c>ScheduleLesson.SubGroup</c>).
/// Til darsi ikkiga bo'linganda yarim sinf boshqa xonada bo'ladi — ularni
/// "kelmadi" deb belgilab qo'ymaslik uchun ro'yxat ham bo'linadi.
/// </param>
/// <param name="StudentIds">
/// AYNAN SHU darsda bo'ladigan o'quvchilar (bo'linish filtri qo'llangan).
/// Ekran umumiy ro'yxatdan shu id'larni ko'rsatadi.
/// </param>
/// <param name="Marks">
/// O'quvchi id'si → davomat sababi. Ro'yxatda YO'Q o'quvchi — keldi.
/// </param>
public record DailyAttendanceLessonDto(
    string SubjectId, string SubjectName, int Period, int SubGroup,
    string? StartTime, string? EndTime,
    bool Marked, string? MarkedByName, DateTimeOffset? MarkedAt,
    int AbsentCount, int LateCount,
    IReadOnlyList<string> StudentIds,
    IReadOnlyDictionary<string, string> Marks);

/// <summary>Ro'yxatdagi bitta o'quvchi.</summary>
public record DailyAttendanceStudentDto(string StudentId, string FullName);

/// <summary>
/// Sinfning bitta kuni: o'quvchilar ro'yxati va kunning har bir darsi.
/// Ekran bitta so'rov bilan hammasini oladi va soatdan soatga darrov o'tadi.
/// </summary>
/// <param name="AbsentReasonId">Ekrandagi QIZIL tugma yozadigan sabab.</param>
/// <param name="ExcusedReasonId">Ekrandagi SARIQ tugma yozadigan sabab (sukut).</param>
/// <param name="Reasons">
/// Katalogdagi BARCHA davomat sabablari. Sariq belgi qo'yilgan o'quvchiga aniq
/// sabab (Kasal, Oilaviy sabab, Kech qoldi ...) shu ro'yxatdan tanlanadi —
/// ilgari ekran faqat ikkita sababni bilardi, qolganlari chiqmasdi va
/// tanlanmasdi (mijoz, 2026-09-25). Ro'yxat shu endpointning o'zida keladi:
/// ekran `attendance` ruxsati bilan ishlaydi, sozlamalar bo'limiga bog'lanmaydi.
/// </param>
public record DailyAttendanceClassDayDto(
    string ClassId, string ClassName, string Date,
    IReadOnlyList<DailyAttendanceStudentDto> Students,
    IReadOnlyList<DailyAttendanceLessonDto> Lessons,
    string? AbsentReasonId, string? AbsentReasonName,
    string? ExcusedReasonId, string? ExcusedReasonName,
    IReadOnlyList<AbsenceReasonDto> Reasons,
    string OwnerKind = LessonOwnerKind.Class);

/// <summary>Bitta o'quvchining belgisi (saqlashda).</summary>
public record DailyAttendanceMarkInput(string StudentId, string? ReasonId);

/// <summary>Bitta DARS soatini saqlash. Ro'yxatda bo'lmagan o'quvchi — keldi.</summary>
/// <param name="SubGroup">Bo'linish (0 — butun sinf). Dars jadvalidagi qiymat bilan mos bo'lishi shart.</param>
public record SaveDailyAttendanceRequest(
    string ClassId, string Date, string SubjectId, int Period,
    List<DailyAttendanceMarkInput> Marks, int SubGroup = 0);

/// <summary>Davomat: kun ro'yxati, sinf kuni va dars soatini saqlash. Izoh — fayl boshida.</summary>
public sealed class DailyAttendanceService(IAppDbContext db)
{
    /// <summary>Kunning sinflar ro'yxati — qaysi sinfda nechta soat belgilangan.</summary>
    public async Task<DailyAttendanceOverviewDto> OverviewAsync(string date, CancellationToken ct = default)
    {
        var day = ParseDate(date);

        // Ro'yxat: yo'nalish guruhini boqmaydigan sinflar (daraja/nom), keyin faol yo'nalish
        // guruhlari (nom) — LessonRoster.PickerOwnersAsync. 9–11-sinflar hamma darsini yo'nalish
        // guruhida o'qiydi, shuning uchun ularning sinfi (9-A ...) bu yerda yo'q. Oddiy guruhlar
        // (masalan ingliz tili bo'linmasi) kunlik davomatga kirmaydi.
        var owners = await LessonRoster.PickerOwnersAsync(db, includeOrdinaryGroups: false, ct);

        var marks = await db.DailyAttendanceMarks.AsNoTracking()
            .Where(m => m.Date == date)
            .ToListAsync(ct);

        var counts = await db.Students.AsNoTracking()
            .Where(s => !s.IsArchived)
            .GroupBy(s => s.ClassName)
            .Select(g => new { ClassName = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var countByName = counts.ToDictionary(x => x.ClassName ?? "", x => x.Count, StringComparer.Ordinal);

        var groupGuids = owners.Where(o => o.Kind == LessonOwnerKind.Group)
            .Select(o => Guid.Parse(o.Id)).ToList();
        var countByGroup = groupGuids.Count == 0
            ? new Dictionary<string, int>(StringComparer.Ordinal)
            : (await db.StudyGroupMembers.AsNoTracking()
                    // O'sha KUNDAGI a'zolar — o'tgan sanaga davomat ham hisobotlar bilan bir xil ro'yxat.
                    .Where(m => m.JoinedOn <= day && (m.LeftOn == null || m.LeftOn >= day)
                                && groupGuids.Contains(m.GroupId)
                                && db.Students.Any(s => s.Id == m.StudentId && !s.IsArchived))
                    .Select(m => m.GroupId).ToListAsync(ct))
                .GroupBy(g => g.ToString())
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        // People, not lessons (2026-10-07): a student absent all day is ONE absence for the class,
        // not one per lesson — the per-lesson snapshots (`AbsentCount` on a mark) are no longer summed.
        var ownerIds = owners.Select(o => o.Id).ToList();
        var held = (await HeldLessons.ListAsync(db, ownerIds, date, date, ct))
            .GroupBy(h => h.ClassId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var journal = (await db.JournalEntries.AsNoTracking()
                .Where(e => e.Date == date && ownerIds.Contains(e.ClassId))
                .Select(e => new { e.ClassId, e.SubjectId, e.Period, e.StudentId, e.ReasonId })
                .ToListAsync(ct))
            .GroupBy(e => e.ClassId, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(e => (e.SubjectId, e.Period, e.StudentId)).ToDictionary(x => x.Key, x => x.First().ReasonId),
                StringComparer.Ordinal);
        var lateIds = (await db.AbsenceReasons.AsNoTracking().Where(r => r.IsLate).Select(r => r.Id).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var classStudents = (await db.Students.AsNoTracking().Where(s => !s.IsArchived)
                .Select(s => new { s.Id, s.ClassName, s.SubGroup }).ToListAsync(ct))
            .GroupBy(s => s.ClassName ?? "", StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(s => (s.Id, s.SubGroup)).ToList(), StringComparer.Ordinal);
        var groupMembers = groupGuids.Count == 0
            ? new Dictionary<string, List<(string, int)>>(StringComparer.Ordinal)
            : (await db.StudyGroupMembers.AsNoTracking()
                    .Where(m => m.JoinedOn <= day && (m.LeftOn == null || m.LeftOn >= day)
                                && groupGuids.Contains(m.GroupId)
                                && db.Students.Any(s => s.Id == m.StudentId && !s.IsArchived))
                    .Select(m => new { m.GroupId, m.StudentId }).ToListAsync(ct))
                .GroupBy(m => m.GroupId.ToString(), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(m => (m.StudentId, 0)).ToList(), StringComparer.Ordinal);
        var noRows = new Dictionary<(string, int, string), string?>();

        var rows = new List<DailyAttendanceClassDto>();
        foreach (var o in owners)
        {
            var lessons = await DayLessonsAsync(o.Id, o.Kind, day, ct);
            var mine = marks.Where(m => m.ClassId == o.Id).ToList();
            var roster = o.Kind == LessonOwnerKind.Group
                ? groupMembers.GetValueOrDefault(o.Id) ?? []
                : classStudents.GetValueOrDefault(o.Name) ?? [];
            var people = StudentDayCounts.Of(StudentDays.Build(
                held.GetValueOrDefault(o.Id) ?? [], roster, journal.GetValueOrDefault(o.Id) ?? noRows, lateIds).Values);
            rows.Add(new DailyAttendanceClassDto(
                o.Id, o.Name,
                o.Kind == LessonOwnerKind.Group
                    ? countByGroup.GetValueOrDefault(o.Id, 0)
                    : countByName.GetValueOrDefault(o.Name, 0),
                lessons.Count,
                mine.Count,
                people.Absent,
                people.Late,
                o.Kind, o.IsTrack, people.Partial));
        }

        return new DailyAttendanceOverviewDto(
            date, rows,
            // "Belgilandi" = kunning BARCHA darslari belgilangan sinf.
            rows.Count(r => r.LessonCount > 0 && r.MarkedLessons >= r.LessonCount), rows.Count,
            rows.Sum(r => r.AbsentCount), rows.Sum(r => r.LateCount),
            rows.Sum(r => r.MarkedLessons), rows.Sum(r => r.LessonCount), rows.Sum(r => r.PartialCount));
    }

    /// <summary>Bitta sinfning kuni — o'quvchilar va kunning barcha darslari.</summary>
    public async Task<DailyAttendanceClassDayDto?> ClassDayAsync(
        string classId, string date, CancellationToken ct = default)
    {
        var day = ParseDate(date);

        // Ega — sinf YOKI yo'nalish guruhi (oddiy guruh — faqat o'chirgich yoqilganda).
        var owner = await LessonRoster.OwnerAsync(db, classId, ct);
        if (owner is null || !await LessonRoster.LessonsLiveAsync(db, owner, ct)) return null;

        var roster = (await LessonRoster.ForLessonAsync(db, owner, asOf: owner.IsGroup ? day : null, ct: ct))
            .Select(s => new { s.Id, s.FullName, s.SubGroup })
            .ToList();
        var students = roster
            .Select(s => new DailyAttendanceStudentDto(s.Id, s.FullName))
            .ToList();

        var lessons = await DayLessonsAsync(classId, owner.Kind, day, ct);
        var subjectIds = lessons.Select(l => l.SubjectId).Distinct().ToList();
        var subjectNames = subjectIds.Count == 0
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : await db.Subjects.AsNoTracking()
                .Where(s => subjectIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Name, StringComparer.Ordinal, ct);

        // Vaqt — shu eganing qo'ng'iroq jadvalidan (2026-10-11).
        var bells = await BellTimes.LoadAsync(db, ct);

        var entries = await db.JournalEntries.AsNoTracking()
            .Where(e => e.ClassId == classId && e.Date == date && e.ReasonId != null
                        && e.OwnerKind == owner.Kind)
            .Select(e => new { e.StudentId, e.ReasonId, e.SubjectId, e.Period })
            .ToListAsync(ct);

        var marks = await db.DailyAttendanceMarks.AsNoTracking()
            .Where(m => m.ClassId == classId && m.Date == date)
            .ToListAsync(ct);

        var markerIds = marks.Select(m => m.MarkedBy).Distinct().ToList();
        var markerNames = markerIds.Count == 0
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : await db.Users.AsNoTracking()
                .Where(u => markerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, StringComparer.Ordinal, ct);

        var lateIds = (await db.AbsenceReasons.AsNoTracking().Where(r => r.IsLate)
            .Select(r => r.Id).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

        var lessonDtos = lessons.Select(l =>
        {
            var mine = entries
                .Where(e => e.SubjectId == l.SubjectId && e.Period == l.Period)
                .ToDictionary(e => e.StudentId, e => e.ReasonId!, StringComparer.Ordinal);
            var mark = marks.FirstOrDefault(m => m.SubjectId == l.SubjectId && m.Period == l.Period);
            var time = bells.Time(classId, l.Period);

            // Bo'linish: 0 — butun sinf, 1/2 — faqat o'sha guruh
            // (`LessonRoster.ForLessonAsync` dagi qoida bilan bir xil). Oddiy guruhda bo'linish yo'q.
            var lessonStudents = l.SubGroup == 0 || !owner.HasHalves
                ? roster
                : roster.Where(x => x.SubGroup == l.SubGroup).ToList();

            return new DailyAttendanceLessonDto(
                l.SubjectId, subjectNames.GetValueOrDefault(l.SubjectId, "—"), l.Period, l.SubGroup,
                time?.StartTime, time?.EndTime,
                mark is not null,
                mark is null ? null : markerNames.GetValueOrDefault(mark.MarkedBy, "—"),
                mark?.MarkedAt,
                mine.Count(x => !lateIds.Contains(x.Value)),
                mine.Count(x => lateIds.Contains(x.Value)),
                [.. lessonStudents.Select(x => x.Id)],
                mine);
        }).ToList();

        var (absent, excused) = await ResolveReasons(ct);

        var catalog = await db.AbsenceReasons.AsNoTracking()
            .OrderBy(r => r.IsLate).ThenBy(r => r.Name)
            .Select(r => new AbsenceReasonDto(r.Id, r.Name, r.Short, r.IsLate))
            .ToListAsync(ct);

        return new DailyAttendanceClassDayDto(
            owner.Id, owner.Name, date, students, lessonDtos,
            absent?.Id, absent?.Name, excused?.Id, excused?.Name,
            catalog, owner.Kind);
    }

    /// <summary>
    /// Bitta DARS SOATINI saqlaydi: belgilangan o'quvchilarga sabab yoziladi,
    /// qolganlarniki tozalanadi va shu dars "belgilandi" deb qo'yiladi.
    /// Xato bo'lsa — matn qaytadi (<see cref="JournalService"/> naqshi).
    /// </summary>
    public async Task<string?> SaveAsync(
        SaveDailyAttendanceRequest req, string actorId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(actorId))
            return "Foydalanuvchi aniqlanmadi.";

        var day = ParseDate(req.Date);
        var owner = await LessonRoster.OwnerAsync(db, req.ClassId, ct);
        if (owner is null || !await LessonRoster.LessonsLiveAsync(db, owner, ct)) return "Sinf topilmadi.";

        var lessons = await DayLessonsAsync(req.ClassId, owner.Kind, day, ct);
        if (lessons.Count == 0)
            return "Bu kunda jadval bo'yicha dars yo'q — davomat belgilanmaydi.";

        var lesson = lessons.FirstOrDefault(l =>
            l.SubjectId == req.SubjectId && l.Period == req.Period && l.SubGroup == req.SubGroup);
        if (lesson == default)
            return "Bu dars shu kunning jadvalida yo'q.";

        var quarter = await QuarterOfAsync(req.Date, ct);
        if (quarter is null) return "Bu sana hech qaysi chorakka kirmaydi.";

        var reasons = await db.AbsenceReasons.AsNoTracking()
            .ToDictionaryAsync(r => r.Id, r => r, StringComparer.Ordinal, ct);

        var marks = req.Marks ?? [];
        if (marks.Any(m => m.ReasonId is not null && !reasons.ContainsKey(m.ReasonId)))
            return "Noma'lum davomat sababi.";

        var roster = (await LessonRoster.ForLessonAsync(db, owner, asOf: owner.IsGroup ? day : null, ct: ct))
            .Select(s => new { s.Id, s.SubGroup })
            .ToList();
        // Bo'lingan darsda faqat O'SHA guruh belgilanadi — qolgan yarim sinf
        // boshqa xonada va ularni "kelmadi" deb yozib qo'yish xato bo'lardi.
        // Oddiy o'quv guruhida bo'linish yo'q — butun ro'yxat; yo'nalishda katta/kichik guruh bor.
        var students = lesson.SubGroup == 0 || !owner.HasHalves
            ? roster
            : roster.Where(s => s.SubGroup == lesson.SubGroup).ToList();
        var studentIds = students.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);

        if (marks.Any(m => !studentIds.Contains(m.StudentId)))
            return "Ro'yxatda yo'q o'quvchi belgilandi.";

        var byStudent = marks.ToDictionary(m => m.StudentId, m => m.ReasonId, StringComparer.Ordinal);

        var existing = await db.JournalEntries
            .Where(e => e.ClassId == req.ClassId && e.Date == req.Date
                        && e.SubjectId == req.SubjectId && e.Period == req.Period
                        && e.OwnerKind == owner.Kind)
            .ToListAsync(ct);

        foreach (var student in students)
        {
            byStudent.TryGetValue(student.Id, out var reasonId);
            var row = existing.FirstOrDefault(e => e.StudentId == student.Id);

            if (reasonId is null)
            {
                if (row is null) continue;
                // Faqat SABABNI olib tashlaymiz. Bahosi (yoki uyga vazifa /
                // xulq / o'zlashtirish) bor qator saqlanib qoladi — davomat
                // belgilash bahoni o'chirib yubormaydi.
                row.ReasonId = null;
                if (row.Grade is null && row.Homework == 0 && row.Behavior == 0 && row.Mastery is null)
                    db.JournalEntries.Remove(row);
                continue;
            }

            if (row is null)
            {
                db.JournalEntries.Add(new JournalEntry
                {
                    ClassId = req.ClassId,
                    SubjectId = req.SubjectId,
                    Quarter = quarter.Value,
                    StudentId = student.Id,
                    Date = req.Date,
                    Period = req.Period,
                    // Oddiy guruh qatorlarida bo'linish har doim 0 (JournalService bilan bir xil, §2.1.3).
                    SubGroup = owner.HasHalves ? student.SubGroup : 0,
                    OwnerKind = owner.Kind,
                    ReasonId = reasonId,
                });
            }
            else
            {
                row.ReasonId = reasonId;
            }
        }

        var absent = marks.Count(m => m.ReasonId is not null && !reasons[m.ReasonId].IsLate);
        var late = marks.Count(m => m.ReasonId is not null && reasons[m.ReasonId].IsLate);

        var mark = await db.DailyAttendanceMarks.FirstOrDefaultAsync(m =>
            m.ClassId == req.ClassId && m.Date == req.Date
            && m.SubjectId == req.SubjectId && m.Period == req.Period, ct);
        if (mark is null)
        {
            mark = new DailyAttendanceMark
            {
                ClassId = req.ClassId,
                Date = req.Date,
                SubjectId = req.SubjectId,
                Period = req.Period,
            };
            db.DailyAttendanceMarks.Add(mark);
        }
        mark.MarkedBy = actorId;
        mark.MarkedAt = AppClock.NowInstant;
        mark.AbsentCount = absent;
        mark.LateCount = late;

        await db.SaveChangesAsync(ct);

        // A late reason with points takes over from the «K» mark's automatic entry (HomeworkDisciplinePoints).
        await HomeworkDisciplinePoints.SyncAsync(db, req.ClassId, req.SubjectId,
            [.. students.Select(s => (s.Id, req.Date, req.Period))], ct);

        // A screen opened before the duty officer's "maktabga kechikib keldi" penalty sends those pupils
        // unmarked: the penalty says they were late, so it is put back (only on their first lesson —
        // SyncSchoolLateAsync decides). A reason the nurse chose herself is never overridden.
        var unmarked = students.Where(s => byStudent.GetValueOrDefault(s.Id) is null).Select(s => s.Id).ToList();
        if (unmarked.Count > 0)
        {
            var lateComers = (await db.DisciplinePoints.AsNoTracking()
                    .Where(p => unmarked.Contains(p.StudentId) && p.CreatedAt.StartsWith(req.Date))
                    .Select(p => new { p.StudentId, p.ReasonName }).ToListAsync(ct))
                .Where(p => IsSchoolLateReason(p.ReasonName)).Select(p => p.StudentId).Distinct().ToList();
            foreach (var studentId in lateComers) await SyncSchoolLateAsync(studentId, day, ct);
        }
        return null;
    }

    // -----------------------------------------------------------------
    //  "Maktabga kechikib keldi" jarimasi → hamshira davomatida "Kech qoldi"
    // -----------------------------------------------------------------

    /// <summary>
    /// The day this link starts (client, 2026-12-02: "bugundan"): older penalties are not carried over.
    /// </summary>
    public static readonly DateOnly SchoolLateSince = new(2026, 12, 2);

    /// <summary>
    /// The gamification reason the morning duty officer gives at the gate ("Farzandingiz maktabga
    /// kechikib keldi"). Told by its name — the catalogue is the school's and has no flag for it
    /// (the same approach as <see cref="ResolveReasons"/>). "Darsga kechikdi" — a teacher's
    /// per-lesson penalty — is not it.
    /// </summary>
    public static bool IsSchoolLateReason(string? reasonName) =>
        reasonName is not null
        && reasonName.Replace('’', '\'').Replace('`', '\'')
            .Contains("maktabga kechik", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Keeps the nurse's roll-call in step with the "maktabga kechikib keldi" penalty (client,
    /// 2026-12-02: "jarima bali qo'yilsa hamshira davomat qilganda o'sha o'quvchi kechikdi bo'lib
    /// ko'rinishi kerak" — the statistics showed no late pupils at all). While the pupil has such a
    /// penalty on <paramref name="day"/>, their FIRST lesson of the day carries the late reason —
    /// an empty mark or an absence mark is replaced (the pupil did come). When the last such penalty
    /// is taken back, a late mark there is cleared; any other reason the nurse put is left alone.
    /// The journal row is the only record — statistics, reports and the nurse's screen read it.
    /// Call it after the penalty is saved or removed. Never throws on missing timetable data.
    /// </summary>
    public async Task SyncSchoolLateAsync(string studentId, DateOnly day, CancellationToken ct = default)
    {
        var iso = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var lateReason = await db.AbsenceReasons.AsNoTracking().Where(r => r.IsLate)
            .OrderBy(r => r.Name).FirstOrDefaultAsync(ct);
        if (lateReason is null) return;

        var penalties = await db.DisciplinePoints.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.CreatedAt.StartsWith(iso))
            .Select(p => p.ReasonName).ToListAsync(ct);
        var wanted = penalties.Any(IsSchoolLateReason);

        var first = await FirstLessonAsync(studentId, day, ct);
        if (first is null) return;
        var (owner, lesson, subGroup) = first.Value;

        var row = await db.JournalEntries.FirstOrDefaultAsync(e =>
            e.ClassId == owner.Id && e.Date == iso && e.SubjectId == lesson.SubjectId
            && e.Period == lesson.Period && e.OwnerKind == owner.Kind && e.StudentId == studentId, ct);
        var lateIds = (await db.AbsenceReasons.AsNoTracking().Where(r => r.IsLate)
            .Select(r => r.Id).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

        if (wanted)
        {
            if (row?.ReasonId is { } has && lateIds.Contains(has)) return;
            if (row is null)
            {
                var quarter = await QuarterOfAsync(iso, ct);
                if (quarter is null) return;
                db.JournalEntries.Add(new JournalEntry
                {
                    ClassId = owner.Id, SubjectId = lesson.SubjectId, Quarter = quarter.Value,
                    StudentId = studentId, Date = iso, Period = lesson.Period,
                    SubGroup = owner.HasHalves ? subGroup : 0, OwnerKind = owner.Kind,
                    ReasonId = lateReason.Id,
                });
            }
            else
            {
                row.ReasonId = lateReason.Id;
            }
        }
        else
        {
            if (row?.ReasonId is not { } has || !lateIds.Contains(has)) return;
            row.ReasonId = null;
            if (row.Grade is null && row.Homework == 0 && row.Behavior == 0 && row.Mastery is null)
                db.JournalEntries.Remove(row);
        }
        await db.SaveChangesAsync(ct);
        await RecountMarkAsync(owner, iso, lesson.SubjectId, lesson.Period, ct);
        // A late reason with points takes over from the «K» mark's automatic entry, as on the nurse's save.
        await HomeworkDisciplinePoints.SyncAsync(db, owner.Id, lesson.SubjectId, [(studentId, iso, lesson.Period)], ct);
    }

    /// <summary>
    /// What the penalty endpoints call after a penalty is saved, edited or removed: does nothing unless
    /// one of <paramref name="reasonNames"/> (before / after an edit) is the school-late reason, and a
    /// failure here never fails the penalty itself — the roll-call can still be fixed by the nurse.
    /// </summary>
    public static async Task AfterPenaltyChangeAsync(
        IAppDbContext db, string studentId, string createdAt, IEnumerable<string?> reasonNames, CancellationToken ct = default)
    {
        if (!reasonNames.Any(IsSchoolLateReason)) return;
        var day = createdAt.Length >= 10 && DateOnly.TryParseExact(createdAt[..10], "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : AppClock.Today;
        if (day < SchoolLateSince) return;
        try
        {
            await new DailyAttendanceService(db).SyncSchoolLateAsync(studentId, day, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.Error.WriteLine($"Kechikish jarimasini davomatga o'tkazib bo'lmadi ({studentId}, {day}): {ex.Message}");
        }
    }

    /// <summary>
    /// The pupil's earliest lesson of the day across their class and their groups (the nurse's own
    /// view of each, <see cref="ClassDayAsync"/>, so halves and group membership follow her rules).
    /// </summary>
    private async Task<(LessonOwner Owner, DailyAttendanceLessonDto Lesson, int SubGroup)?> FirstLessonAsync(
        string studentId, DateOnly day, CancellationToken ct)
    {
        var student = await db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.Id == studentId, ct);
        if (student is null || student.IsArchived) return null;
        var iso = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var ownerIds = await db.Classes.AsNoTracking()
            .Where(c => c.Name == student.ClassName && !c.IsArchived).Select(c => c.Id).ToListAsync(ct);
        ownerIds.AddRange((await db.StudyGroupMembers.AsNoTracking()
                .Where(m => m.StudentId == studentId && m.JoinedOn <= day && (m.LeftOn == null || m.LeftOn >= day))
                .Select(m => m.GroupId).Distinct().ToListAsync(ct))
            .Select(g => g.ToString()));

        (LessonOwner Owner, DailyAttendanceLessonDto Lesson)? best = null;
        foreach (var ownerId in ownerIds.Distinct(StringComparer.Ordinal))
        {
            var dayView = await ClassDayAsync(ownerId, iso, ct);
            var lesson = dayView?.Lessons.Where(l => l.StudentIds.Contains(studentId))
                .OrderBy(l => l.Period).FirstOrDefault();
            if (lesson is null) continue;
            if (best is not null && lesson.Period >= best.Value.Lesson.Period) continue;
            if (await LessonRoster.OwnerAsync(db, ownerId, ct) is { } owner) best = (owner, lesson);
        }
        if (best is null) return null;

        var roster = await LessonRoster.ForLessonAsync(db, best.Value.Owner,
            asOf: best.Value.Owner.IsGroup ? day : null, ct: ct);
        var subGroup = roster.FirstOrDefault(s => s.Id == studentId)?.SubGroup ?? 0;
        return (best.Value.Owner, best.Value.Lesson, subGroup);
    }

    /// <summary>Refreshes the "marked" row's counts of a lesson the nurse has already saved.</summary>
    private async Task RecountMarkAsync(LessonOwner owner, string iso, string subjectId, int period, CancellationToken ct)
    {
        var mark = await db.DailyAttendanceMarks.FirstOrDefaultAsync(m =>
            m.ClassId == owner.Id && m.Date == iso && m.SubjectId == subjectId && m.Period == period, ct);
        if (mark is null) return;
        var lateIds = (await db.AbsenceReasons.AsNoTracking().Where(r => r.IsLate)
            .Select(r => r.Id).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var reasons = await db.JournalEntries.AsNoTracking()
            .Where(e => e.ClassId == owner.Id && e.Date == iso && e.SubjectId == subjectId
                        && e.Period == period && e.OwnerKind == owner.Kind && e.ReasonId != null)
            .Select(e => e.ReasonId!).ToListAsync(ct);
        mark.AbsentCount = reasons.Count(r => !lateIds.Contains(r));
        mark.LateCount = reasons.Count(r => lateIds.Contains(r));
        await db.SaveChangesAsync(ct);
    }

    // -----------------------------------------------------------------
    //  Yordamchilar
    // -----------------------------------------------------------------

    /// <summary>
    /// Ekrandagi ikki tugma qaysi katalog sababini yozishini hal qiladi.
    ///
    /// <para>
    /// QIZIL ("kelmadi") — nomida "sababsiz" bo'lgan tur; topilmasa
    /// kech-emas turlardan oxirgisi. SARIQ ("sababli") — nomida "sababli"
    /// bo'lgani, bo'lmasa "ruxsat", bo'lmasa "kasal", bo'lmasa qolgan
    /// kech-emas turlardan birinchisi.
    /// </para>
    /// <para>
    /// Nomga qarab tanlashning sababi: katalog MAKTABNIKI — administrator
    /// turlarni qo'shadi, nomini o'zgartiradi va o'chiradi
    /// ("Davomat sabablari" sozlamasi). Kodga id yozib qo'yish o'sha
    /// ekranni buzardi, "is_excused" kabi yangi ustun esa katalogga
    /// ma'no qo'shib, uni sozlamadan chiqarib yuborardi. Ekran qaysi
    /// tur tanlanganini FOYDALANUVCHIGA KO'RSATADI (javobdagi nomlar),
    /// ya'ni tanlov yashirin qolmaydi.
    /// </para>
    /// </summary>
    private async Task<(AbsenceReason? Absent, AbsenceReason? Excused)> ResolveReasons(
        CancellationToken ct)
    {
        var all = await db.AbsenceReasons.AsNoTracking().ToListAsync(ct);
        var usable = all.Where(r => !r.IsLate).ToList();
        if (usable.Count == 0) return (null, null);

        static bool Named(AbsenceReason r, string part) =>
            r.Name.Contains(part, StringComparison.OrdinalIgnoreCase);

        var absent = usable.FirstOrDefault(r => Named(r, "sababsiz")) ?? usable[^1];

        var excused = usable.FirstOrDefault(r => Named(r, "sababli") && r.Id != absent.Id)
            ?? usable.FirstOrDefault(r => Named(r, "ruxsat") && r.Id != absent.Id)
            ?? usable.FirstOrDefault(r => Named(r, "kasal") && r.Id != absent.Id)
            ?? usable.FirstOrDefault(r => r.Id != absent.Id);

        return (absent, excused);
    }

    private static DateOnly ParseDate(string date) =>
        DateOnly.TryParse(date, out var d) ? d : AppClock.Today;

    private async Task<int?> QuarterOfAsync(string date, CancellationToken ct)
    {
        var q = await db.Quarters.AsNoTracking().FirstOrDefaultAsync(x =>
            string.Compare(date, x.StartDate) >= 0 && string.Compare(date, x.EndDate) <= 0, ct);
        return q?.Quarter;
    }

    /// <summary>
    /// Kunning darslari — hafta shabloni orqali, `AttendanceController.GetDaily`
    /// bilan AYNAN bir xil yo'l: chorak → hafta → shu haftaga biriktirilgan
    /// shablon → o'sha kunning darslari.
    /// </summary>
    private async Task<List<(string SubjectId, int Period, int SubGroup)>> DayLessonsAsync(
        string classId, string ownerKind, DateOnly day, CancellationToken ct)
    {
        var jsDay = (int)day.DayOfWeek; // 0 = yakshanba
        if (jsDay == 0) return [];
        var lessonDay = jsDay - 1; // dushanba = 0

        var date = day.ToString("yyyy-MM-dd");
        var q = await db.Quarters.AsNoTracking().FirstOrDefaultAsync(x =>
            string.Compare(date, x.StartDate) >= 0 && string.Compare(date, x.EndDate) <= 0, ct);
        if (q is null) return [];

        var week = ScheduleMath.GetQuarterWeeks(q.StartDate, q.EndDate)
            .FirstOrDefault(w => string.CompareOrdinal(date, w.StartISO) >= 0
                                 && string.CompareOrdinal(date, w.EndISO) <= 0);
        if (week is null) return [];

        var assignment = await db.WeekAssignments.AsNoTracking().FirstOrDefaultAsync(a =>
            a.ClassId == classId && a.Quarter == q.Quarter && a.Week == week.Week
            && a.OwnerKind == ownerKind, ct);
        if (assignment?.TemplateId is null) return [];

        var tpl = await db.ScheduleTemplates.AsNoTracking().Include(t => t.Lessons)
            .FirstOrDefaultAsync(t => t.Id == assignment.TemplateId, ct);
        if (tpl is null) return [];

        return [.. tpl.Lessons
            .Where(l => l.Day == lessonDay)
            .OrderBy(l => l.Period).ThenBy(l => l.SubGroup)
            .Select(l => (l.SubjectId, l.Period, l.SubGroup))];
    }
}
