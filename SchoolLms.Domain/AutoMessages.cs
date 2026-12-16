namespace SchoolLms.Domain;

// ===========================================================================
//  Automatic Telegram messages to parents (docs/modules/auto-messages.md, 2026-10-13).
//  One row per rule; every rule ships switched off and is turned on once the school
//  approves its text. Telegram is the only channel (CLAUDE.md).
//  2026-10-15: runs with statuses and approval, retries, the absence cut-off, the payment rule
//  and one delivery log for automatic and manual sends.
// ===========================================================================

/// <summary>One automatic message rule (<see cref="AutoMessageKind"/>).</summary>
public class AutoMessageRule
{
    /// <summary><see cref="AutoMessageKind"/>: absence | weekly_report | invoice | debt | birthday | payment.</summary>
    public string Key { get; set; } = string.Empty;

    public bool Enabled { get; set; }

    /// <summary>"HH:mm", school time zone.</summary>
    public string SendTime { get; set; } = "10:00";

    /// <summary>Monthly rules only (invoice, debt): the day the message goes, 1–28.</summary>
    public int DayOfMonth { get; set; } = 1;

    /// <summary>Debt rule only: smaller debts get no reminder, so'm.</summary>
    public decimal MinAmount { get; set; }

    /// <summary>Broadcast markup with tokens ({fish}, {qarzdorlik}, ...).</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// When due, the rule prepares its messages as "Tasdiq kutmoqda" and sends nothing until staff
    /// approve the run (2026-10-15). Never applies to <see cref="AutoMessageKind.Payment"/>.
    /// </summary>
    public bool RequiresApproval { get; set; }

    /// <summary>
    /// Absence rule only: "HH:mm" — only lessons that start before it count (client: "11:30 gacha").
    /// Null — the send time.
    /// </summary>
    public string? CutoffTime { get; set; }

    /// <summary>
    /// Pictures sent with the message (<c>/uploads/…</c>, in order, ≤ 10; 2026-10-25): one → a photo,
    /// more → an album, the text under them. Empty — text only. Never used by
    /// <see cref="AutoMessageKind.Payment"/>, whose message is the receipt PDF's caption.
    /// </summary>
    public List<string> ImageUrls { get; set; } = new();

    // --- Templates staff create themselves (2026-10-26) ---
    // Client: "kelajakda qo'shimcha avtomatik habar yaratish kerak bo'ladigan bo'lsa kod kiritmasdan".
    // A template is a rule with key "c_…": it goes by the calendar only (no event of its own) to the
    // parents of every pupil, or of the pupils in the chosen classes. Null / empty on the built-in rules.

    /// <summary>The template's name as staff typed it; null on the built-in rules (the screen names those).</summary>
    public string? Title { get; set; }

    /// <summary><see cref="AutoMessageSchedule"/>: once | daily | weekly | monthly; null on the built-in rules.</summary>
    public string? Schedule { get; set; }

    /// <summary>Once: the day it goes, "yyyy-MM-dd".</summary>
    public string? SendDate { get; set; }

    /// <summary>Weekly: the days it goes, 1 = Monday … 7 = Sunday.</summary>
    public List<int> WeekDays { get; set; } = new();

    /// <summary>
    /// Who gets a template — <see cref="AutoMessageAudience"/>: all | class | group | selected, as on an
    /// announcement's "Kimga yuborish" (2026-10-26). Null on the built-in rules.
    /// </summary>
    public string? Audience { get; set; }

    /// <summary>
    /// Audience "class": classes.id of the chosen classes. A chosen class that has since been archived or
    /// deleted reaches nobody (never "everyone").
    /// </summary>
    public List<string> ClassIds { get; set; } = new();

    /// <summary>Audience "group": the study group whose current members get it.</summary>
    public Guid? GroupId { get; set; }

    /// <summary>Audience "selected": the pupils chosen one by one (students.id).</summary>
    public List<string> StudentIds { get; set; } = new();

    /// <summary>Only pupils who owe money (computed balance below zero); not with "selected".</summary>
    public bool OnlyDebtors { get; set; }

    /// <summary>
    /// A deleted template: never runs and is not shown, but its row stays so the history keeps its name
    /// and its runs.
    /// </summary>
    public bool IsArchived { get; set; }

    /// <summary>
    /// Report rules only (TZ, 2026-11-17, "Ma'muriyat nusxasi"): after a run has gone to the parents, the
    /// holders of the <c>reportsCopy</c> key get the PDFs as one ZIP per class in Telegram.
    /// </summary>
    public bool CopyToStaff { get; set; }

    public DateTimeOffset? CreatedAt { get; set; }

    /// <summary>The last period this rule finished ("2026-10-13" or "2026-10").</summary>
    public string? LastPeriod { get; set; }

    public DateTimeOffset? LastRunAt { get; set; }

    /// <summary>users.id of the last editor.</summary>
    public string? UpdatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Rule keys.</summary>
public static class AutoMessageKind
{
    /// <summary>Pupil absent the whole day (the nurse's roll-call).</summary>
    public const string Absence = "absence";
    /// <summary>The month's invoice has been issued.</summary>
    public const string Invoice = "invoice";
    /// <summary>Monthly debt reminder.</summary>
    public const string Debt = "debt";
    /// <summary>Birthday greeting.</summary>
    public const string Birthday = "birthday";
    /// <summary>Payment received: the receipt's caption (event-driven, never scheduled).</summary>
    public const string Payment = "payment";
    /// <summary>
    /// The weekly report PDF to every parent (2026-11-08): Sundays only, for the Monday–Saturday just
    /// ended; the rule's text is the PDF's caption.
    /// </summary>
    public const string WeeklyReport = "weekly_report";

    /// <summary>
    /// The monthly report PDF to every parent (TZ "O'quvchi hisoboti", 2026-11-17, 3-vazifa): on its day of the
    /// month (default the 1st, 10:00), for the calendar month before; the rule's text is the PDF's caption.
    /// Independent of <see cref="WeeklyReport"/> — each is switched on and off on its own.
    /// </summary>
    public const string MonthlyReport = "monthly_report";

    /// <summary>
    /// "O'z vaqtida qilingan to'lov uchun rahmat" (client, 2026-12-10): on its day of the month (default the
    /// 11th), to the parents of pupils whose bill for this month was paid in full by its due day
    /// (<c>invoices.due_on</c>, the 10th) and who owe nothing overdue.
    /// </summary>
    public const string PaidOnTime = "paid_on_time";

    /// <summary>
    /// A certificate entered for a pupil (Sertifikatlar) with "Ota-onaga xabar yuborish" ticked (2026-12-10).
    /// Event-driven — sent by the certificate screen, never by the scheduler.
    /// </summary>
    public const string Certificate = "certificate";

    /// <summary>An olympiad result with a stage (tuman / shahar / viloyat / respublika) — event-driven.</summary>
    public const string OlympiadStage = "olympiad_stage";

    /// <summary>A named olympiad without a stage («Yosh fiziklar») — event-driven.</summary>
    public const string OlympiadOther = "olympiad_other";

    /// <summary>
    /// "Haftaning eng namunali o'quvchisi" with the Faxriy yorliq (2026-12-10): sent when staff approve the
    /// week's list (Xabarlar → Namunali o'quvchilar) — event-driven, never by the scheduler.
    /// </summary>
    public const string WeeklyBest = "weekly_best";

    /// <summary>
    /// "Oyning eng namunali o'quvchisi" with the Tashakkurnoma (client, 2026-12-15): one pupil per class per
    /// month, sent when staff approve the month's list (Xabarlar → Oyning namunalilari) — event-driven.
    /// </summary>
    public const string MonthlyBest = "monthly_best";

    /// <summary>A rule whose message is a pupil's report PDF (weekly or monthly).</summary>
    public static bool IsReport(string key) => key is WeeklyReport or MonthlyReport;

    /// <summary>The built-in rules, in the screen's order.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Absence, WeeklyReport, MonthlyReport, Invoice, Debt, PaidOnTime, Birthday, Payment,
        Certificate, OlympiadStage, OlympiadOther, WeeklyBest, MonthlyBest,
    ];

    /// <summary>Key prefix of a template staff created (2026-10-26): "c_" and 8 hex digits.</summary>
    public const string CustomPrefix = "c_";

    public static bool IsCustom(string key) => key.StartsWith(CustomPrefix, StringComparison.Ordinal);

    /// <summary>Monthly rules run on <see cref="AutoMessageRule.DayOfMonth"/>; the others every day.</summary>
    public static bool IsMonthly(string key) => key is Invoice or Debt or MonthlyReport or PaidOnTime;

    /// <summary>Like <see cref="IsMonthly(string)"/>, and a template whose schedule is monthly.</summary>
    public static bool IsMonthly(AutoMessageRule rule) =>
        IsMonthly(rule.Key) || (IsCustom(rule.Key) && rule.Schedule == AutoMessageSchedule.Monthly);

    /// <summary>
    /// A rule that runs by the day (not monthly) goes on <paramref name="day"/>: always for the built-in
    /// ones and daily templates (the weekly report — Sundays); a once template on its date; a weekly one
    /// on its week days.
    /// </summary>
    public static bool RunsOn(AutoMessageRule rule, DateOnly day)
    {
        if (rule.Key == WeeklyReport) return day.DayOfWeek == DayOfWeek.Sunday;
        if (!IsCustom(rule.Key)) return true;
        return rule.Schedule switch
        {
            AutoMessageSchedule.Once => rule.SendDate == day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            AutoMessageSchedule.Weekly => rule.WeekDays.Contains(day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek),
            AutoMessageSchedule.Daily => true,
            _ => false,
        };
    }

    /// <summary>Sent when something happens (a payment), never by the scheduler.</summary>
    /// <remarks>Compared as text on purpose: <c>key is Payment</c> would bind to the <see cref="Domain.Payment"/> type.</remarks>
    public static bool IsEventDriven(string key) =>
        string.Equals(key, Payment, StringComparison.Ordinal) || IsAchievement(key);

    /// <summary>
    /// Event-driven rules sent by a person's action on one pupil (2026-12-10): certificate, olympiads and
    /// the weekly best pupil. Their text is edited on the Avto-xabarlar screen; switching one off stops
    /// that kind of message (the screen that sends it says so).
    /// </summary>
    public static bool IsAchievement(string key) =>
        key is Certificate or OlympiadStage or OlympiadOther or WeeklyBest or MonthlyBest;
}

/// <summary>When a template staff created goes (<see cref="AutoMessageRule.Schedule"/>).</summary>
public static class AutoMessageSchedule
{
    /// <summary>On one day (<see cref="AutoMessageRule.SendDate"/>).</summary>
    public const string Once = "once";
    public const string Daily = "daily";
    /// <summary>On the chosen week days (<see cref="AutoMessageRule.WeekDays"/>).</summary>
    public const string Weekly = "weekly";
    /// <summary>On <see cref="AutoMessageRule.DayOfMonth"/>.</summary>
    public const string Monthly = "monthly";

    public static readonly IReadOnlyList<string> All = [Once, Daily, Weekly, Monthly];
}

/// <summary>Who a template staff created reaches (<see cref="AutoMessageRule.Audience"/>), as an announcement does.</summary>
public static class AutoMessageAudience
{
    /// <summary>Every pupil who is not archived.</summary>
    public const string All = "all";
    /// <summary>The pupils of <see cref="AutoMessageRule.ClassIds"/>.</summary>
    public const string Class = "class";
    /// <summary>The current members of <see cref="AutoMessageRule.GroupId"/>.</summary>
    public const string Group = "group";
    /// <summary><see cref="AutoMessageRule.StudentIds"/>.</summary>
    public const string Selected = "selected";

    public static readonly IReadOnlyList<string> Values = [All, Class, Group, Selected];
}

/// <summary>Statuses of a run and of a log row.</summary>
public static class AutoMessageStatus
{
    /// <summary>Waiting for its time ("Rejalashtirilgan").</summary>
    public const string Scheduled = "scheduled";
    /// <summary>Prepared, waiting for staff approval ("Tasdiq kutmoqda").</summary>
    public const string PendingApproval = "pending_approval";
    /// <summary>Run only: messages are going out.</summary>
    public const string Sending = "sending";
    /// <summary>Run only: finished ("Yuborildi").</summary>
    public const string Done = "done";
    /// <summary>Stopped by staff, by switching the rule off, or by the end of its period ("To'xtatilgan").</summary>
    public const string Cancelled = "cancelled";

    /// <summary>A run that may still send something.</summary>
    public static readonly string[] OpenRun = [Scheduled, PendingApproval, Sending];

    /// <summary>A log row not sent yet that may still be stopped.</summary>
    public static readonly string[] WaitingRow = [Scheduled, PendingApproval];
}

/// <summary>Who sent a log row.</summary>
public static class AutoMessageSource
{
    /// <summary>A rule, or the receipt right after a payment.</summary>
    public const string Auto = "auto";
    /// <summary>Staff pressed a button (the nurse's absence button, a receipt resend).</summary>
    public const string Manual = "manual";
}

/// <summary>
/// One rule's run for one period (2026-10-15): when it is planned, whether it waits for approval,
/// who approved or stopped it, and how many chats it reached. One per (rule, period).
/// </summary>
public class AutoMessageRun
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary><see cref="AutoMessageKind"/> (never payment).</summary>
    public string RuleKey { get; set; } = string.Empty;

    /// <summary>"2026-10-13" (daily rules) or "2026-10" (monthly).</summary>
    public string Period { get; set; } = string.Empty;

    /// <summary><see cref="AutoMessageStatus"/>: scheduled | pending_approval | sending | done | cancelled.</summary>
    public string Status { get; set; } = AutoMessageStatus.Scheduled;

    /// <summary>When the rule is due (its send time on its day).</summary>
    public DateTimeOffset PlannedAt { get; set; }

    /// <summary>Pupils the run covers.</summary>
    public int Pupils { get; set; }
    public int Sent { get; set; }
    public int Failed { get; set; }
    public int NoTelegram { get; set; }
    /// <summary>Chats still waiting (scheduled or pending approval).</summary>
    public int Pending { get; set; }
    public int Cancelled { get; set; }

    /// <summary>What the run left out and why (absence: classes whose attendance was not finished).</summary>
    public string? Note { get; set; }

    /// <summary>
    /// The rule's pictures when the run prepared its messages (2026-10-25) — like the rows' text, what
    /// was approved is what goes, and a retry sends the same pictures.
    /// </summary>
    public List<string> ImageUrls { get; set; } = new();

    /// <summary>users.id of the approver.</summary>
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    /// <summary>users.id, or "auto" when the period ended or the rule was switched off.</summary>
    public string? CancelledBy { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }

    /// <summary>Report rules: when the staff copy (class ZIPs) of this run went out; null — not yet.</summary>
    public DateTimeOffset? StaffCopyAt { get; set; }

    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// One automatic message to one parent chat (or the pupil had no chat at all). One row per
/// (rule, period, pupil, chat): a pupil–chat already sent for the period is never sent again.
/// Payment rows are the exception — one per receipt send (<see cref="RefId"/>).
/// </summary>
public class AutoMessageLogEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary><see cref="AutoMessageKind"/>.</summary>
    public string RuleKey { get; set; } = string.Empty;

    /// <summary>"2026-10-13" (daily rules, payment, manual) or "2026-10" (monthly).</summary>
    public string Period { get; set; } = string.Empty;

    public string StudentId { get; set; } = string.Empty;

    /// <summary>Parent chat; null — the pupil has no parent on Telegram.</summary>
    public long? ChatId { get; set; }

    /// <summary>
    /// <see cref="BroadcastDelivery"/>: sent | failed | no_telegram, or
    /// <see cref="AutoMessageStatus"/>: scheduled | pending_approval | cancelled.
    /// </summary>
    public string Status { get; set; } = BroadcastDelivery.Sent;

    /// <summary>The text as sent (Telegram HTML).</summary>
    public string Text { get; set; } = string.Empty;

    public DateTimeOffset At { get; set; }

    /// <summary>The run this row belongs to; null — a payment receipt or the nurse's button.</summary>
    public Guid? RunId { get; set; }

    /// <summary>Payment rows: the receipt number (one receipt may be sent more than once).</summary>
    public string? RefId { get; set; }

    /// <summary><see cref="AutoMessageSource"/>: auto | manual.</summary>
    public string Source { get; set; } = AutoMessageSource.Auto;

    /// <summary>users.id of the staff member who pressed the button (manual rows).</summary>
    public string? SentBy { get; set; }

    /// <summary>Send attempts so far; a failed row of a run is retried while below 3.</summary>
    public int Attempts { get; set; }

    /// <summary>Why the last attempt did not get through (or why the row was stopped).</summary>
    public string? Error { get; set; }

    /// <summary>When the row was meant to go (the run's planned time).</summary>
    public DateTimeOffset? PlannedAt { get; set; }
}

/// <summary>
/// "Haftaning eng namunali o'quvchisi" (client, 2026-12-10): one pupil per class per week. Class teachers give
/// the names to the deputy, who enters the week's list, looks at every yorliq and approves — the approval sends
/// each pupil's parents the Faxriy yorliq with <see cref="AutoMessageKind.WeeklyBest"/>'s text.
/// </summary>
public class WeeklyBestPupil : IBestPupilRow
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>The week's Monday.</summary>
    public DateOnly WeekStart { get; set; }

    /// <summary>The class's name as the pupil had it when entered ("7-B"); one row per class and week.</summary>
    public string ClassName { get; set; } = string.Empty;

    /// <summary>
    /// 9–11: the yo'nalish (study_groups, is_track) the pupil is the best of (client, 2026-12-16 — "C variant": one
    /// pupil per yo'nalish); null — a class row. <see cref="ClassName"/> then is the pupil's own class.
    /// </summary>
    public Guid? TrackGroupId { get; set; }

    public string StudentId { get; set; } = string.Empty;

    /// <summary>users.id of who entered it.</summary>
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>users.id of who approved (and so sent) it; null — still a draft, editable.</summary>
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }

    /// <summary>The date printed after "SANA:" — the approval day.</summary>
    public DateOnly? YorliqDate { get; set; }

    /// <summary>Chats the yorliq reached / did not / the pupil has no parent in the bot (1).</summary>
    public int Sent { get; set; }
    public int Failed { get; set; }
    public int NoTelegram { get; set; }
}

/// <summary>
/// "Oyning eng namunali o'quvchisi" (client, 2026-12-15): the weekly list's twin, one pupil per class per
/// month. Approval sends each pupil's parents the Tashakkurnoma with <see cref="AutoMessageKind.MonthlyBest"/>'s text.
/// </summary>
public class MonthlyBestPupil : IBestPupilRow
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>The month's first day.</summary>
    public DateOnly MonthStart { get; set; }

    /// <summary>The class's name as the pupil had it when entered ("7-B"); one row per class and month.</summary>
    public string ClassName { get; set; } = string.Empty;

    /// <summary>
    /// 9–11: the yo'nalish (study_groups, is_track) the pupil is the best of (client, 2026-12-16 — "C variant": one
    /// pupil per yo'nalish); null — a class row. <see cref="ClassName"/> then is the pupil's own class.
    /// </summary>
    public Guid? TrackGroupId { get; set; }

    public string StudentId { get; set; } = string.Empty;

    /// <summary>users.id of who entered it.</summary>
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>users.id of who approved (and so sent) it; null — still a draft, editable.</summary>
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }

    /// <summary>The date printed above "Sana:" — the approval day.</summary>
    public DateOnly? YorliqDate { get; set; }

    /// <summary>Chats the tashakkurnoma reached / did not / the pupil has no parent in the bot (1).</summary>
    public int Sent { get; set; }
    public int Failed { get; set; }
    public int NoTelegram { get; set; }
}

/// <summary>A row of the weekly or the monthly best pupils' list — what both lists' screens and rules share.</summary>
public interface IBestPupilRow
{
    Guid Id { get; }
    string ClassName { get; }
    Guid? TrackGroupId { get; }
    string StudentId { get; }
    DateTimeOffset CreatedAt { get; }
    DateTimeOffset? ApprovedAt { get; }
    int Sent { get; }
    int Failed { get; }
    int NoTelegram { get; }
}
