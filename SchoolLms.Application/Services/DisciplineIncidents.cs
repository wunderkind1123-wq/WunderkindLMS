using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Application.Dtos;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  Xulq-atvor — the rules the teacher side needs (docs/modules/behaviour.md, 2026-10-15).
//
//  WHO MAY RECORD AN INCIDENT FOR A PUPIL
//  --------------------------------------
//  A teacher reaches a pupil when they reach the pupil's class (homeroom or any lesson there) or one
//  of the pupil's active study groups (attached or a lesson there) — TeacherOwnerAccess.ReachesAsync,
//  the rule that already decides whose roster a teacher sees — or when they cover a lesson of that
//  class or group TODAY (a substitute records what happens in the lesson they take, not later).
//
//  THE SCORE
//  ---------
//  100 + manual points + attendance-reason points once per pupil, day and reason
//  (AttendanceDisciplineDays) — the same number as Ballar nazorati, the profile and the portal.
//  Only entries on or after SchoolMeta.DisciplineScoreSince count (ScoreSinceAsync) — the school
//  restarts the count for a new year without deleting the history.
// ===========================================================================

/// <summary>Score totals and teacher reach for behaviour incidents.</summary>
public static class DisciplineIncidents
{
    /// <summary>Every pupil starts here (DisciplinePoint, DisciplineController).</summary>
    public const int BaseScore = 100;

    /// <summary>A teacher outside their pupils (403 body).</summary>
    public const string NotYourPupilMessage = "Bu o'quvchi sizning sinf yoki guruhingizda emas.";

    /// <summary>Today in the ISO prefix form of <see cref="DisciplinePoint.CreatedAt"/>.</summary>
    public static string TodayIso => AppClock.Today.ToString("yyyy-MM-dd");

    /// <summary>
    /// The day the score counts from (<see cref="SchoolMeta.DisciplineScoreSince"/>, "yyyy-MM-dd"), or
    /// <c>null</c> for the whole history. Manual points compare on <c>CreatedAt</c>, attendance marks on
    /// <c>Date</c> — both ISO text, so a plain ordinal "&gt;=" is the day boundary.
    /// </summary>
    public static async Task<string?> ScoreSinceAsync(IAppDbContext db, CancellationToken ct = default)
    {
        var since = await db.SchoolMeta.AsNoTracking().Select(m => m.DisciplineScoreSince).FirstOrDefaultAsync(ct);
        return DateOnly.TryParseExact(since, "yyyy-MM-dd", out _) ? since : null;
    }

    /// <summary>True when an entry dated <paramref name="isoDate"/> moves the score.</summary>
    public static bool Counts(string isoDate, string? since)
        => since is null || string.CompareOrdinal(isoDate, since) >= 0;

    /// <summary>
    /// Plus and minus per pupil (manual entries and attendance-reason days). Pupils without any
    /// entry are absent from the dictionary — read with <c>GetValueOrDefault</c>.
    /// </summary>
    public static async Task<Dictionary<string, (int Plus, int Minus)>> TotalsAsync(
        IAppDbContext db, IReadOnlyCollection<string> studentIds, CancellationToken ct = default)
    {
        var result = new Dictionary<string, (int Plus, int Minus)>(StringComparer.Ordinal);
        if (studentIds.Count == 0) return result;

        void Apply(string id, int points)
        {
            var (plus, minus) = result.GetValueOrDefault(id);
            if (points > 0) plus += points;
            else if (points < 0) minus -= points;
            result[id] = (plus, minus);
        }

        var since = await ScoreSinceAsync(db, ct);
        var manual = await db.DisciplinePoints.AsNoTracking()
            .Where(p => studentIds.Contains(p.StudentId) && (since == null || string.Compare(p.CreatedAt, since) >= 0))
            .Select(p => new { p.StudentId, p.Points })
            .ToListAsync(ct);
        foreach (var m in manual) Apply(m.StudentId, m.Points);

        var reasonPoints = await db.AbsenceReasons.AsNoTracking()
            .Where(r => r.Points != 0)
            .ToDictionaryAsync(r => r.Id, r => r.Points, ct);
        if (reasonPoints.Count > 0)
        {
            var marks = await db.JournalEntries.AsNoTracking()
                .Where(e => studentIds.Contains(e.StudentId) && e.ReasonId != null
                    && (since == null || string.Compare(e.Date, since) >= 0))
                .Select(e => new AttendanceDisciplineDays.Mark(e.Id, e.StudentId, e.Date, e.ReasonId!))
                .ToListAsync(ct);
            foreach (var d in AttendanceDisciplineDays.Collapse(marks))
                if (reasonPoints.TryGetValue(d.ReasonId, out var pts)) Apply(d.StudentId, pts);
        }

        return result;
    }

    /// <summary>
    /// The subject an entry is tagged with: (id, name snapshot) of an existing subject, or (null, null)
    /// for a blank / unknown id — the entry then reads as "umumiy".
    /// </summary>
    public static async Task<(string? Id, string? Name)> SubjectAsync(
        IAppDbContext db, string? subjectId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(subjectId)) return (null, null);
        var name = await db.Subjects.AsNoTracking().Where(s => s.Id == subjectId)
            .Select(s => s.Name).FirstOrDefaultAsync(ct);
        return name is null ? (null, null) : (subjectId, name);
    }

    /// <summary>
    /// One pupil's score and its whole history, newest first: manual entries and attendance-reason days,
    /// only those that add up to the score (<see cref="ScoreSinceAsync"/>). The parent's cabinet and the
    /// homeroom teacher read this same list.
    /// </summary>
    public static async Task<StudentDisciplineDto> HistoryAsync(
        IAppDbContext db, string studentId, CancellationToken ct = default)
    {
        var since = await ScoreSinceAsync(db, ct);
        var manual = await db.DisciplinePoints.AsNoTracking()
            .Where(p => p.StudentId == studentId && (since == null || string.Compare(p.CreatedAt, since) >= 0))
            .ToListAsync(ct);
        var reasonNames = await db.DisciplineReasons.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name, ct);
        var absenceReasons = await db.AbsenceReasons.AsNoTracking()
            .ToDictionaryAsync(r => r.Id, r => new { r.Name, r.Points }, ct);

        var items = manual.Select(p => new DisciplinePointDto(
            p.Id, p.StudentId,
            string.IsNullOrEmpty(p.ReasonName) ? reasonNames.GetValueOrDefault(p.ReasonId, "—") : p.ReasonName,
            p.Points, p.Note, p.CreatedAt, p.CreatedBy, "manual", SubjectName: p.SubjectName)).ToList();

        // One day + one reason = one incident (AttendanceDisciplineDays): 7 missed lessons still count once.
        var marks = await db.JournalEntries.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.ReasonId != null && (since == null || string.Compare(e.Date, since) >= 0))
            .Select(e => new AttendanceDisciplineDays.Mark(e.Id, e.StudentId, e.Date, e.ReasonId!))
            .ToListAsync(ct);
        foreach (var d in AttendanceDisciplineDays.Collapse(marks))
        {
            if (!absenceReasons.TryGetValue(d.ReasonId, out var r) || r.Points == 0) continue;
            items.Add(new DisciplinePointDto(
                d.Id, studentId, r.Name, r.Points, AttendanceDisciplineDays.Note(d.Lessons), d.Date, "", "attendance"));
        }

        var plus = items.Where(i => i.Points > 0).Sum(i => i.Points);
        var minus = items.Where(i => i.Points < 0).Sum(i => -i.Points);
        return new StudentDisciplineDto(
            BaseScore + plus - minus, plus, minus,
            [.. items.OrderByDescending(i => i.CreatedAt, StringComparer.Ordinal)]);
    }

    /// <summary>Sum of today's manual points per pupil (every author).</summary>
    public static async Task<Dictionary<string, int>> TodayAsync(
        IAppDbContext db, IReadOnlyCollection<string> studentIds, CancellationToken ct = default)
    {
        if (studentIds.Count == 0) return new(StringComparer.Ordinal);
        var today = TodayIso;
        var rows = await db.DisciplinePoints.AsNoTracking()
            .Where(p => studentIds.Contains(p.StudentId) && p.CreatedAt.StartsWith(today))
            .Select(p => new { p.StudentId, p.Points })
            .ToListAsync(ct);
        return rows.GroupBy(r => r.StudentId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Points), StringComparer.Ordinal);
    }

    /// <summary>
    /// May this teacher record an incident for this pupil? See the file header: the pupil's class or an
    /// active group of theirs the teacher reaches, or a lesson of theirs the teacher covers today.
    /// </summary>
    public static async Task<bool> TeacherReachesAsync(
        IAppDbContext db, Teacher teacher, Student student, CancellationToken ct = default)
    {
        var owners = new List<string>();
        if (!string.IsNullOrWhiteSpace(student.ClassName))
        {
            var classId = await db.Classes.AsNoTracking()
                .Where(c => c.Name == student.ClassName).Select(c => c.Id).FirstOrDefaultAsync(ct);
            if (classId is not null) owners.Add(classId);
        }
        owners.AddRange((await db.StudyGroupMembers.AsNoTracking()
                .Where(m => m.StudentId == student.Id && m.LeftOn == null)
                .Select(m => m.GroupId).ToListAsync(ct))
            .Select(g => g.ToString()));

        foreach (var ownerId in owners)
            if (await TeacherOwnerAccess.ReachesAsync(db, teacher, ownerId, ct)) return true;

        if (owners.Count == 0) return false;
        var today = AppClock.Today;
        return await db.LessonSubstitutions.AsNoTracking().AnyAsync(s =>
            s.CancelledAt == null && s.SubstituteTeacherId == teacher.Id
            && owners.Contains(s.OwnerId) && s.Date == today, ct);
    }

    /// <summary>The refusal when a periodic reason was already given in its window.</summary>
    public static string PeriodTakenMessage(DisciplineReason reason) =>
        $"«{reason.Name}» sababi bilan bu o'quvchiga {DisciplinePeriod.Label(reason.Period)} ball qo'yilgan.";

    /// <summary>
    /// Pupils who already have an entry with this reason in the window of <paramref name="day"/>
    /// (<see cref="DisciplineReason.Period"/>). Empty for a reason without a period.
    /// <paramref name="exceptPointId"/> — the entry being edited, which does not block itself.
    /// </summary>
    public static async Task<HashSet<string>> PeriodTakenAsync(
        IAppDbContext db, DisciplineReason reason, IReadOnlyCollection<string> studentIds,
        DateOnly day, string? exceptPointId = null, CancellationToken ct = default)
    {
        var window = DisciplinePeriod.Window(reason.Period, day);
        if (window is null || studentIds.Count == 0) return new(StringComparer.Ordinal);
        // CreatedAt is ISO in school time, so the date prefix compares as text.
        var from = window.Value.From.ToString("yyyy-MM-dd");
        var until = window.Value.Until.ToString("yyyy-MM-dd");
        var taken = await db.DisciplinePoints.AsNoTracking()
            .Where(p => p.ReasonId == reason.Id && studentIds.Contains(p.StudentId)
                && string.Compare(p.CreatedAt, from) >= 0 && string.Compare(p.CreatedAt, until) < 0
                && (exceptPointId == null || p.Id != exceptPointId))
            .Select(p => p.StudentId).Distinct().ToListAsync(ct);
        return taken.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Of these reasons, the ones this pupil cannot be given again in the current window — the teacher
    /// sheet greys them out.
    /// </summary>
    public static async Task<List<string>> TakenReasonIdsAsync(
        IAppDbContext db, string studentId, IEnumerable<DisciplineReason> reasons, CancellationToken ct = default)
    {
        var result = new List<string>();
        foreach (var r in reasons.Where(r => r.Period != DisciplinePeriod.None))
            if ((await PeriodTakenAsync(db, r, [studentId], AppClock.Today, ct: ct)).Count > 0) result.Add(r.Id);
        return result;
    }

    // ----- No double entries (client, 2026-12-22) -----

    /// <summary>
    /// The lesson an entry belongs to, or null when the request does not name one. The date is the lesson's:
    /// the lesson screen records behaviour for today's lessons only, at whatever hour it is typed in.
    /// </summary>
    public static string? LessonKey(string? ownerId, string? subjectId, int? period, DateOnly date) =>
        string.IsNullOrWhiteSpace(ownerId) || string.IsNullOrWhiteSpace(subjectId) || period is not > 0
        || ownerId.Length > 64 || subjectId.Length > 64
            ? null
            : $"{ownerId}|{subjectId}|{date:yyyy-MM-dd}|{period}";

    /// <summary>
    /// The key of an entry from an app opened before the lesson rule: it sends no lesson number, so the
    /// teacher's whole day in the class and subject counts as one lesson (number 0) until the app is reopened.
    /// </summary>
    public static string OldAppKey(string? ownerId, string? subjectId, DateOnly date, string userId)
    {
        static string Part(string? id) => string.IsNullOrWhiteSpace(id) || id.Length > 60 ? "-" : id;
        return $"{Part(ownerId)}|{Part(subjectId)}|{date:yyyy-MM-dd}|0|{Part(userId)}"; // fits the column (200)
    }

    /// <summary>Did this teacher already give the pupil the reason in the subject today (entries of any app version)?</summary>
    public static async Task<bool> GivenTodayAsync(
        IAppDbContext db, string reasonId, string? subjectId, string studentId, string userId, CancellationToken ct = default)
    {
        var today = TodayIso;
        var subject = string.IsNullOrWhiteSpace(subjectId) ? null : subjectId;
        return await db.DisciplinePoints.AsNoTracking().AnyAsync(p => p.StudentId == studentId && p.ReasonId == reasonId
            && p.SubjectId == subject && p.CreatedByUserId == userId && p.CreatedAt.StartsWith(today), ct);
    }

    /// <summary>The refusal an old app shows: the entry exists, and a second lesson needs the new version.</summary>
    public static string OldAppMessage(DisciplineReason reason) =>
        $"Bugun shu fandan «{reason.Name}» sababi bilan bu o'quvchiga ball qo'ygansiz. Boshqa dars uchun bo'lsa, ilovani yopib, qayta oching.";

    /// <summary>The refusal when the reason was already given to the pupil in this lesson.</summary>
    public static string LessonTakenMessage(DisciplineReason reason) =>
        $"Bu darsda «{reason.Name}» sababi bilan bu o'quvchiga ball qo'yilgan.";

    /// <summary>The form's number as stored: null when missing or not one of ours (too long).</summary>
    public static string? CleanRequestKey(string? key) =>
        string.IsNullOrWhiteSpace(key) || key.Trim().Length > 64 ? null : key.Trim();

    /// <summary>What this user already saved with this request number and reason (a retry finds its own entries).</summary>
    public static async Task<List<DisciplinePoint>> SavedByRequestAsync(
        IAppDbContext db, string? requestKey, string reasonId, string userId, CancellationToken ct = default) =>
        requestKey is null || userId.Length == 0
            ? []
            : await db.DisciplinePoints.AsNoTracking()
                .Where(p => p.RequestKey == requestKey && p.ReasonId == reasonId && p.CreatedByUserId == userId)
                .ToListAsync(ct);

    /// <summary>How long after an entry the office is asked before giving the very same points again.</summary>
    public const int RepeatMinutes = 2;

    /// <summary>Did anyone give one of these pupils the same reason (and subject) in the last <see cref="RepeatMinutes"/>?</summary>
    public static async Task<bool> GivenJustNowAsync(
        IAppDbContext db, string reasonId, string? subjectId, IReadOnlyCollection<string> studentIds, CancellationToken ct = default)
    {
        // CreatedAt is ISO in school time, so it compares as text.
        var since = AppClock.Now.AddMinutes(-RepeatMinutes).ToString("yyyy-MM-ddTHH:mm:ss");
        var subject = string.IsNullOrWhiteSpace(subjectId) ? null : subjectId;
        return await db.DisciplinePoints.AsNoTracking().AnyAsync(p => p.ReasonId == reasonId && p.SubjectId == subject
            && p.SourceKey == null && studentIds.Contains(p.StudentId) && string.Compare(p.CreatedAt, since) >= 0, ct);
    }

    /// <summary>A unique index refused the save: the same entry was written a moment earlier.</summary>
    public static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is System.Data.Common.DbException { SqlState: "23505" };

    /// <summary>A teacher takes back only their own entry, and only on the day it was made.</summary>
    public static bool TeacherMayDelete(DisciplinePoint point, string userId) =>
        !string.IsNullOrEmpty(userId) && point.CreatedByUserId == userId
        && point.CreatedAt.StartsWith(TodayIso, StringComparison.Ordinal);
}
