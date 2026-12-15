using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  "Oyning eng namunali o'quvchisi" (client, 2026-12-15): "huddi shunday yakunlangan oy uchun ham
//  qilmoqchimiz" — the weekly list's twin (WeeklyBestService): one pupil per class per month, entered as a
//  draft, every tashakkurnoma can be looked at, one approval sends them all. A sent row is final.
// ===========================================================================

public sealed record MonthlyBestMonthDto(
    string MonthStart, string MonthLabel, bool RuleEnabled, List<WeeklyBestRowDto> Rows);

public sealed class MonthlyBestService(IAppDbContext db, AchievementMessenger messenger)
{
    private static readonly string[] MonthNames =
    [
        "Yanvar", "Fevral", "Mart", "Aprel", "May", "Iyun",
        "Iyul", "Avgust", "Sentabr", "Oktabr", "Noyabr", "Dekabr",
    ];

    /// <summary>The first day of <paramref name="day"/>'s month.</summary>
    public static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>"Dekabr" — what {oy} becomes, as in the other monthly messages.</summary>
    public static string MonthName(DateOnly first) => MonthNames[first.Month - 1];

    /// <summary>"Dekabr 2026".</summary>
    public static string MonthLabel(DateOnly first) => $"{MonthName(first)} {first.Year}";

    /// <summary>Every active class (in grade order) with its pupil for the month, if one is entered.</summary>
    public async Task<MonthlyBestMonthDto> MonthAsync(DateOnly first, CancellationToken ct = default)
    {
        var classes = await db.Classes.AsNoTracking().Where(c => !c.IsArchived)
            .OrderBy(c => c.Grade).ThenBy(c => c.Name).Select(c => c.Name).ToListAsync(ct);
        var rows = await (from m in db.MonthlyBestPupils.AsNoTracking()
                          join s in db.Students.AsNoTracking() on m.StudentId equals s.Id
                          where m.MonthStart == first
                          select new { m, s.FullName }).ToListAsync(ct);
        var byClass = rows.ToDictionary(r => r.m.ClassName, StringComparer.OrdinalIgnoreCase);
        var list = new List<WeeklyBestRowDto>();
        foreach (var name in classes.Concat(rows.Select(r => r.m.ClassName)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (byClass.TryGetValue(name, out var r))
                list.Add(new WeeklyBestRowDto(r.m.Id, r.m.ClassName, r.m.StudentId, r.FullName, r.m.ApprovedAt is not null,
                    r.m.ApprovedAt is { } at ? AppClock.ToLocal(at).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) : null,
                    r.m.Sent, r.m.Failed, r.m.NoTelegram));
            else list.Add(new WeeklyBestRowDto(null, name, null, null, false, null, 0, 0, 0));
        }
        var enabled = await db.AutoMessageRules.AsNoTracking()
            .AnyAsync(r => r.Key == AutoMessageKind.MonthlyBest && r.Enabled, ct);
        return new MonthlyBestMonthDto(first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), MonthLabel(first), enabled, list);
    }

    /// <summary>Puts <paramref name="studentId"/> as the class's pupil of the month (null — clears it). Error — Uzbek.</summary>
    public async Task<string?> SetAsync(DateOnly first, string className, string? studentId, string userId, CancellationToken ct = default)
    {
        className = (className ?? "").Trim();
        if (className.Length == 0) return "Sinfni tanlang";
        var row = await db.MonthlyBestPupils.FirstOrDefaultAsync(m => m.MonthStart == first && m.ClassName == className, ct);
        if (row?.ApprovedAt is not null) return "Bu sinf tashakkurnomasi allaqachon yuborilgan — o'zgartirib bo'lmaydi";

        if (string.IsNullOrWhiteSpace(studentId))
        {
            if (row is not null) db.MonthlyBestPupils.Remove(row);
            await db.SaveChangesAsync(ct);
            return null;
        }
        var student = await db.Students.AsNoTracking().Where(s => s.Id == studentId)
            .Select(s => new { s.ClassName, s.IsArchived }).FirstOrDefaultAsync(ct);
        if (student is null || student.IsArchived) return "O'quvchi topilmadi";
        if (!string.Equals((student.ClassName ?? "").Trim(), className, StringComparison.OrdinalIgnoreCase))
            return $"O'quvchi {className} sinfida emas";

        if (row is null)
            db.MonthlyBestPupils.Add(new MonthlyBestPupil
            {
                MonthStart = first, ClassName = className, StudentId = studentId, CreatedBy = userId, CreatedAt = AppClock.NowInstant,
            });
        else row.StudentId = studentId;
        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>The row's tashakkurnoma as it is (sent) or would be (today, a draft) — PNG; null — no such row.</summary>
    public async Task<byte[]?> TashakkurnomaAsync(Guid id, CancellationToken ct = default)
    {
        var r = await (from m in db.MonthlyBestPupils.AsNoTracking()
                       join s in db.Students.AsNoTracking() on m.StudentId equals s.Id
                       where m.Id == id
                       select new { m.YorliqDate, s.FullName }).FirstOrDefaultAsync(ct);
        return r is null ? null : TashakkurnomaDocument.Png(r.FullName, r.YorliqDate ?? AppClock.Today);
    }

    /// <summary>Approves the month's drafts and sends each pupil's parents the tashakkurnoma with the rule's text.</summary>
    public async Task<WeeklyBestApproveResult> ApproveAsync(DateOnly first, string userId, CancellationToken ct = default)
    {
        if (!await db.AutoMessageRules.AsNoTracking().AnyAsync(r => r.Key == AutoMessageKind.MonthlyBest && r.Enabled, ct))
            return new(0, 0, 0, 0,
                $"«{AchievementMessenger.TitleOf(AutoMessageKind.MonthlyBest)}» xabari o'chiq — Xabarlar → Avto-xabarlar bo'limida yoqing.");
        var drafts = await (from m in db.MonthlyBestPupils
                            join s in db.Students on m.StudentId equals s.Id
                            where m.MonthStart == first && m.ApprovedAt == null
                            orderby m.ClassName
                            select new { Row = m, s.FullName }).ToListAsync(ct);
        if (drafts.Count == 0) return new(0, 0, 0, 0, "Tasdiqlanadigan o'quvchi yo'q — avval ro'yxatni kiriting.");

        var today = AppClock.Today;
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["{oy}"] = MonthName(first) };
        int sent = 0, failed = 0, none = 0;
        foreach (var d in drafts)
        {
            // Marked first, so a second click (or a crash midway) never sends the same tashakkurnoma twice.
            d.Row.ApprovedBy = userId;
            d.Row.ApprovedAt = AppClock.NowInstant;
            d.Row.YorliqDate = today;
            await db.SaveChangesAsync(ct);

            var png = TashakkurnomaDocument.Png(d.FullName, today);
            var file = new AchievementFile(png, $"tashakkurnoma-{d.Row.ClassName}.png", "image/png");
            var r = await messenger.SendAsync(AutoMessageKind.MonthlyBest, d.Row.StudentId, values, file, d.Row.Id.ToString(), userId, ct);
            d.Row.Sent = r.Sent;
            d.Row.Failed = r.Failed + (r.Error is null ? 0 : 1);
            d.Row.NoTelegram = r.NoTelegram;
            await db.SaveChangesAsync(ct);
            sent += r.Sent; failed += d.Row.Failed; none += r.NoTelegram;
        }
        return new(drafts.Count, sent, failed, none, null);
    }
}
