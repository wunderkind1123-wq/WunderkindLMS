using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SchoolLms.Application.Abstractions;
using SchoolLms.Application.HrTasks;
using SchoolLms.Domain;
using System.Text.Json;

namespace SchoolLms.Application.Services;

/// <summary>
/// Telegram botni long polling (getUpdates) orqali yurituvchi fon xizmati. Ota-ona botga
/// telefon raqamini ulashganda, raqam o'quvchining ParentPhone'i bilan (oxirgi 9 raqam bo'yicha)
/// solishtirilib, TelegramRegistration yoziladi — keyin shu sinf e'lonlari shu chatga boradi.
/// Token sozlanmagan bo'lsa xizmat darrov to'xtaydi (ilova baribir ishlaydi).
///
/// <para>
/// PANEL ENTRY (client, 2026-09-28): not the Mini App menu button but a persistent keyboard
/// button "🏫 Panelni ochish" inside the bot, for everyone (staff, teachers, parents). A linked
/// account gets it on /start (and once at start-up, see <see cref="SendMissingPanelKeyboardsAsync"/>);
/// an unlinked chat gets an inline "🔐 Panelga kirish" that carries <c>initData</c> so the Mini
/// App can link the account — the keyboard follows from <c>TelegramAuthController</c>.
/// Details and the key's safety rules: <see cref="TelegramPanelKeys"/>.
/// </para>
/// </summary>
public class TelegramBotService(
    IServiceProvider sp, TelegramService telegram, ILogger<TelegramBotService> logger) : BackgroundService
{
    /// <summary>Mini App address for the buttons; null — none sent. Tests set it (no public URL there).</summary>
    public string? MiniAppUrl { get; set; } = TelegramPanelKeys.MiniAppUrl(sp.GetService<IConfiguration>());

    private const string PanelHint = "Panelni ochish uchun pastdagi «🏫 Panelni ochish» tugmasini bosing.";

    /// <summary>Config key: when set, the one-time «📋 Mening topshiriqlarim» announcement runs (see below).</summary>
    public const string TasksButtonSinceKey = "Telegram:TasksButtonSince";

    /// <summary>
    /// One-time rollout of «📋 Mening topshiriqlarim» (client, 2026-12-09: "2-yubor"). Staff, teachers and
    /// management whose keyboard was sent BEFORE this local time get a new keyboard with a short note.
    /// Idempotent without a flag: the new keyboard carries a fresh key, so its issue time is past this
    /// moment and nobody gets the note twice — restarts included. Null (not configured) — nothing sent;
    /// the button then reaches people on their next /start. Tests set it.
    /// </summary>
    public DateTime? TasksButtonSince { get; set; } = ParseSince(sp.GetService<IConfiguration>()?[TasksButtonSinceKey]);

    public const string TasksButtonNote =
        "📋 Yangilik: endi topshiriqlaringiz pastdagi «📋 Mening topshiriqlarim» tugmasida — bir bosishda ochiladi.";

    private static DateTime? ParseSince(string? value) =>
        DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var at) ? DateTime.SpecifyKind(at, DateTimeKind.Unspecified) : null;

    /// <summary>The AI behind director messages (docs/modules/hr-ai-tasks.md); null — the registered one. Tests set it.</summary>
    public IHrTaskAi? HrTaskAi { get; set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        long offset = 0;
        var announced = false;
        var prepared = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            // Token sozlanmagan bo'lsa kutamiz — admin keyin sozlamadan qo'shsa, bot o'zi ishga tushadi.
            if (!telegram.IsConfigured)
            {
                announced = false;
                if (!await DelayAsync(10000, stoppingToken)) break;
                continue;
            }
            if (!announced)
            {
                logger.LogInformation("Telegram bot ishga tushdi (long polling).");
                announced = true;
            }
            if (!prepared)
            {
                prepared = true;
                await PrepareAsync(stoppingToken);
            }

            try
            {
                var updates = await telegram.GetUpdatesAsync(offset, 30, stoppingToken);
                if (updates is null)
                {
                    if (!await DelayAsync(2000, stoppingToken)) break;
                    continue;
                }
                foreach (var upd in updates.Value.EnumerateArray())
                {
                    if (upd.TryGetProperty("update_id", out var idEl))
                        offset = idEl.GetInt64() + 1;
                    await HandleUpdateAsync(upd, stoppingToken);
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Telegram getUpdates xatosi");
                if (!await DelayAsync(3000, stoppingToken)) break;
            }
        }
    }

    /// <summary>Kutish; to'xtatilsa false qaytaradi (sikldan chiqish uchun).</summary>
    private static async Task<bool> DelayAsync(int ms, CancellationToken ct)
    {
        try { await Task.Delay(ms, ct); return true; }
        catch (OperationCanceledException) { return false; }
    }

    /// <summary>
    /// Once per start: the Mini App menu button goes (the keyboard replaces it) and every linked
    /// account that has never had the keyboard gets it. Failures are logged, never fatal.
    /// </summary>
    private async Task PrepareAsync(CancellationToken ct)
    {
        try
        {
            if (MiniAppUrl is null)
            {
                logger.LogWarning("Telegram: Mini App manzili sozlanmagan ({Key}) — panel tugmasi yuborilmaydi",
                    TelegramPanelKeys.MiniAppUrlKey);
                return;
            }
            if (!await telegram.UseCommandsMenuButtonAsync(ct))
                logger.LogWarning("Telegram: menyu tugmasini almashtirib bo'lmadi");
            var sent = await SendMissingPanelKeyboardsAsync(ct);
            if (sent > 0) logger.LogInformation("Telegram: {Count} ta akkauntga panel tugmasi yuborildi", sent);
            if (TasksButtonSince is { } since)
            {
                var announced = await SendTasksButtonAnnouncementAsync(since, ct);
                logger.LogInformation("Telegram: «Mening topshiriqlarim» e'loni {Count} ta akkauntga yuborildi", announced);
            }
            var synced = await SyncAllRegistrationsAsync(ct);
            logger.LogInformation("Telegram: {Count} ta chat bildirishnoma ro'yxati akkauntlar bo'yicha yangilandi", synced);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Telegram: panel tugmasini tayyorlashda xato");
        }
    }

    /// <summary>
    /// Every linked account without a panel key yet gets the keyboard — the one-time rollout
    /// when the menu button goes away, and later a catch-up for anyone missed. Returns messages sent.
    /// </summary>
    public async Task<int> SendMissingPanelKeyboardsAsync(CancellationToken ct = default)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var accounts = await db.TelegramAccounts.Where(a => a.PanelKeyIssuedAt == null).ToListAsync(ct);
        var sent = 0;
        foreach (var account in accounts)
        {
            if (await TelegramPanelKeys.SendKeyboardAsync(db, telegram, MiniAppUrl, account,
                    "Panel endi shu yerda: pastdagi «🏫 Panelni ochish» tugmasini bosing — login va parol shart emas.", ct))
                sent++;
            // Telegram: ~30 messages/s per bot — a small gap keeps a big school well under it.
            await Task.Delay(50, ct);
        }
        return sent;
    }

    /// <summary>
    /// <see cref="TasksButtonSince"/>: every staff / teacher / management account whose keyboard is older
    /// than <paramref name="since"/> gets the new one with <see cref="TasksButtonNote"/>. Returns messages sent.
    /// </summary>
    public async Task<int> SendTasksButtonAnnouncementAsync(DateTime since, CancellationToken ct = default)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var roles = TelegramPanelKeys.TasksRoles.ToArray();
        // the active account OR one saved on the chat (same rule as TelegramPanelKeys.HasTasksButtonAsync)
        var staff = db.Users.Where(u => roles.Contains(u.Role)).Select(u => u.Id);
        var accounts = await db.TelegramAccounts
            .Where(a => (a.PanelKeyIssuedAt == null || a.PanelKeyIssuedAt < since)
                        && (staff.Contains(a.UserId)
                            || db.TelegramSavedAccounts.Any(s => s.TelegramUserId == a.TelegramUserId && staff.Contains(s.UserId))))
            .ToListAsync(ct);
        var sent = 0;
        foreach (var account in accounts)
        {
            if (await TelegramPanelKeys.SendKeyboardAsync(db, telegram, MiniAppUrl, account, TasksButtonNote, ct))
                sent++;
            await Task.Delay(50, ct);
        }
        return sent;
    }

    /// <summary>
    /// Every linked chat's school notifications follow its accounts (2026-10-08 — phone sharing gone):
    /// on start, so chats linked before the change (most never shared a phone) receive them too.
    /// Returns chats synced; one chat's error never stops the others.
    /// </summary>
    public async Task<int> SyncAllRegistrationsAsync(CancellationToken ct = default)
    {
        List<long> chats;
        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            chats = await db.TelegramAccounts.AsNoTracking().Select(a => a.TelegramUserId)
                .Union(db.TelegramSavedAccounts.AsNoTracking().Select(s => s.TelegramUserId))
                .ToListAsync(ct);
        }
        var synced = 0;
        foreach (var chat in chats)
        {
            // A context per chat: a failed one leaves nothing pending for the next.
            using var scope = sp.CreateScope();
            try
            {
                await TelegramSavedAccounts.SyncRegistrationsAsync(scope.ServiceProvider.GetRequiredService<IAppDbContext>(), chat, ct);
                synced++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Telegram: bildirishnoma ro'yxati yangilanmadi, tg={Chat}", chat);
            }
        }
        return synced;
    }

    /// <summary>Bitta update. Testlar to'g'ridan-to'g'ri chaqiradi (polling'siz).</summary>
    public async Task HandleUpdateAsync(JsonElement upd, CancellationToken ct)
    {
        if (upd.TryGetProperty("callback_query", out var callback))
        {
            await HandleCallbackAsync(callback, ct);
            return;
        }
        if (!upd.TryGetProperty("message", out var msg)) return;
        if (!msg.TryGetProperty("chat", out var chat) || !chat.TryGetProperty("id", out var chatIdEl)) return;
        var chatId = chatIdEl.GetInt64();

        // A director's text or voice note → an AI task proposal (2026-10-27). Anyone else, and any
        // /command, gets the usual answer below.
        if (await WithHrAiAsync(s => s.HandleMessageAsync(msg, ct), ct)) return;

        // No phone sharing any more (client, 2026-10-08: "telefon raqam ulashish ... kerakmas, botdan buni
        // butunlay olib tashla"). An old keyboard may still offer it — the contact is not stored; the
        // panel keyboard (or none) replaces that keyboard, and the sign-in way is explained.
        var sharedContact = msg.TryGetProperty("contact", out _);

        var text = msg.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
        var start = text.StartsWith("/start");

        // Linked account → the panel keyboard (a fresh key every time; it also replaces an old keyboard
        // that still had the phone row).
        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var account = await db.TelegramAccounts.FirstOrDefaultAsync(a => a.TelegramUserId == chatId, ct);
            var hint = sharedContact ? NoPhoneHint + " " + PanelHint : start ? "Assalomu alaykum! " + PanelHint : PanelHint;
            if (account is not null && await TelegramPanelKeys.SendKeyboardAsync(db, telegram, MiniAppUrl, account, hint, ct))
                return;
        }

        // Not linked yet: the old phone keyboard goes, and an inline web_app button (it carries
        // `initData`) lets the Mini App link the account with the login and password; the panel
        // keyboard then arrives by itself (TelegramAuthController).
        await telegram.SendMessageAsync(chatId,
            sharedContact ? NoPhoneHint : "Assalomu alaykum! Wunderkind maktab paneli shu bot orqali ochiladi.",
            RemoveKeyboard, ct);
        if (MiniAppUrl is { } url)
            await telegram.SendMessageAsync(chatId,
                "Panelga kirish uchun shu tugmani bosing va maktab bergan login-parolni bir marta kiriting. " +
                "Shundan keyin maktab xabarlari ham shu chatga keladi.",
                TelegramPanelKeys.SignInButton(url), ct);
    }

    /// <summary>Buttons: the AI task card's (<c>hai:…</c>); any other just stops its spinner.</summary>
    private async Task HandleCallbackAsync(JsonElement callback, CancellationToken ct)
    {
        if (await WithHrAiAsync(s => s.HandleCallbackAsync(callback, ct), ct)) return;
        if (callback.TryGetProperty("id", out var id) && id.GetString() is { } callbackId)
            await telegram.AnswerCallbackAsync(callbackId, null, ct);
    }

    /// <summary>
    /// Runs the AI task flow in its own scope, sending through THIS bot's <see cref="TelegramService"/>
    /// (employee notifications too). A failure is logged and the bot carries on as before.
    /// </summary>
    private async Task<bool> WithHrAiAsync(Func<HrAiTaskService, Task<bool>> action, CancellationToken ct)
    {
        try
        {
            using var scope = sp.CreateScope();
            var services = scope.ServiceProvider;
            var db = services.GetRequiredService<IAppDbContext>();
            var hr = new HrTasksService(db, new TelegramHrSender(telegram), services.GetRequiredService<IHrFileStore>(),
                services.GetRequiredService<ILogger<HrTasksService>>());
            var ai = HrTaskAi ?? services.GetService<IHrTaskAi>();
            if (ai is null) return false;
            return await action(new HrAiTaskService(db, hr, ai, telegram, logger));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "HR AI: xabarni qayta ishlashda xato");
            return false;
        }
    }

    /// <summary>The answer to a phone shared through an old keyboard.</summary>
    private const string NoPhoneHint = "Telefon raqam endi kerak emas — panelga login va parol bilan kiriladi.";

    /// <summary>Closes an old reply keyboard (the phone-sharing one) in a chat without a linked account.</summary>
    private static object RemoveKeyboard => new { remove_keyboard = true };
}
