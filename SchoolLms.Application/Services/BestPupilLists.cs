using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  What the weekly and the monthly best pupils' lists share (client, 2026-12-16): "9-11 lar yo'nalish bo'lib
//  o'qishini hisobga olmabmiz … hozircha C variantni qilamiz" — a class fed by a yo'nalish (study_groups with
//  is_track; today 9-A … 11-B) gets no row of its own: each active yo'nalish gets one, its pupil chosen from the
//  yo'nalish's members, whatever their class. Every other class keeps its one row. Nothing names grade 9: a class
//  is split as soon as a yo'nalish lists it.
// ===========================================================================

/// <summary>A pupil a yo'nalish row can be given.</summary>
public sealed record BestPupilCandidateDto(string Id, string FullName, string ClassName);

/// <summary>
/// One row of the list. <paramref name="GroupId"/> — a yo'nalish row (<paramref name="Label"/> is its name,
/// <paramref name="ClassName"/> the chosen pupil's class); null — a class row (<paramref name="Label"/> = the class).
/// <paramref name="Candidates"/> — the yo'nalish's members; null on a class row (the screen lists the class).
/// </summary>
public sealed record WeeklyBestRowDto(
    Guid? Id, string ClassName, Guid? GroupId, string Label, string? StudentId, string? StudentName,
    bool Approved, string? ApprovedAt, int Sent, int Failed, int NoTelegram, List<BestPupilCandidateDto>? Candidates);

public sealed record WeeklyBestApproveResult(int Pupils, int Sent, int Failed, int NoTelegram, string? Error);

internal static class BestPupilLists
{
    private sealed record Track(Guid Id, string Name);

    /// <summary>A yo'nalish's pupils a week or a month: up to three (client, 2026-12-16 — "3 tagacha").</summary>
    public const int PerTrack = 3;

    /// <summary>The rows: classes no yo'nalish feeds (grade order), then each active yo'nalish (by name).</summary>
    public static async Task<List<WeeklyBestRowDto>> RowsAsync(
        IAppDbContext db, IReadOnlyList<(IBestPupilRow Row, string FullName)> entered, CancellationToken ct)
    {
        var tracks = await db.StudyGroups.AsNoTracking().Where(g => g.IsTrack && !g.IsArchived)
            .OrderBy(g => g.Name).Select(g => new Track(g.Id, g.Name)).ToListAsync(ct);
        var ids = tracks.Select(t => t.Id).ToList();
        var trackClassIds = await db.StudyGroupClasses.AsNoTracking()
            .Where(c => ids.Contains(c.GroupId)).Select(c => c.ClassId).Distinct().ToListAsync(ct);
        var classes = await db.Classes.AsNoTracking().Where(c => !c.IsArchived && !trackClassIds.Contains(c.Id))
            .OrderBy(c => c.Grade).ThenBy(c => c.Name).Select(c => c.Name).ToListAsync(ct);
        var members = await (from m in db.StudyGroupMembers.AsNoTracking()
                             join s in db.Students.AsNoTracking() on m.StudentId equals s.Id
                             where ids.Contains(m.GroupId) && m.LeftOn == null && !s.IsArchived
                             select new { m.GroupId, s.Id, s.FullName, s.ClassName }).ToListAsync(ct);
        var byGroup = members.GroupBy(m => m.GroupId).ToDictionary(g => g.Key, g => g.DistinctBy(x => x.Id)
            .OrderBy(x => GradeOf(x.ClassName)).ThenBy(x => x.ClassName).ThenBy(x => x.FullName)
            .Select(x => new BestPupilCandidateDto(x.Id, x.FullName, x.ClassName ?? "")).ToList());

        var list = new List<WeeklyBestRowDto>();
        var byClass = entered.Where(e => e.Row.TrackGroupId is null)
            .ToDictionary(e => e.Row.ClassName, StringComparer.OrdinalIgnoreCase);
        // A class entered before it was split (or since archived) still shows — its row may have been sent.
        foreach (var name in classes.Concat(byClass.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
            list.Add(byClass.TryGetValue(name, out var e)
                ? Dto(e.Row, e.FullName, name, null)
                : new WeeklyBestRowDto(null, name, null, name, null, null, false, null, 0, 0, 0, null));

        // Up to PerTrack pupils a yo'nalish (2026-12-16): its rows in the order entered, then one empty row to add
        // the next while there is room.
        var byTrack = entered.Where(e => e.Row.TrackGroupId is not null)
            .GroupBy(e => e.Row.TrackGroupId!.Value).ToDictionary(g => g.Key, g => g.OrderBy(e => e.Row.CreatedAt).ToList());
        foreach (var t in tracks)
        {
            var candidates = byGroup.GetValueOrDefault(t.Id) ?? [];
            var rows = byTrack.GetValueOrDefault(t.Id) ?? [];
            foreach (var e in rows) list.Add(Dto(e.Row, e.FullName, t.Name, candidates));
            if (rows.Count < PerTrack)
                list.Add(new WeeklyBestRowDto(null, "", t.Id, t.Name, null, null, false, null, 0, 0, 0, candidates));
        }
        // A yo'nalish archived since its rows were entered.
        var archived = byTrack.Keys.Except(ids).ToList();
        if (archived.Count > 0)
        {
            var names = await db.StudyGroups.AsNoTracking().Where(g => archived.Contains(g.Id))
                .ToDictionaryAsync(g => g.Id, g => g.Name, ct);
            foreach (var id in archived)
            foreach (var e in byTrack[id])
                list.Add(Dto(e.Row, e.FullName, names.GetValueOrDefault(id) ?? "Yo'nalish", []));
        }
        return list;
    }

    private static WeeklyBestRowDto Dto(IBestPupilRow r, string fullName, string label, List<BestPupilCandidateDto>? candidates) =>
        new(r.Id, r.ClassName, r.TrackGroupId, label, r.StudentId, fullName, r.ApprovedAt is not null,
            r.ApprovedAt is { } at ? AppClock.ToLocal(at).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) : null,
            r.Sent, r.Failed, r.NoTelegram, candidates);

    /// <summary>"10-A" → 10; no number — last.</summary>
    private static int GradeOf(string? className) =>
        int.TryParse(new string((className ?? "").TakeWhile(char.IsDigit).ToArray()), out var g) ? g : int.MaxValue;

    /// <summary>
    /// Whether <paramref name="studentId"/> may be the row's pupil. A yo'nalish row: an active member of that active
    /// yo'nalish. A class row: in that class. Returns the class to store (the pupil's own on a yo'nalish row).
    /// </summary>
    public static async Task<(string? Error, string ClassName)> CheckAsync(
        IAppDbContext db, string className, Guid? groupId, string studentId, CancellationToken ct)
    {
        var student = await db.Students.AsNoTracking().Where(s => s.Id == studentId)
            .Select(s => new { s.ClassName, s.IsArchived }).FirstOrDefaultAsync(ct);
        if (student is null || student.IsArchived) return ("O'quvchi topilmadi", "");
        var own = (student.ClassName ?? "").Trim();

        if (groupId is { } g)
        {
            if (!await db.StudyGroups.AsNoTracking().AnyAsync(x => x.Id == g && x.IsTrack && !x.IsArchived, ct))
                return ("Yo'nalish topilmadi", "");
            if (!await db.StudyGroupMembers.AsNoTracking().AnyAsync(m => m.GroupId == g && m.StudentId == studentId && m.LeftOn == null, ct))
                return ("O'quvchi bu yo'nalishda emas", "");
            return own.Length == 0 ? ("O'quvchining sinfi ko'rsatilmagan", "") : (null, own);
        }
        return string.Equals(own, className, StringComparison.OrdinalIgnoreCase)
            ? (null, className)
            : ($"O'quvchi {className} sinfida emas", "");
    }

    /// <summary>The yo'nalishlar's names, for {sinf} on their pupils' messages.</summary>
    public static async Task<Dictionary<Guid, string>> TrackNamesAsync(IAppDbContext db, IEnumerable<Guid?> ids, CancellationToken ct)
    {
        var list = ids.OfType<Guid>().Distinct().ToList();
        return list.Count == 0
            ? []
            : await db.StudyGroups.AsNoTracking().Where(g => list.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Name, ct);
    }

    /// <summary>
    /// {sinf} in the message: the class, and on a yo'nalish row the yo'nalish too — "9-A, Filologiya yo'nalishi"
    /// (client: the yorliq shows the class only, the message names the yo'nalish).
    /// </summary>
    public static string SinfOf(string className, Guid? groupId, Dictionary<Guid, string> trackNames) =>
        groupId is { } g && trackNames.TryGetValue(g, out var name) ? $"{className}, {name}" : className;
}
