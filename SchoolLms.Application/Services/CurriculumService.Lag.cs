using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  Ish reja — ustozlar kesimida (kunlik hisobot, 2026-12-01: "qaysi ustozlar rejadan orqada,
//  qaysilari hali ish rejasi mavjud emas"). ReportAsync bilan bir xil hisob (ProgressOf, OwnersOf),
//  faqat qatorlar ustozga bog'lanadi: ustoz rejasi — o'sha ustoz; umumiy reja — jadvalda shu sinfda
//  shu fanni beradigan ustoz(lar).
// ===========================================================================

/// <summary>Rejadan orqada qolgan bitta (ustoz, sinf/guruh, fan).</summary>
/// <param name="Delta">O'tilgan − kutilgan mavzular (manfiy).</param>
public sealed record CurriculumTeacherLag(
    string TeacherId, string TeacherName, string OwnerName, string SubjectName, int Passed, int Expected, int Delta);

/// <summary>Jadvalda darsi bor, lekin ish rejasi yo'q (ustoz, fan) — sinf/guruhlari bilan.</summary>
public sealed record CurriculumTeacherMissing(string TeacherId, string TeacherName, string SubjectName, List<string> Owners);

public static partial class CurriculumService
{
    public static async Task<(List<CurriculumTeacherLag> Lags, List<CurriculumTeacherMissing> Missing)> TeacherStatusAsync(
        IAppDbContext db, CancellationToken ct)
    {
        var today = AppClock.Today;
        var plans = await db.CurriculumPlans.AsNoTracking().Include(p => p.Topics).ToListAsync(ct);
        var subjects = await db.Subjects.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var teacherNames = await db.Teachers.AsNoTracking().Where(t => !t.IsArchived)
            .ToDictionaryAsync(t => t.Id, t => t.FullName, ct);
        var w = await WorldAsync(db, ct);
        var cal = await CalendarAsync(db, ct);
        var allIds = plans.SelectMany(p => p.Topics).Select(t => t.Id).ToList();
        var marksByOwner = (await db.CurriculumProgress.AsNoTracking().Where(p => allIds.Contains(p.TopicId)).ToListAsync(ct))
            .ToLookup(m => (m.OwnerKind, m.OwnerId));

        IEnumerable<string> TeachersOf(string kind, string ownerId, string subjectId) =>
            w.TeachersOf.TryGetValue((kind, ownerId, subjectId), out var set) ? set : [];

        var lags = new List<CurriculumTeacherLag>();
        var covered = new HashSet<(string, string, string)>();
        foreach (var plan in plans)
        {
            var topics = plan.Topics.OrderBy(t => t.Order).ToList();
            var planned = PlannedDates(topics, cal);
            var topicSet = topics.Select(t => t.Id).ToHashSet();
            foreach (var o in OwnersOf(plan, w))
            {
                covered.Add((o.Kind, o.Id, plan.SubjectId));
                var mine = marksByOwner[(o.Kind, o.Id)].Where(m => topicSet.Contains(m.TopicId)).ToList();
                var p = ProgressOf(topics, planned, mine, cal, today);
                if (p.Delta is not { } delta || delta >= 0 || p.Expected is not { } expected) continue;
                var teachers = plan.TeacherId is { } own ? [own] : TeachersOf(o.Kind, o.Id, plan.SubjectId);
                foreach (var t in teachers.Where(teacherNames.ContainsKey))
                    lags.Add(new CurriculumTeacherLag(t, teacherNames[t], o.Name,
                        subjects.GetValueOrDefault(plan.SubjectId) ?? "—", expected + delta, expected, delta));
            }
        }

        var missing = new Dictionary<(string Teacher, string Subject), List<string>>();
        foreach (var (kind, ownerId, subjectId) in w.Taught)
        {
            if (covered.Contains((kind, ownerId, subjectId))) continue;
            var name = kind == LessonOwnerKind.Class
                ? w.Classes.FirstOrDefault(c => c.Id == ownerId)?.Name
                : w.Groups.FirstOrDefault(g => g.Id.ToString() == ownerId)?.Name;
            if (name is null) continue;
            foreach (var t in TeachersOf(kind, ownerId, subjectId).Where(teacherNames.ContainsKey))
            {
                if (!missing.TryGetValue((t, subjectId), out var list)) missing[(t, subjectId)] = list = [];
                if (!list.Contains(name)) list.Add(name);
            }
        }

        return (
            [.. lags.OrderBy(l => l.Delta).ThenBy(l => l.TeacherName, StringComparer.Ordinal)],
            [.. missing
                .Select(kv => new CurriculumTeacherMissing(kv.Key.Teacher, teacherNames[kv.Key.Teacher],
                    subjects.GetValueOrDefault(kv.Key.Subject) ?? "—", [.. kv.Value.Order(StringComparer.Ordinal)]))
                .OrderBy(m => m.TeacherName, StringComparer.Ordinal).ThenBy(m => m.SubjectName, StringComparer.Ordinal)]);
    }
}
