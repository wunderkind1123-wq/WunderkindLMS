using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Dtos;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Infrastructure.Data;

namespace SchoolLms.Server.Controllers;

// ===========================================================================
//  Automatic Telegram messages to parents (docs/modules/auto-messages.md, 2026-10-13).
//
//    GET  /api/admin/auto-messages                    — the rules
//    GET  /api/admin/auto-messages/classes            — classes a template can be sent to
//    POST /api/admin/auto-messages                    — a new template (2026-10-26, audited)
//    PUT  /api/admin/auto-messages/{key}              — switch on/off, time, day, minimum, text,
//                                                       approval, cut-off, pictures; a template's
//                                                       name, schedule and classes (audited)
//    DELETE /api/admin/auto-messages/{key}            — delete a template (archived; audited)
//    POST /api/admin/auto-messages/{key}/preview      — who it would reach now, sample text (sends nothing)
//    GET  /api/admin/auto-messages/weekly-report/sample — one pupil's weekly report PDF (sends nothing)
//    GET  /api/admin/auto-messages/monthly-report/sample — one pupil's monthly report PDF (sends nothing)
//    GET  /api/admin/auto-messages/report-copy/recipients — chats the reports' staff copy reaches
//    GET  /api/admin/auto-messages/log                — the delivery log, newest first, ≤ 500 rows
//    GET  /api/admin/auto-messages/log/paged          — the same, paged, with pupil / run / source filters
//    GET  /api/admin/auto-messages/log/export         — the same as .xlsx
//    GET  /api/admin/auto-messages/runs               — runs (planned, waiting, sent, stopped)
//    GET  /api/admin/auto-messages/runs/{id}          — one run
//    POST /api/admin/auto-messages/runs/{id}/approve  — approve a waiting run and send it (audited)
//    POST /api/admin/auto-messages/runs/{id}/cancel   — stop a run (audited)
//    POST /api/admin/auto-messages/runs/{id}/exclude  — take one pupil out of a waiting run (audited)
//    GET  /api/admin/auto-messages/stats              — counts per rule × status × day
//
//  The same permission as broadcasts ("messages"): a rule reaches the same parents a broadcast does.
// ===========================================================================

[ApiController]
[Authorize]
[AdminPerm("messages")]
[Route("api/admin/auto-messages")]
public class AutoMessagesController(
    AppDbContext db, TelegramService telegram, AuditService audit, IWebHostEnvironment env, IConfiguration config) : ControllerBase
{
    private const int MaxTextLength = 3500;
    private const int MaxTitleLength = 100;
    private const int MaxLogRows = 500;
    private const int MaxPageSize = 200;
    private const int MaxExportRows = 10_000;
    private const int MaxRuns = 300;
    private const int MaxRangeDays = 366;

    private static readonly IReadOnlyDictionary<string, string> RuleTitles = new Dictionary<string, string>
    {
        [AutoMessageKind.Absence] = "Kelmaganlik xabari",
        [AutoMessageKind.Invoice] = "Yangi oylik hisob",
        [AutoMessageKind.Debt] = "Qarz eslatmasi",
        [AutoMessageKind.Birthday] = "Tug'ilgan kun tabrigi",
        [AutoMessageKind.Payment] = "To'lov qabul qilindi",
        [AutoMessageKind.WeeklyReport] = "Haftalik hisobot",
        [AutoMessageKind.MonthlyReport] = "Oylik hisobot",
        [AutoMessageKind.PaidOnTime] = "O'z vaqtida to'lov uchun rahmat",
        [AutoMessageKind.Certificate] = "Sertifikat",
        [AutoMessageKind.OlympiadStage] = "Olimpiada g'olibi (bosqich)",
        [AutoMessageKind.OlympiadOther] = "Olimpiada g'olibi (boshqa olimpiada)",
        [AutoMessageKind.WeeklyBest] = "Haftaning namunali o'quvchisi",
        [AutoMessageKind.MonthlyBest] = "Oyning namunali o'quvchisi",
    };

    private static readonly IReadOnlyDictionary<string, string> StatusTitles = new Dictionary<string, string>
    {
        [AutoMessageStatus.Scheduled] = "Rejalashtirilgan",
        [AutoMessageStatus.PendingApproval] = "Tasdiq kutmoqda",
        [BroadcastDelivery.Sent] = "Yuborildi",
        [BroadcastDelivery.Failed] = "Xatolik",
        [BroadcastDelivery.NoTelegram] = "Xatolik (Telegram yo'q)",
        [AutoMessageStatus.Cancelled] = "To'xtatilgan",
    };

    private AutoMessageService Service => new(db, telegram, env: env);

    /// <summary>
    /// The built-in rules in their order, then the templates staff created, oldest first. A deleted
    /// template is listed with <c>archived</c> so the history can still name it; the screen hides it.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<AutoMessageRuleDto>>> List(CancellationToken ct)
    {
        var rules = await db.AutoMessageRules.AsNoTracking().ToListAsync(ct);
        var editors = rules.Select(r => r.UpdatedBy).Where(id => id != null).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => editors.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var lastPeriods = rules.Where(r => r.LastPeriod != null).Select(r => new { r.Key, r.LastPeriod }).ToList();
        var counts = new Dictionary<(string, string), int>();
        foreach (var lp in lastPeriods)
        {
            var byStatus = await db.AutoMessageLog.AsNoTracking()
                .Where(l => l.RuleKey == lp.Key && l.Period == lp.LastPeriod)
                .GroupBy(l => l.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            foreach (var s in byStatus) counts[(lp.Key, s.Key)] = s.Count;
        }

        var builtIn = AutoMessageKind.All
            .Select(k => rules.FirstOrDefault(r => r.Key == k))
            .Where(r => r is not null)
            .Select(r => r!);
        var custom = rules.Where(r => AutoMessageKind.IsCustom(r.Key))
            .OrderBy(r => r.CreatedAt).ThenBy(r => r.Key, StringComparer.Ordinal);
        return builtIn.Concat(custom)
            .Select(r => Dto(r, names.GetValueOrDefault(r.UpdatedBy ?? ""),
                counts.GetValueOrDefault((r.Key, BroadcastDelivery.Sent)),
                counts.GetValueOrDefault((r.Key, BroadcastDelivery.Failed)),
                counts.GetValueOrDefault((r.Key, BroadcastDelivery.NoTelegram))))
            .ToList();
    }

    /// <summary>The classes a template can be sent to (not archived).</summary>
    [HttpGet("classes")]
    public async Task<ActionResult<List<AutoMessageClassDto>>> Classes(CancellationToken ct) =>
        await db.Classes.AsNoTracking().Where(c => !c.IsArchived)
            .OrderBy(c => c.Grade).ThenBy(c => c.Name)
            .Select(c => new AutoMessageClassDto(c.Id, c.Name, c.Grade))
            .ToListAsync(ct);

    /// <summary>
    /// A new template (2026-10-26): staff add an automatic message without a code change. It goes by
    /// the calendar only — once, daily, on chosen week days or monthly — and ships switched off.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<AutoMessageRuleDto>> Create(SaveAutoMessageRuleRequest req, CancellationToken ct)
    {
        string key;
        do key = AutoMessageKind.CustomPrefix + Guid.NewGuid().ToString("N")[..8];
        while (await db.AutoMessageRules.AnyAsync(r => r.Key == key, ct));

        var rule = new AutoMessageRule { Key = key, Schedule = AutoMessageSchedule.Daily, CreatedAt = AppClock.NowInstant };
        if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { message = "Shablon nomi kerak" });
        if (req.Schedule is null) return BadRequest(new { message = "Qachon yuborilishini tanlang" });
        var (error, images) = await CheckAsync(rule, req, ct);
        if (error is not null) return BadRequest(new { message = error });

        Apply(rule, req with { Enabled = false }, images);
        db.AutoMessageRules.Add(rule);
        audit.Record("AutoMessageRule", key, "create", $"Avtomatik xabar shabloni yaratildi: \"{rule.Title}\"", null, Snapshot(rule));
        await db.SaveChangesAsync(ct);

        var name = await db.Users.AsNoTracking().Where(u => u.Id == rule.UpdatedBy).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        return Dto(rule, name, 0, 0, 0);
    }

    [HttpPut("{key}")]
    public async Task<ActionResult<AutoMessageRuleDto>> Save(string key, SaveAutoMessageRuleRequest req, CancellationToken ct)
    {
        var rule = await db.AutoMessageRules.FirstOrDefaultAsync(r => r.Key == key && !r.IsArchived, ct);
        if (rule is null) return NotFound(new { message = "Qoida topilmadi" });
        var (error, images) = await CheckAsync(rule, req, ct);
        if (error is not null) return BadRequest(new { message = error });

        var before = Snapshot(rule);
        var switchedOff = rule.Enabled && !req.Enabled;
        Apply(rule, req, images);
        audit.Record("AutoMessageRule", key, "update",
            $"Avtomatik xabar \"{rule.Title ?? key}\": {(rule.Enabled ? "yoqilgan" : "o'chirilgan")}, {rule.SendTime}", before, Snapshot(rule));
        await db.SaveChangesAsync(ct);

        // Switching a rule off stops what it planned or is sending (the send loop re-reads the status).
        if (switchedOff) await Service.CancelOpenRunsAsync(key, rule.UpdatedBy ?? "", ct);

        var name = await db.Users.AsNoTracking().Where(u => u.Id == rule.UpdatedBy).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        return Dto(rule, name, 0, 0, 0);
    }

    /// <summary>
    /// Deletes a template staff created: it stops and never runs again, but its row stays (archived) so
    /// the history keeps its name. The built-in rules cannot be deleted — only switched off.
    /// </summary>
    [HttpDelete("{key}")]
    public async Task<IActionResult> Delete(string key, CancellationToken ct)
    {
        var rule = await db.AutoMessageRules.FirstOrDefaultAsync(r => r.Key == key && !r.IsArchived, ct);
        if (rule is null) return NotFound(new { message = "Qoida topilmadi" });
        if (!AutoMessageKind.IsCustom(key))
            return BadRequest(new { message = "Asosiy qoidani o'chirib bo'lmaydi — uni faqat o'chirib qo'yish mumkin" });

        var before = Snapshot(rule);
        rule.IsArchived = true;
        rule.Enabled = false;
        rule.UpdatedBy = CurrentUserId();
        rule.UpdatedAt = AppClock.NowInstant;
        audit.Record("AutoMessageRule", key, "delete", $"Avtomatik xabar shabloni o'chirildi: \"{rule.Title}\"", before, null);
        await db.SaveChangesAsync(ct);
        await Service.CancelOpenRunsAsync(key, rule.UpdatedBy, ct);
        return NoContent();
    }

    /// <summary>
    /// Checks a save (or a new template) against the rule as it would be after it. Returns the error
    /// message, or the cleaned pictures (null — unchanged).
    /// </summary>
    private async Task<(string? Error, List<string>? Images)> CheckAsync(
        AutoMessageRule rule, SaveAutoMessageRuleRequest req, CancellationToken ct)
    {
        var key = rule.Key;
        var custom = AutoMessageKind.IsCustom(key);
        var text = (req.Text ?? "").Trim();
        if (TelegramHtml.MarkupToPlain(text).Trim().Length == 0) return ("Xabar matni kerak", null);
        if (text.Length > MaxTextLength) return ($"Matn {MaxTextLength} belgidan oshmasin", null);
        if (!TimeOnly.TryParseExact(req.SendTime ?? "", "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return ("Vaqt SS:dd ko'rinishida bo'lsin (masalan 10:00)", null);
        var schedule = custom ? req.Schedule ?? rule.Schedule : null;
        var monthly = AutoMessageKind.IsMonthly(key) || schedule == AutoMessageSchedule.Monthly;
        if (monthly && req.DayOfMonth is < 1 or > 28) return ("Kun 1 dan 28 gacha bo'lsin", null);
        if (req.MinAmount < 0) return ("Eng kam summa manfiy bo'lmasin", null);
        var cutoff = string.IsNullOrWhiteSpace(req.CutoffTime) ? null : req.CutoffTime.Trim();
        if (cutoff is not null
            && !TimeOnly.TryParseExact(cutoff, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return ("Kesish vaqti SS:dd ko'rinishida bo'lsin (masalan 11:30)", null);

        if (custom)
        {
            var title = (req.Title ?? rule.Title ?? "").Trim();
            if (title.Length == 0) return ("Shablon nomi kerak", null);
            if (title.Length > MaxTitleLength) return ($"Nomi {MaxTitleLength} belgidan oshmasin", null);
            if (schedule is null || !AutoMessageSchedule.All.Contains(schedule)) return ("Qachon yuborilishini tanlang", null);
            if (schedule == AutoMessageSchedule.Once
                && !DateOnly.TryParseExact(req.SendDate ?? rule.SendDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                return ("Yuboriladigan kunni tanlang", null);
            var weekDays = req.WeekDays ?? rule.WeekDays;
            if (schedule == AutoMessageSchedule.Weekly && (weekDays.Count == 0 || weekDays.Any(d => d is < 1 or > 7)))
                return ("Haftaning kamida bitta kunini tanlang", null);
            // Who — as an announcement's "Kimga yuborish" (2026-10-26).
            var audience = AudienceOf(rule, req);
            if (!AutoMessageAudience.Values.Contains(audience)) return ("Kimga yuborilishini tanlang", null);
            switch (audience)
            {
                case AutoMessageAudience.Class:
                    var classIds = (req.ClassIds ?? rule.ClassIds).Distinct(StringComparer.Ordinal).ToList();
                    if (classIds.Count == 0) return ("Sinf tanlang", null);
                    var knownClasses = await db.Classes.AsNoTracking().CountAsync(c => classIds.Contains(c.Id) && !c.IsArchived, ct);
                    if (req.ClassIds is not null && knownClasses != classIds.Count)
                        return ("Tanlangan sinf topilmadi — sahifani yangilang", null);
                    break;
                case AutoMessageAudience.Group:
                    var groupText = req.GroupId ?? rule.GroupId?.ToString();
                    if (!Guid.TryParse(groupText, out var groupId)) return ("Guruh tanlang", null);
                    if (req.GroupId is not null && !await db.StudyGroups.AsNoTracking().AnyAsync(g => g.Id == groupId, ct))
                        return ("Guruh topilmadi — sahifani yangilang", null);
                    break;
                case AutoMessageAudience.Selected:
                    var studentIds = (req.StudentIds ?? rule.StudentIds).Distinct(StringComparer.Ordinal).ToList();
                    if (studentIds.Count == 0) return ("Hech kim tanlanmadi", null);
                    if (req.StudentIds is not null
                        && await db.Students.AsNoTracking().CountAsync(s => studentIds.Contains(s.Id), ct) != studentIds.Count)
                        return ("Tanlangan o'quvchi topilmadi — sahifani yangilang", null);
                    break;
            }
        }

        // Pictures (2026-10-25), checked as an announcement's are; the payment message is the receipt's caption.
        // A report's attachment is its PDF — no pictures either.
        var images = req.ImageUrls is null || AutoMessageKind.IsEventDriven(key) || AutoMessageKind.IsReport(key)
            ? null : BroadcastImages.Clean(req.ImageUrls);
        if (images is not null && BroadcastImages.Check(env, images) is { } imageError) return (imageError, null);
        return (null, images);
    }

    /// <summary>Writes a checked save into the rule.</summary>
    private void Apply(AutoMessageRule rule, SaveAutoMessageRuleRequest req, List<string>? images)
    {
        var key = rule.Key;
        rule.Enabled = req.Enabled;
        rule.SendTime = req.SendTime!;
        rule.Text = (req.Text ?? "").Trim();
        if (AutoMessageKind.IsCustom(key))
        {
            if (req.Title is not null) rule.Title = req.Title.Trim();
            if (req.Schedule is not null) rule.Schedule = req.Schedule;
            if (req.SendDate is not null) rule.SendDate = req.SendDate;
            if (req.WeekDays is not null) rule.WeekDays = [.. req.WeekDays.Distinct().Order()];
            rule.Audience = AudienceOf(rule, req);
            if (req.ClassIds is not null) rule.ClassIds = [.. req.ClassIds.Distinct(StringComparer.Ordinal)];
            if (req.GroupId is not null) rule.GroupId = Guid.TryParse(req.GroupId, out var groupId) ? groupId : null;
            if (req.StudentIds is not null) rule.StudentIds = [.. req.StudentIds.Distinct(StringComparer.Ordinal)];
            if (req.OnlyDebtors is { } onlyDebtors) rule.OnlyDebtors = onlyDebtors;
            // Only what the schedule and the audience use is kept, so the screen never shows a stale value.
            if (rule.Schedule != AutoMessageSchedule.Once) rule.SendDate = null;
            if (rule.Schedule != AutoMessageSchedule.Weekly) rule.WeekDays = [];
            if (rule.Audience != AutoMessageAudience.Class) rule.ClassIds = [];
            if (rule.Audience != AutoMessageAudience.Group) rule.GroupId = null;
            if (rule.Audience != AutoMessageAudience.Selected) rule.StudentIds = [];
            // As on an announcement: pupils picked one by one are sent to whatever they owe.
            if (rule.Audience == AutoMessageAudience.Selected) rule.OnlyDebtors = false;
        }
        if (AutoMessageKind.IsMonthly(rule)) rule.DayOfMonth = req.DayOfMonth;
        if (key == AutoMessageKind.Debt) rule.MinAmount = req.MinAmount;
        // Approval never holds a receipt back: the payment rule cannot require it.
        if (req.RequiresApproval is { } approval && !AutoMessageKind.IsEventDriven(key)) rule.RequiresApproval = approval;
        if (key == AutoMessageKind.Absence)
            rule.CutoffTime = string.IsNullOrWhiteSpace(req.CutoffTime) ? null : req.CutoffTime.Trim();
        // "Ma'muriyatga ham yuborish" (TZ, 2026-11-17) — the weekly and the monthly report only.
        if (req.CopyToStaff is { } copy && AutoMessageKind.IsReport(key)) rule.CopyToStaff = copy;
        if (images is not null) rule.ImageUrls = images;
        rule.UpdatedBy = CurrentUserId();
        rule.UpdatedAt = AppClock.NowInstant;
    }

    /// <summary>
    /// A template's audience after a save: the one asked for, else the saved one; a request without one
    /// (the first API shape) means the chosen classes, or everyone when none were chosen.
    /// </summary>
    private static string AudienceOf(AutoMessageRule rule, SaveAutoMessageRuleRequest req) =>
        req.Audience ?? rule.Audience
        ?? ((req.ClassIds ?? rule.ClassIds).Count > 0 ? AutoMessageAudience.Class : AutoMessageAudience.All);

    private static object Snapshot(AutoMessageRule r) => new
    {
        r.Enabled, r.SendTime, r.DayOfMonth, r.MinAmount, r.Text, r.RequiresApproval, r.CutoffTime,
        Images = r.ImageUrls.ToList(), r.Title, r.Schedule, r.SendDate, WeekDays = r.WeekDays.ToList(),
        r.Audience, ClassIds = r.ClassIds.ToList(), r.GroupId, StudentIds = r.StudentIds.ToList(), r.OnlyDebtors,
        r.IsArchived, r.CopyToStaff,
    };

    [HttpPost("{key}/preview")]
    public async Task<ActionResult<AutoMessagePreviewDto>> Preview(string key, PreviewAutoMessageRequest req, CancellationToken ct)
    {
        var rule = await db.AutoMessageRules.AsNoTracking().FirstOrDefaultAsync(r => r.Key == key && !r.IsArchived, ct);
        if (rule is null) return NotFound(new { message = "Qoida topilmadi" });
        var text = string.IsNullOrWhiteSpace(req.Text) ? null : req.Text.Trim();
        if (AutoMessageKind.IsEventDriven(key))
        {
            // The payment message has nobody to count in advance: a sample with made-up values.
            var sample = AutoMessageService.Render(text ?? rule.Text, MadeUpValues());
            return new AutoMessagePreviewDto(key, AppClock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), 0, 0, 0, sample, "namuna");
        }
        return await Service.PreviewAsync(rule, text, AppClock.Now, ct);
    }

    /// <summary>Values for a sample nobody real stands behind (event-driven rules; a rule with no pupil now).</summary>
    private static Dictionary<string, string> MadeUpValues() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["{fish}"] = "Aliyev Ali Valiyevich", ["{ism}"] = "Ali", ["{sinf}"] = "5-A", ["{ota_ona}"] = "Ota-ona",
        ["{summa}"] = "1 500 000", ["{sana}"] = AppClock.Now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
        ["{vaqt}"] = AppClock.Now.ToString("HH:mm", CultureInfo.InvariantCulture), ["{chek}"] = "1024",
        ["{usul}"] = "Naqd pul", ["{qarzdorlik}"] = "0", ["{oy}"] = "Dekabr", ["{oylar}"] = "Noyabr, Dekabr",
        // achievements (2026-12-10)
        ["{fan}"] = "Matematika", ["{sertifikat}"] = "IELTS 7.0", ["{bosqich}"] = "Shahar", ["{orin}"] = "2",
        ["{olimpiada}"] = "Yosh matematiklar", ["{hafta}"] = "08–13 dekabr 2026",
    };

    /// <summary>
    /// "Menga sinov yuborish" (client, 2026-12-10): the rule's message as a parent would get it — filled for the
    /// first pupil the rule would reach now (else made-up values), with its pictures — sent ONLY to the Telegram
    /// of the person pressing the button (their active or saved account). No parent gets anything; no log row.
    /// </summary>
    [HttpPost("{key}/test-send")]
    public async Task<IActionResult> TestSend(string key, PreviewAutoMessageRequest req, CancellationToken ct)
    {
        var rule = await db.AutoMessageRules.AsNoTracking().FirstOrDefaultAsync(r => r.Key == key && !r.IsArchived, ct);
        if (rule is null) return NotFound(new { message = "Qoida topilmadi" });
        if (!telegram.IsConfigured) return BadRequest(new { message = "Telegram boti sozlanmagan" });
        var chats = await ChatsOfAsync(CurrentUserId(), ct);
        // A panel account with no Telegram (the shared superadmin) → the configured person (client, 2026-12-10:
        // "faqat Umarov Bahriddinga keladigan qil, chunki bu menman"). Staff only — never a parent's chat.
        if (chats.Count == 0 && config["AutoMessages:TestRecipientUserId"] is { Length: > 0 } fallback
            && await db.Users.AsNoTracking().AnyAsync(u => u.Id == fallback && u.Role != Roles.Student && u.Role != "parent", ct))
            chats = await ChatsOfAsync(fallback, ct);
        if (chats.Count == 0)
            return BadRequest(new { message = "Telegram akkauntingiz botga ulanmagan — botda /start bosib, hisobingizga kiring" });

        var text = string.IsNullOrWhiteSpace(req.Text) ? null : req.Text.Trim();
        var sample = AutoMessageKind.IsEventDriven(key) ? null : await Service.PreviewAsync(rule, text, AppClock.Now, ct);
        var body = sample?.Sample ?? AutoMessageService.Render(text ?? rule.Text, MadeUpValues());
        var who = sample?.Sample is not null ? sample.SampleFor : "namuna";
        var html = $"🧪 <i>Sinov — faqat sizga ({TelegramHtml.Escape(who ?? "namuna")})</i>\n\n{body}";

        var urls = AutoMessageKind.IsEventDriven(key) || AutoMessageKind.IsReport(key) ? [] : BroadcastImages.Clean(rule.ImageUrls);
        var (photos, imageError) = urls.Count > 0 ? await BroadcastImages.LoadAsync(env, urls, ct) : ([], null);
        if (imageError is not null) return BadRequest(new { message = imageError });
        // The weekly best pupil goes with the Faxriy yorliq drawn for the pupil — the test draws the sample's.
        if (key == AutoMessageKind.WeeklyBest)
        {
            var v = MadeUpValues();
            photos = [new TelegramPhoto("faxriy-yorliq.png", "image/png", FaxriyYorliqDocument.Png(v["{fish}"], v["{sinf}"], AppClock.Today))];
        }
        else if (key == AutoMessageKind.MonthlyBest)
            photos = [new TelegramPhoto("tashakkurnoma.png", "image/png", TashakkurnomaDocument.Png(MadeUpValues()["{fish}"], AppClock.Today))];

        var sent = 0;
        foreach (var chat in chats)
            if (photos.Count > 0 ? await telegram.SendPhotosWithTextAsync(chat, photos, html, ct) : await telegram.SendRichAsync(chat, html, ct))
                sent++;
        if (sent == 0) return BadRequest(new { message = "Telegram xabarni qabul qilmadi" });
        return Ok(new { sent, report = AutoMessageKind.IsReport(key) });
    }

    /// <summary>
    /// The weekly report PDF of one pupil, to look at before switching the rule on (sends nothing).
    /// <paramref name="date"/> — any day of the week wanted (a Sunday means the week it closes); none —
    /// today. <paramref name="studentId"/> none — the first pupil the run would reach.
    /// </summary>
    [HttpGet("weekly-report/sample")]
    public async Task<IActionResult> WeeklyReportSample(
        [FromQuery] string? studentId, [FromQuery] string? date, CancellationToken ct)
    {
        var day = DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : AppClock.Today;
        var (from, to) = WeeklyReport.WeekOf(day);
        var id = string.IsNullOrWhiteSpace(studentId)
            ? (await WeeklyReport.PupilsAsync(db, from, to, ct)).FirstOrDefault()
            : studentId.Trim();
        // No date asked and nothing this week yet (Monday morning, a holiday): the last week with marks.
        if (id is null && date is null
            && await db.JournalEntries.AsNoTracking().Where(e => e.Grade != null)
                .MaxAsync(e => (string?)e.Date, ct) is { } last
            && DateOnly.TryParseExact(last, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var lastDay))
        {
            (from, to) = WeeklyReport.WeekOf(lastDay.DayOfWeek == DayOfWeek.Sunday ? lastDay : lastDay.AddDays(7 - (int)lastDay.DayOfWeek));
            id = (await WeeklyReport.PupilsAsync(db, from, to, ct)).FirstOrDefault();
        }
        if (id is null) return NotFound(new { message = "Bu haftada hisobot chiqadigan o'quvchi yo'q" });
        var model = await WeeklyReport.BuildAsync(db, id, from, to, ct);
        if (model is null) return NotFound(new { message = "O'quvchi topilmadi" });
        return File(new WeeklyReportDocument(model).Render(), "application/pdf", WeeklyReportDocument.FileName(model));
    }

    /// <summary>
    /// The monthly report PDF of one pupil — exactly what the rule sends (TZ, 2026-11-17), to look at before
    /// switching it on (sends nothing). <paramref name="month"/> — the month reported on, "yyyy-MM"; none — last
    /// month. <paramref name="studentId"/> none — the first pupil the run would reach.
    /// </summary>
    [HttpGet("monthly-report/sample")]
    public async Task<IActionResult> MonthlyReportSample(
        [FromQuery] string? studentId, [FromQuery] string? month, CancellationToken ct)
    {
        var first = DateOnly.TryParseExact((month ?? "") + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var m)
            ? m : new DateOnly(AppClock.Today.Year, AppClock.Today.Month, 1).AddMonths(-1);
        // The run of the month after reports on this one.
        var (from, to) = AutoMessageService.ReportRange(AutoMessageKind.MonthlyReport, first.AddMonths(1).ToString("yyyy-MM", CultureInfo.InvariantCulture));
        var id = string.IsNullOrWhiteSpace(studentId)
            ? (await WeeklyReport.PupilsAsync(db, from, to, ct)).FirstOrDefault()
            : studentId.Trim();
        if (id is null) return NotFound(new { message = "Bu oyda hisobot chiqadigan o'quvchi yo'q" });
        var model = await WeeklyReport.BuildAsync(db, id, from, to, ct);
        if (model is null) return NotFound(new { message = "O'quvchi topilmadi" });
        return File(new WeeklyReportDocument(model).Render(), "application/pdf", WeeklyReportDocument.FileName(model));
    }

    /// <summary>How many Telegram chats the reports' staff copy reaches now (holders of the <c>reportsCopy</c> key).</summary>
    [HttpGet("report-copy/recipients")]
    public async Task<IActionResult> ReportCopyRecipients(CancellationToken ct) =>
        Ok(new { chats = (await Service.StaffCopyChatsAsync(ct)).Count });

    // =====================================================================
    //  Delivery log
    // =====================================================================

    [HttpGet("log")]
    public async Task<ActionResult<List<AutoMessageLogRowDto>>> Log(
        [FromQuery] string? rule, [FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? status,
        CancellationToken ct) =>
        await Service.LogAsync(rule, Day(from), Day(to), status, MaxLogRows, ct);

    [HttpGet("log/paged")]
    public async Task<ActionResult<AutoMessageLogPageDto>> LogPaged(
        [FromQuery] string? rule, [FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? status,
        [FromQuery] string? studentId, [FromQuery] string? q, [FromQuery] Guid? runId, [FromQuery] string? source,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        await Service.LogPageAsync(new AutoMessageLogQuery(rule, status, Day(from), Day(to), studentId, q, runId, source),
            page, Math.Clamp(pageSize, 1, MaxPageSize), ct);

    [HttpGet("log/export")]
    public async Task<IActionResult> LogExport(
        [FromQuery] string? rule, [FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? status,
        [FromQuery] string? studentId, [FromQuery] string? q, [FromQuery] Guid? runId, [FromQuery] string? source,
        CancellationToken ct)
    {
        var page = await Service.LogPageAsync(
            new AutoMessageLogQuery(rule, status, Day(from), Day(to), studentId, q, runId, source), 1, MaxExportRows, ct);
        // Templates staff created carry their own names.
        var titles = new Dictionary<string, string>(RuleTitles, StringComparer.Ordinal);
        foreach (var t in await db.AutoMessageRules.AsNoTracking().Where(r => r.Title != null)
                     .Select(r => new { r.Key, r.Title }).ToListAsync(ct))
            titles[t.Key] = t.Title!;
        var headers = new[]
        {
            "Vaqt", "Qoida", "Davr", "O'quvchi", "Sinf", "Ota-ona", "Chat", "Holat", "Urinishlar", "Xato",
            "Manba", "Kim yubordi", "Chek №", "Matn",
        };
        var rows = page.Rows.Select(r => (IReadOnlyList<string>)new[]
        {
            AppClock.ToLocal(r.At).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
            titles.GetValueOrDefault(r.RuleKey, r.RuleKey), r.Period, r.FullName, r.ClassName,
            r.ParentName ?? "", r.ChatId?.ToString(CultureInfo.InvariantCulture) ?? "",
            StatusTitles.GetValueOrDefault(r.Status, r.Status), r.Attempts.ToString(CultureInfo.InvariantCulture),
            r.Error ?? "", r.Source == AutoMessageSource.Manual ? "Qo'lda" : "Avtomatik", r.SentByName ?? "",
            r.RefId ?? "", TelegramHtml.ToPlain(r.Text),
        });
        var bytes = ExcelExport.Build("Xabarlar", headers, rows);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"avto-xabarlar_{AppClock.Now:yyyy-MM-dd}.xlsx");
    }

    // =====================================================================
    //  Runs
    // =====================================================================

    [HttpGet("runs")]
    public async Task<ActionResult<List<AutoMessageRunDto>>> Runs(
        [FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? rule, [FromQuery] string? status,
        CancellationToken ct)
    {
        if (Range(from, to, out var f, out var t) is { } bad) return bad;
        return await Service.RunsAsync(f, t, rule, status, MaxRuns, ct);
    }

    [HttpGet("runs/{id:guid}")]
    public async Task<ActionResult<AutoMessageRunDto>> Run(Guid id, CancellationToken ct)
    {
        var run = await Service.GetRunAsync(id, ct);
        if (run is null) return NotFound(new { message = "Yuborish topilmadi" });
        return run;
    }

    [HttpPost("runs/{id:guid}/approve")]
    public async Task<ActionResult<AutoMessageRunDto>> Approve(Guid id, CancellationToken ct)
    {
        var service = Service;
        try
        {
            var result = await service.ApproveAsync(id, CurrentUserId(), AppClock.Now, ct);
            audit.Record("AutoMessageRun", id.ToString(), "approve",
                $"Avtomatik xabar \"{result.Key}\" ({result.Period}) tasdiqlandi: yuborildi {result.Sent}, xato {result.Failed}");
            await db.SaveChangesAsync(ct);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        return (await service.GetRunAsync(id, ct))!;
    }

    [HttpPost("runs/{id:guid}/cancel")]
    public async Task<ActionResult<AutoMessageRunDto>> Cancel(Guid id, CancellationToken ct)
    {
        var service = Service;
        try
        {
            if (!await service.CancelAsync(id, CurrentUserId(), null, ct))
                return Conflict(new { message = "Yuborish allaqachon tugagan yoki to'xtatilgan" });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        var run = (await service.GetRunAsync(id, ct))!;
        audit.Record("AutoMessageRun", id.ToString(), "cancel",
            $"Avtomatik xabar \"{run.RuleKey}\" ({run.Period}) to'xtatildi: to'xtatilgan {run.Cancelled}, yuborilgan {run.Sent}");
        await db.SaveChangesAsync(ct);
        return run;
    }

    [HttpPost("runs/{id:guid}/exclude")]
    public async Task<ActionResult<AutoMessageRunDto>> Exclude(Guid id, ExcludeFromRunRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.StudentId)) return BadRequest(new { message = "O'quvchi tanlanmagan" });
        var service = Service;
        try
        {
            var n = await service.ExcludeAsync(id, req.StudentId, ct);
            if (n == 0) return NotFound(new { message = "Bu o'quvchi yuborishda tasdiq kutmayapti" });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        var run = (await service.GetRunAsync(id, ct))!;
        audit.Record("AutoMessageRun", id.ToString(), "exclude",
            $"Avtomatik xabar \"{run.RuleKey}\" ({run.Period}): o'quvchi ro'yxatdan chiqarildi", studentId: req.StudentId);
        await db.SaveChangesAsync(ct);
        return run;
    }

    // =====================================================================
    //  Statistics
    // =====================================================================

    [HttpGet("stats")]
    public async Task<ActionResult<AutoMessageStatsDto>> Stats([FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
    {
        if (Range(from, to, out var f, out var t) is { } bad) return bad;
        return await Service.StatsAsync(f, t, ct);
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    private static DateOnly? Day(string? v) =>
        DateOnly.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>from/to as school days; missing — the last 7 days.</summary>
    private ActionResult? Range(string? from, string? to, out DateOnly f, out DateOnly t)
    {
        t = Day(to) ?? AppClock.Today;
        f = Day(from) ?? t.AddDays(-6);
        if (f > t) return BadRequest(new { message = "Davr boshi oxiridan keyin bo'lmasin" });
        if (t.DayNumber - f.DayNumber >= MaxRangeDays) return BadRequest(new { message = $"Davr {MaxRangeDays} kundan oshmasin" });
        return null;
    }

    private static AutoMessageRuleDto Dto(AutoMessageRule r, string? editor, int sent, int failed, int noTelegram) => new(
        r.Key, r.Enabled, r.SendTime, r.DayOfMonth, r.MinAmount, r.Text, AutoMessageKind.IsMonthly(r),
        AutoMessageService.TokensOf(r.Key), AutoMessageService.DefaultText.GetValueOrDefault(r.Key, ""),
        r.LastPeriod, r.LastRunAt, sent, failed, noTelegram, r.UpdatedAt, editor,
        r.RequiresApproval, r.CutoffTime, AutoMessageKind.IsEventDriven(r.Key), r.ImageUrls,
        AutoMessageKind.IsCustom(r.Key), r.Title, r.Schedule, r.SendDate, r.WeekDays, r.ClassIds, r.IsArchived,
        r.Audience, r.GroupId?.ToString(), r.StudentIds, r.OnlyDebtors, r.CopyToStaff);


    private async Task<List<long>> ChatsOfAsync(string userId, CancellationToken ct) =>
        (await TelegramSavedAccounts.ChatsOfUsersAsync(db, [userId], ct)).SelectMany(kv => kv.Value).Distinct().ToList();
    private string CurrentUserId() =>
        User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value ?? "";
}
