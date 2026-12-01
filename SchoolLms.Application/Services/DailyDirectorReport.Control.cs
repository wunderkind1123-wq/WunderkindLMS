using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  Kunlik hisobot — the director's control list (client, 2026-12-01, "Raqamlashtirish — Akademik
//  direktor uchun"; the gamification entries left the report the same day). Read-only, like the rest.
//
//    1. Darslar      substitutions of the day; lessons left empty — missed, and the teacher did not
//                    come (turnstile / manual attendance) or none is assigned.
//    2. Intizom      teachers late or not arrived (TurnstileService's dashboard — the same rule as
//                    «O'qituvchilar davomati»). No-mark and no-point teachers come from the teacher rows.
//                    "O'quv markazida 19:30 gacha davomat" — not here: the centre is not this system.
//    3. Baholash     the 5/4/3/2 split per teacher over WindowDays days (one day is too few marks to
//                    judge); pupils with no mark in that window, per class × subject; today's «2»s.
//    4. Ish reja     CurriculumService.TeacherStatusAsync — behind plan, and no plan at all.
//    5. Oraliq test  each track group × subject in this week's timetable must have an interim test
//                    dated inside the week, any day. Before the week's last school day a missing test
//                    is "hali olinmagan"; on it — "olinmagan".
// ===========================================================================

public sealed record DailySubstitution(int Period, string OwnerName, string Subject, string AbsentTeacher, string Substitute, string? Reason);

public sealed record DailyEmptyLesson(int Period, string OwnerName, string Subject, string TeacherName, string Why);

public static class DailyPresenceStatus
{
    public const string Late = "late";
    public const string Absent = "absent";
    /// <summary>Has lessons today, nothing recorded yet.</summary>
    public const string NotArrived = "none";
}

public sealed record DailyPresence(string TeacherId, string Name, string Status, string CheckIn, string Expected, int LateMinutes, int Lessons);

/// <summary>One teacher's marks over the window.</summary>
public sealed record DailyGradeSpread(string Teacher, int Five, int Four, int Three, int Two)
{
    public int Total => Five + Four + Three + Two;

    public int FivePercent => Total == 0 ? 0 : (int)Math.Round(100.0 * Five / Total);

    /// <summary>"Hammaga 5" / "2 yo'q" — only with enough marks to mean something.</summary>
    public string? Signal =>
        Total >= DailyDirectorReport.SpreadMinMarks && FivePercent >= 90 ? "Deyarli hammaga «5»"
        : Total >= DailyDirectorReport.SpreadMinMarks && Two == 0 && Three == 0 ? "Faqat «5» va «4»"
        : Total >= DailyDirectorReport.SpreadMinMarks && Two == 0 ? "«2» qo'yilmagan"
        : null;
}

/// <summary>A class × subject where pupils got no mark in the window.</summary>
public sealed record DailyUngraded(string Teacher, string OwnerName, string Subject, int Lessons, int Pupils, List<string> Names)
{
    public int Missing => Names.Count;
}

public sealed record DailyLowMark(string Student, string ClassName, string Subject, string Teacher, int Period);

/// <summary>A track group × subject and this week's oraliq test.</summary>
public sealed record DailyInterim(string Teachers, string Group, string Subject, string? TakenOn);

public sealed record DailyControl(
    List<DailySubstitution> Substitutions,
    List<DailyEmptyLesson> EmptyLessons,
    bool PresenceKnown,
    List<DailyPresence> Presence,
    List<DailyGradeSpread> GradeSpread,
    List<DailyUngraded> Ungraded,
    List<DailyLowMark> Twos,
    List<CurriculumTeacherLag> PlanLags,
    List<CurriculumTeacherMissing> PlanMissing,
    List<DailyInterim> Interim,
    bool WeekEnded)
{
    public static readonly DailyControl Empty = new([], [], false, [], [], [], [], [], [], [], false);

    public List<DailyInterim> InterimMissing => [.. Interim.Where(i => i.TakenOn is null)];
}

public static partial class DailyDirectorReport
{
    /// <summary>Days (today included) the grade spread and the "no mark" list look back.</summary>
    public const int WindowDays = 10;

    /// <summary>A class × subject is judged for unmarked pupils only after this many held lessons in the window.</summary>
    public const int UngradedMinLessons = 3;

    /// <summary>Marks a teacher needs in the window before the spread raises a signal.</summary>
    public const int SpreadMinMarks = 15;

    private static async Task<(bool Known, List<DailyPresence> Rows)> PresenceAsync(IAppDbContext db, DateOnly day, CancellationToken ct)
    {
        var iso = Iso(day);
        var dash = await new TurnstileService().BuildDashboardAsync(db, iso);
        var known = dash.TurnstileEnabled || await db.TeacherAttendances.AsNoTracking().AnyAsync(a => a.Date == iso, ct);
        if (!known || !dash.InTeachingPeriod) return (known, []);
        var rows = dash.Rows
            // Not arrived — only a teacher the turnstile knows; without a device id only manual marks count.
            .Where(r => r.HasLessons && (r.Status is "late" or "absent" || (r.Status == "" && dash.TurnstileEnabled && r.DeviceUserId != "")))
            .Select(r => new DailyPresence(r.TeacherId, r.FullName,
                r.Status == "late" ? DailyPresenceStatus.Late : r.Status == "absent" ? DailyPresenceStatus.Absent : DailyPresenceStatus.NotArrived,
                r.CheckIn, r.Expected, r.LateMinutes, r.Lessons))
            .OrderBy(r => r.Status == DailyPresenceStatus.Late ? 1 : 0).ThenBy(r => r.Name, StringComparer.Ordinal)
            .ToList();
        return (true, rows);
    }

    private static async Task<(List<DailyGradeSpread>, List<DailyUngraded>)> GradeWindowAsync(
        IAppDbContext db, DateOnly day, IReadOnlyDictionary<string, LessonOwner> owners,
        IReadOnlyDictionary<string, string> teacherName,
        IReadOnlyDictionary<(string, string, int), string> templateTeachers, CancellationToken ct)
    {
        var from = Iso(day.AddDays(-(WindowDays - 1)));
        var to = Iso(day);
        var grades = await db.JournalEntries.AsNoTracking()
            .Where(e => e.Grade != null && string.Compare(e.Date, from) >= 0 && string.Compare(e.Date, to) <= 0)
            .Select(e => new { e.ClassId, e.SubjectId, e.Period, e.SubGroup, e.StudentId, e.Date, Grade = e.Grade!.Value })
            .ToListAsync(ct);
        var fromDay = day.AddDays(-(WindowDays - 1));
        var subs = await db.LessonSubstitutions.AsNoTracking()
            .Where(s => s.CancelledAt == null && s.Date >= fromDay && s.Date <= day && s.SubstituteTeacherId != null)
            .Select(s => new { s.Date, s.OwnerId, s.SubjectId, s.Period, s.SubGroup, s.SubstituteTeacherId }).ToListAsync(ct);
        var subOf = subs.GroupBy(s => (Iso(s.Date), s.OwnerId, s.SubjectId, s.Period))
            .ToDictionary(g => g.Key, g => g.ToList());

        string? Planned(string owner, string subject, int sub) =>
            templateTeachers.GetValueOrDefault((owner, subject, sub)) ?? templateTeachers.GetValueOrDefault((owner, subject, 0));

        // ---- 5/4/3/2 per teacher ----
        var spread = new Dictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var g in grades)
        {
            var teacher = subOf.TryGetValue((g.Date, g.ClassId, g.SubjectId, g.Period), out var cover)
                ? (cover.FirstOrDefault(c => c.SubGroup == g.SubGroup) ?? cover.FirstOrDefault(c => c.SubGroup == 0))?.SubstituteTeacherId
                : null;
            teacher ??= Planned(g.ClassId, g.SubjectId, g.SubGroup);
            if (teacher is null || !teacherName.ContainsKey(teacher)) continue;
            if (!spread.TryGetValue(teacher, out var v)) spread[teacher] = v = new int[4];
            switch (g.Grade) { case >= 5: v[0]++; break; case 4: v[1]++; break; case 3: v[2]++; break; default: v[3]++; break; }
        }
        var spreadRows = spread
            .Select(kv => new DailyGradeSpread(teacherName[kv.Key], kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3]))
            .OrderBy(r => r.Signal is null ? 1 : 0).ThenByDescending(r => r.FivePercent).ThenBy(r => r.Teacher, StringComparer.Ordinal)
            .ToList();

        // ---- Pupils with no mark: classes only (track groups get no journal marks) ----
        var held = (await HeldLessons.ListAsync(db, null, from, to, ct))
            .Where(h => owners.TryGetValue(h.ClassId, out var o) && o.IsClass)
            .GroupBy(h => (h.ClassId, h.SubjectId, h.SubGroup))
            .Select(g => (g.Key, Lessons: g.Select(h => (h.Date, h.Period)).Distinct().Count()))
            .Where(x => x.Lessons >= UngradedMinLessons)
            .ToList();
        if (held.Count == 0) return (spreadRows, []);

        var classNames = held.Select(h => owners[h.Key.ClassId].Name).Distinct().ToList();
        var pupils = await db.Students.AsNoTracking().Where(s => !s.IsArchived && classNames.Contains(s.ClassName))
            .Select(s => new { s.Id, s.FullName, s.ClassName, s.SubGroup }).ToListAsync(ct);
        var pupilsOf = pupils.ToLookup(p => p.ClassName, StringComparer.Ordinal);
        var graded = grades.Select(g => (g.ClassId, g.SubjectId, g.StudentId)).ToHashSet();
        var subjects = await db.Subjects.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        var ungraded = new List<DailyUngraded>();
        foreach (var ((classId, subjectId, sub), lessons) in held)
        {
            var roster = pupilsOf[owners[classId].Name].Where(p => sub == 0 || p.SubGroup == sub).ToList();
            if (roster.Count == 0) continue;
            var missing = roster.Where(p => !graded.Contains((classId, subjectId, p.Id)))
                .Select(p => p.FullName).Order(StringComparer.Ordinal).ToList();
            // A pupil or two can be away; a fifth of the class unasked is the pattern the director means.
            if (missing.Count < 2 || missing.Count * 5 < roster.Count) continue;
            var teacher = Planned(classId, subjectId, sub);
            ungraded.Add(new DailyUngraded(
                teacher is not null && teacherName.TryGetValue(teacher, out var tn) ? tn : "—",
                owners[classId].Name + (sub == 0 ? "" : $" ({sub}-guruh)"), subjects.GetValueOrDefault(subjectId, "Fan"),
                lessons, roster.Count, missing));
        }
        return (spreadRows,
            [.. ungraded.OrderByDescending(u => (double)u.Missing / u.Pupils).ThenBy(u => u.Teacher, StringComparer.Ordinal)]);
    }

    private static async Task<(List<DailyInterim>, bool WeekEnded)> InterimAsync(
        IAppDbContext db, DateOnly day, ScheduleMath.WeekRange week,
        List<(string GroupId, string SubjectId, string TeacherId)> trackWeek, IReadOnlyDictionary<string, LessonOwner> owners,
        Func<string, string> subjectName, IReadOnlyDictionary<string, string> teacherName, CancellationToken ct)
    {
        var start = DateOnly.ParseExact(week.StartISO, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var end = DateOnly.ParseExact(week.EndISO, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var weekEnded = true;
        for (var d = day.AddDays(1); d <= end; d = d.AddDays(1))
            if (await IsSchoolDayAsync(db, d, ct)) { weekEnded = false; break; }

        var pairs = trackWeek.GroupBy(t => (t.GroupId, t.SubjectId)).ToList();
        if (pairs.Count == 0) return ([], weekEnded);
        var groupIds = pairs.Select(p => Guid.Parse(p.Key.GroupId)).Distinct().ToList();
        var tests = await db.InterimTests.AsNoTracking()
            .Where(t => groupIds.Contains(t.GroupId) && t.BlockGroupId == null && t.Date >= start && t.Date <= end)
            .Select(t => new { t.GroupId, t.SubjectId, t.Date }).ToListAsync(ct);

        var rows = pairs.Select(p =>
            {
                var taken = tests.Where(t => t.GroupId.ToString() == p.Key.GroupId && t.SubjectId == p.Key.SubjectId)
                    .Select(t => t.Date).OrderBy(d => d).ToList();
                var teachers = p.Select(t => t.TeacherId).Where(teacherName.ContainsKey).Distinct()
                    .Select(t => teacherName[t]).Order(StringComparer.Ordinal).ToList();
                return new DailyInterim(teachers.Count == 0 ? "Biriktirilmagan" : string.Join(", ", teachers),
                    owners[p.Key.GroupId].Name, subjectName(p.Key.SubjectId),
                    taken.Count == 0 ? null : string.Join(", ", taken.Select(d => d.ToString("dd.MM", CultureInfo.InvariantCulture))));
            })
            .OrderBy(r => r.TakenOn is null ? 0 : 1).ThenBy(r => r.Group, StringComparer.Ordinal).ThenBy(r => r.Subject, StringComparer.Ordinal)
            .ToList();
        return (rows, weekEnded);
    }
}
