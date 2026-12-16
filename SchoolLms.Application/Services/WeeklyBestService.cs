using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  "Haftaning eng namunali o'quvchisi" (client, 2026-12-10): "sinf rahbarlari o'quvchilar ro'yxatini menga
//  berishadi (bir yo'la ko'rib tasdiqlashim uchun). Uni umumiylashtirib men ro'yxatni kirgizsam, sen avtomatik
//  ota-onalarga (tasdig'im bilan) yuborishing kerak."
//
//  So: a week's list — one pupil per class, and from 2026-12-16 one per yo'nalish where classes study in
//  yo'nalishlar (BestPupilLists) — is entered as a draft, every yorliq can be looked at, and one approval sends
//  them all. A sent row is final (it went to a family); a draft row can be changed or removed.
// ===========================================================================

public sealed record WeeklyBestWeekDto(
    string WeekStart, string WeekLabel, bool RuleEnabled, List<WeeklyBestRowDto> Rows);

public sealed class WeeklyBestService(IAppDbContext db, AchievementMessenger messenger)
{
    /// <summary>The Monday of <paramref name="day"/>'s week.</summary>
    public static DateOnly WeekOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>"08.12–13.12.2026" — Monday to Saturday.</summary>
    public static string WeekLabel(DateOnly monday) =>
        $"{monday.ToString("dd.MM", CultureInfo.InvariantCulture)}–{monday.AddDays(5).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}";

    /// <summary>Every class and yo'nalish with its pupil for the week, if one is entered.</summary>
    public async Task<WeeklyBestWeekDto> WeekAsync(DateOnly monday, CancellationToken ct = default)
    {
        var entered = (await (from w in db.WeeklyBestPupils.AsNoTracking()
                              join s in db.Students.AsNoTracking() on w.StudentId equals s.Id
                              where w.WeekStart == monday
                              select new { w, s.FullName }).ToListAsync(ct))
            .Select(r => ((IBestPupilRow)r.w, r.FullName)).ToList();
        var enabled = await db.AutoMessageRules.AsNoTracking()
            .AnyAsync(r => r.Key == AutoMessageKind.WeeklyBest && r.Enabled, ct);
        return new WeeklyBestWeekDto(monday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), WeekLabel(monday), enabled,
            await BestPupilLists.RowsAsync(db, entered, ct));
    }

    /// <summary>
    /// Puts <paramref name="studentId"/> as the pupil of the week of class <paramref name="className"/> — or, with
    /// <paramref name="groupId"/>, of that yo'nalish (null student — clears it). Error — Uzbek.
    /// </summary>
    /// <param name="rowId">A yo'nalish row already entered (to change or clear); null — a new one, up to three.</param>
    public async Task<string?> SetAsync(DateOnly monday, string className, string? studentId, string userId,
        Guid? groupId = null, Guid? rowId = null, CancellationToken ct = default)
    {
        className = (className ?? "").Trim();
        if (groupId is null && className.Length == 0) return "Sinfni tanlang";
        var row = groupId is null
            ? await db.WeeklyBestPupils.FirstOrDefaultAsync(w => w.WeekStart == monday && w.TrackGroupId == null && w.ClassName == className, ct)
            : rowId is null ? null
            : await db.WeeklyBestPupils.FirstOrDefaultAsync(w => w.Id == rowId && w.WeekStart == monday && w.TrackGroupId == groupId, ct);
        if (groupId is not null && rowId is not null && row is null) return "Qator topilmadi — sahifani yangilang";
        // A sent row says so first (below).
        if (groupId is not null && row?.ApprovedAt is null && !string.IsNullOrWhiteSpace(studentId))
        {
            var others = await db.WeeklyBestPupils.AsNoTracking()
                .Where(w => w.WeekStart == monday && w.TrackGroupId == groupId && w.Id != rowId)
                .Select(w => w.StudentId).ToListAsync(ct);
            if (others.Contains(studentId)) return "Bu o'quvchi bu yo'nalishda allaqachon tanlangan";
            if (row is null && others.Count >= BestPupilLists.PerTrack)
                return $"Bitta yo'nalishdan ko'pi bilan {BestPupilLists.PerTrack} ta o'quvchi";
        }
        if (row?.ApprovedAt is not null)
            return groupId is null ? "Bu sinf yorlig'i allaqachon yuborilgan — o'zgartirib bo'lmaydi"
                                   : "Bu yo'nalish yorlig'i allaqachon yuborilgan — o'zgartirib bo'lmaydi";

        if (string.IsNullOrWhiteSpace(studentId))
        {
            if (row is not null) db.WeeklyBestPupils.Remove(row);
            await db.SaveChangesAsync(ct);
            return null;
        }
        var (error, cls) = await BestPupilLists.CheckAsync(db, className, groupId, studentId, ct);
        if (error is not null) return error;

        if (row is null)
            db.WeeklyBestPupils.Add(new WeeklyBestPupil
            {
                WeekStart = monday, ClassName = cls, TrackGroupId = groupId, StudentId = studentId,
                CreatedBy = userId, CreatedAt = AppClock.NowInstant,
            });
        else
        {
            row.StudentId = studentId;
            row.ClassName = cls;
        }
        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>The row's yorliq as it is (sent) or would be (today, a draft) — PNG; null — no such row.</summary>
    public async Task<byte[]?> YorliqAsync(Guid id, CancellationToken ct = default)
    {
        var r = await (from w in db.WeeklyBestPupils.AsNoTracking()
                       join s in db.Students.AsNoTracking() on w.StudentId equals s.Id
                       where w.Id == id
                       select new { w.ClassName, w.YorliqDate, s.FullName }).FirstOrDefaultAsync(ct);
        return r is null ? null : FaxriyYorliqDocument.Png(r.FullName, r.ClassName, r.YorliqDate ?? AppClock.Today);
    }

    /// <summary>Approves the week's drafts and sends each pupil's parents the yorliq with the rule's text.</summary>
    public async Task<WeeklyBestApproveResult> ApproveAsync(DateOnly monday, string userId, CancellationToken ct = default)
    {
        if (!await db.AutoMessageRules.AsNoTracking().AnyAsync(r => r.Key == AutoMessageKind.WeeklyBest && r.Enabled, ct))
            return new(0, 0, 0, 0,
                $"«{AchievementMessenger.TitleOf(AutoMessageKind.WeeklyBest)}» xabari o'chiq — Xabarlar → Avto-xabarlar bo'limida yoqing.");
        var drafts = await (from w in db.WeeklyBestPupils
                            join s in db.Students on w.StudentId equals s.Id
                            where w.WeekStart == monday && w.ApprovedAt == null
                            orderby w.ClassName
                            select new { Row = w, s.FullName }).ToListAsync(ct);
        if (drafts.Count == 0) return new(0, 0, 0, 0, "Tasdiqlanadigan o'quvchi yo'q — avval ro'yxatni kiriting.");

        var today = AppClock.Today;
        var tracks = await BestPupilLists.TrackNamesAsync(db, drafts.Select(d => d.Row.TrackGroupId), ct);
        int sent = 0, failed = 0, none = 0;
        foreach (var d in drafts)
        {
            // Marked first, so a second click (or a crash midway) never sends the same yorliq twice.
            d.Row.ApprovedBy = userId;
            d.Row.ApprovedAt = AppClock.NowInstant;
            d.Row.YorliqDate = today;
            await db.SaveChangesAsync(ct);

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["{hafta}"] = WeekLabel(monday),
                ["{sinf}"] = BestPupilLists.SinfOf(d.Row.ClassName, d.Row.TrackGroupId, tracks),
            };
            var png = FaxriyYorliqDocument.Png(d.FullName, d.Row.ClassName, today);
            var file = new AchievementFile(png, $"faxriy-yorliq-{d.Row.ClassName}.png", "image/png");
            var r = await messenger.SendAsync(AutoMessageKind.WeeklyBest, d.Row.StudentId, values, file, d.Row.Id.ToString(), userId, ct);
            d.Row.Sent = r.Sent;
            d.Row.Failed = r.Failed + (r.Error is null ? 0 : 1);
            d.Row.NoTelegram = r.NoTelegram;
            await db.SaveChangesAsync(ct);
            sent += r.Sent; failed += d.Row.Failed; none += r.NoTelegram;
        }
        return new(drafts.Count, sent, failed, none, null);
    }
}
