using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SchoolLms.Application.Abstractions;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  Achievement messages to one pupil's parents (client, 2026-12-10 — the management-approved
//  texts of 2026-12-03): a certificate, an olympiad result, the weekly best pupil.
//
//  A person sends them (the certificate screen, the weekly list's approval) — never the scheduler.
//  The text is the rule's (Avto-xabarlar → its card), so the school edits it without a code change;
//  a rule that is switched off sends nothing and says so. Every chat's outcome goes into the
//  automatic message log, as the payment receipt does (rule key, ref = what was sent about).
// ===========================================================================

/// <summary>A file sent with the message: a picture goes as a photo, anything else as a document.</summary>
public sealed record AchievementFile(byte[] Bytes, string FileName, string ContentType)
{
    public bool IsPhoto => ContentType is "image/jpeg" or "image/png" or "image/webp";
}

/// <summary>What one send did. <paramref name="Error"/> — nothing was sent, and why (Uzbek).</summary>
public sealed record AchievementSendResult(int Sent, int Failed, int NoTelegram, string? Error = null)
{
    public static AchievementSendResult Refused(string error) => new(0, 0, 0, error);
}

public sealed class AchievementMessenger(IAppDbContext db, TelegramService telegram, ILogger<AchievementMessenger> logger)
{
    /// <summary>
    /// Sends rule <paramref name="ruleKey"/>'s text to the parents of <paramref name="studentId"/>.
    /// <paramref name="values"/> — the rule's own tokens; {fish} {ism} {sinf} {sana} {ota_ona} are added here.
    /// </summary>
    /// <param name="refId">What it is about (the certificate's id, the weekly row's id) — the log's ref.</param>
    /// <param name="sentBy">users.id of the person who sent it.</param>
    public async Task<AchievementSendResult> SendAsync(
        string ruleKey, string studentId, Dictionary<string, string> values, AchievementFile? file,
        string refId, string sentBy, CancellationToken ct = default)
    {
        var rule = await db.AutoMessageRules.AsNoTracking().FirstOrDefaultAsync(r => r.Key == ruleKey, ct);
        if (rule is null || !rule.Enabled || string.IsNullOrWhiteSpace(rule.Text))
            return AchievementSendResult.Refused(
                $"«{TitleOf(ruleKey)}» xabari o'chiq — Xabarlar → Avto-xabarlar bo'limida yoqing.");
        if (!telegram.IsConfigured)
            return AchievementSendResult.Refused("Telegram boti sozlanmagan (Sozlamalar → Telegram).");

        var student = await db.Students.AsNoTracking().Where(s => s.Id == studentId)
            .Select(s => new { s.FullName, s.FirstName, s.ClassName, s.IsArchived }).FirstOrDefaultAsync(ct);
        if (student is null) return AchievementSendResult.Refused("O'quvchi topilmadi.");
        if (student.IsArchived) return AchievementSendResult.Refused("O'quvchi arxivda — xabar yuborilmaydi.");

        var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["{fish}"] = student.FullName,
            ["{ism}"] = AutoMessageService.FirstNameOf(student.FullName, student.FirstName),
            ["{sinf}"] = student.ClassName ?? "",
            ["{sana}"] = AppClock.Today.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
        };
        foreach (var (k, v) in values) all[k] = v;

        // Parents only (a teacher's row carries teacher_id) — as broadcasts and the receipt do.
        var chats = (await db.TelegramRegistrations.AsNoTracking()
                .Where(r => r.StudentId == studentId && r.TeacherId == null)
                .Select(r => new { r.ChatId, r.ParentName }).ToListAsync(ct))
            .DistinctBy(r => r.ChatId).ToList();

        var log = new List<AutoMessageLogEntry>();
        var now = AppClock.NowInstant;
        var period = AppClock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        AutoMessageLogEntry Row(long? chat, string status, string text, string? error, int attempts) => new()
        {
            RuleKey = ruleKey, Period = period, StudentId = studentId, ChatId = chat, RefId = refId,
            Status = status, Text = text, Error = error, Attempts = attempts, At = now,
            Source = AutoMessageSource.Manual, SentBy = sentBy,
        };

        if (chats.Count == 0)
        {
            log.Add(Row(null, BroadcastDelivery.NoTelegram, "", null, 0));
            await SaveLogAsync(log, ct);
            return new AchievementSendResult(0, 0, 1);
        }

        // One upload for the first chat; Telegram's file id for the rest.
        var photo = file is { IsPhoto: true } ? new TelegramPhoto(file.FileName, file.ContentType, file.Bytes) : null;
        int sent = 0, failed = 0;
        foreach (var chat in chats)
        {
            all["{ota_ona}"] = string.IsNullOrWhiteSpace(chat.ParentName) ? "Ota-ona" : chat.ParentName;
            var html = AutoMessageService.Render(rule.Text, all);
            using var refusal = TelegramErrors.Watch();
            bool ok;
            try
            {
                ok = (file, photo) switch
                {
                    (null, _) => await telegram.SendRichAsync(chat.ChatId, html, ct),
                    (_, not null) => await telegram.SendPhotosWithTextAsync(chat.ChatId, [photo], html, ct),
                    _ when TelegramHtml.ToPlain(html).Length <= TelegramService.CaptionLimit =>
                        await telegram.SendDocumentHtmlAsync(chat.ChatId, file!.Bytes, file.FileName, html, ct),
                    _ => await telegram.SendDocumentAsync(chat.ChatId, file!.Bytes, file.FileName, null, ct)
                         && await telegram.SendRichAsync(chat.ChatId, html, ct),
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Yutuq xabari ({Rule}) {Chat} chatiga yuborilmadi", ruleKey, chat.ChatId);
                ok = false;
            }
            if (ok) sent++; else failed++;
            log.Add(Row(chat.ChatId, ok ? BroadcastDelivery.Sent : BroadcastDelivery.Failed, html,
                ok ? null : refusal.Reason, 1));
        }
        await SaveLogAsync(log, ct);
        return new AchievementSendResult(sent, failed, 0);
    }

    /// <summary>A file under <c>uploads/</c> (<c>/uploads/…</c>, as UploadsController gives it) → its bytes; null — none or gone.</summary>
    public static async Task<AchievementFile?> LoadUploadAsync(IWebHostEnvironment? env, string? url, CancellationToken ct)
    {
        if (env is null || string.IsNullOrWhiteSpace(url) || !url.StartsWith("/uploads/", StringComparison.Ordinal)) return null;
        var name = Path.GetFileName(url);
        if (name.Length == 0 || name != url["/uploads/".Length..]) return null;   // no sub-folders, no "..".
        var path = Path.Combine(env.ContentRootPath, "uploads", name);
        if (!File.Exists(path)) return null;
        var type = Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream",
        };
        var bytes = await File.ReadAllBytesAsync(path, ct);
        // A photo over Telegram's limit goes as a document instead.
        if (type.StartsWith("image/", StringComparison.Ordinal) && bytes.LongLength > BroadcastImages.MaxBytes)
            type = "application/octet-stream";
        return new AchievementFile(bytes, name, type);
    }

    /// <summary>The rule's name as the Avto-xabarlar screen shows it.</summary>
    public static string TitleOf(string ruleKey) => ruleKey switch
    {
        AutoMessageKind.Certificate => "Sertifikat",
        AutoMessageKind.OlympiadStage => "Olimpiada g'olibi (bosqich)",
        AutoMessageKind.OlympiadOther => "Olimpiada g'olibi (boshqa olimpiada)",
        AutoMessageKind.WeeklyBest => "Haftaning namunali o'quvchisi",
        AutoMessageKind.MonthlyBest => "Oyning namunali o'quvchisi",
        _ => ruleKey,
    };

    /// <summary>The log never decides the send: a failure here is only written to the application log.</summary>
    private async Task SaveLogAsync(List<AutoMessageLogEntry> rows, CancellationToken ct)
    {
        try
        {
            db.AutoMessageLog.AddRange(rows);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            foreach (var row in rows) db.AutoMessageLog.Entry(row).State = EntityState.Detached;
            logger.LogWarning(ex, "Yutuq xabari jurnalga yozilmadi (xabar yuborilishiga ta'sir qilmaydi)");
        }
    }
}
