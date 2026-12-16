using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Infrastructure.Auth;
using SchoolLms.Infrastructure.Data;
using SchoolLms.Tests.Fixtures;

namespace SchoolLms.Tests;

/// <summary>
/// The management-approved parents' messages (2026-12-10): "o'z vaqtida to'lov uchun rahmat" (monthly),
/// the certificate / olympiad message and the weekly best pupil with the Faxriy yorliq.
/// </summary>
[Collection(SchoolLmsCollection.Name)]
public class AchievementMessagesTests(ApiFixture fixture) : IAsyncLifetime
{
    private static readonly Guid TuitionCategory = new("00000000-0000-0000-0000-0000000000c1");
    private readonly List<string> _connectionStrings = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        foreach (var cs in _connectionStrings) NpgsqlConnection.ClearPool(new NpgsqlConnection(cs));
        return Task.CompletedTask;
    }

    // =====================================================================
    //  O'z vaqtida to'lov
    // =====================================================================

    [Fact]
    public async Task Ozvaqtida_tolov_faqat_muddatigacha_toliq_tolaganlarga()
    {
        var db = await FreshAsync("ach_paid_on_time");
        var cashier = new AppUser { FullName = "Kassir", Role = Roles.Admin, Email = $"kassir.{Guid.NewGuid():N}" };
        cashier.SetInitialPassword("Test-" + Guid.NewGuid().ToString("N")[..10]);
        db.Users.Add(cashier);

        var dec = new DateOnly(2026, 12, 1);
        var due = new DateOnly(2026, 12, 10);
        var onTime = Pupil("Vaqtida Ali Valiyevich", "5-A");
        var advance = Pupil("Oldindan Bek", "5-A");
        var late = Pupil("Kechikkan Sardor", "5-A");
        var partial = Pupil("Qisman Olim", "5-A");
        var debtor = Pupil("Qarzdor Jasur", "5-A");
        var reversed = Pupil("Bekorqilingan Aziz", "5-A");
        var archived = Pupil("Arxiv Bola", "5-A");
        archived.IsArchived = true;
        db.Students.AddRange(onTime, advance, late, partial, debtor, reversed, archived);
        await db.SaveChangesAsync();

        var at = (int day, int month) => new DateTimeOffset(2026, month, day, 10, 0, 0, TimeSpan.FromHours(5)).ToUniversalTime();
        var receipt = 5000L;
        async Task<Guid> Pay(string studentId, Invoice bill, DateTimeOffset when, Guid? reversalOf = null)
        {
            var p = new Payment
            {
                ReceiptNo = ++receipt, StudentId = studentId, Amount = bill.Amount, Method = PaymentMethod.Cash,
                CashierId = cashier.Id, ReceivedAt = when, ReversalOf = reversalOf,
            };
            db.Payments.Add(p);
            if (reversalOf is null)
                db.PaymentAllocations.Add(new PaymentAllocation { PaymentId = p.Id, InvoiceId = bill.Id, Amount = bill.Amount });
            await db.SaveChangesAsync();
            return p.Id;
        }
        Invoice Bill(Student s, DateOnly month, string status)
        {
            var b = new Invoice
            {
                StudentId = s.Id, CategoryId = TuitionCategory, PeriodMonth = month, Amount = 1_000_000m, Discount = 0m,
                DueOn = month.AddDays(9), Status = status, CreatedAt = AppClock.NowInstant,
            };
            db.Invoices.Add(b);
            return b;
        }

        var b1 = Bill(onTime, dec, InvoiceStatus.Paid);
        var b2 = Bill(advance, dec, InvoiceStatus.Paid);
        var b3 = Bill(late, dec, InvoiceStatus.Paid);
        Bill(partial, dec, InvoiceStatus.Partial);
        var b5 = Bill(debtor, dec, InvoiceStatus.Paid);
        Bill(debtor, new DateOnly(2026, 10, 1), InvoiceStatus.Open);   // October still owed — overdue
        var b6 = Bill(reversed, dec, InvoiceStatus.Paid);
        var b7 = Bill(archived, dec, InvoiceStatus.Paid);
        await db.SaveChangesAsync();
        Assert.Equal(due, b1.DueOn);

        await Pay(onTime.Id, b1, at(10, 12));                   // the due day itself — on time
        await Pay(advance.Id, b2, at(28, 11));                  // paid in advance
        await Pay(late.Id, b3, at(11, 12));
        await Pay(debtor.Id, b5, at(5, 12));
        var cancelled = await Pay(reversed.Id, b6, at(5, 12));  // cancelled, then paid late
        await Pay(reversed.Id, b6, at(5, 12), reversalOf: cancelled);
        await Pay(reversed.Id, b6, at(15, 12));
        await Pay(archived.Id, b7, at(5, 12));

        var rule = await db.AutoMessageRules.SingleAsync(r => r.Key == AutoMessageKind.PaidOnTime);
        Assert.False(rule.Enabled);
        Assert.Equal(11, rule.DayOfMonth);
        Assert.Equal(AutoMessageService.DefaultText[AutoMessageKind.PaidOnTime], rule.Text.ReplaceLineEndings("\n"));
        rule.Text = "{fish} ({sinf}): {oy}, {ism}";
        db.TelegramRegistrations.AddRange(
            new TelegramRegistration { StudentId = onTime.Id, ChatId = 901 },
            new TelegramRegistration { StudentId = advance.Id, ChatId = 902 },
            new TelegramRegistration { StudentId = late.Id, ChatId = 903 },
            new TelegramRegistration { StudentId = debtor.Id, ChatId = 904 },
            new TelegramRegistration { StudentId = reversed.Id, ChatId = 905 });
        await db.SaveChangesAsync();

        var handler = new RecordingHandler();
        var run = await new AutoMessageService(db, Telegram(handler)).RunAsync(rule, "2026-12");
        Assert.Equal((2, 2), (run.Pupils, run.Sent));
        Assert.Equal(
            ["Oldindan Bek (5-A): Dekabr, Bek", "Vaqtida Ali Valiyevich (5-A): Dekabr, Ali"],
            handler.Texts.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("paid_on_time", 11, "2026-12-11 09:59", null)]
    [InlineData("paid_on_time", 11, "2026-12-11 10:00", "2026-12")]
    public void Ozvaqtida_tolov_oyning_kunida(string key, int day, string now, string? expected)
    {
        var rule = new AutoMessageRule { Key = key, SendTime = "10:00", DayOfMonth = day };
        var at = DateTime.ParseExact(now, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, AutoMessageService.DuePeriod(rule, at));
    }

    // =====================================================================
    //  Sertifikat / olimpiada
    // =====================================================================

    [Fact]
    public void Sertifikat_xabari_turi_va_qiymatlari()
    {
        var ielts = new CertificateType { Name = "IELTS", IsScored = true };
        var (rule, values, error) = CertificateMessage.Build(ielts, new Certificate { Score = 7.0m }, ["Ingliz tili"]);
        Assert.Null(error);
        Assert.Equal(AutoMessageKind.Certificate, rule);
        Assert.Equal(("Ingliz tili", "IELTS 7"), (values["{fan}"], values["{sertifikat}"]));

        var cefr = new CertificateType { Name = "CEFR", UsesLevel = true };
        Assert.Equal("CEFR B2", CertificateMessage.Build(cefr, new Certificate { Level = "B2" }, ["Ingliz tili"]).Values["{sertifikat}"]);

        var olympiad = new CertificateType { Name = "Fan olimpiadasi", IsOlympiad = true };
        var staged = CertificateMessage.Build(olympiad, new Certificate { Place = 2, OlympiadStage = "shahar" }, ["Matematika"]);
        Assert.Equal((AutoMessageKind.OlympiadStage, "Shahar", "2"), (staged.Rule, staged.Values["{bosqich}"], staged.Values["{orin}"]));

        var named = CertificateMessage.Build(olympiad, new Certificate { Place = 1, OlympiadName = "Yosh fiziklar" }, ["Fizika"]);
        Assert.Equal((AutoMessageKind.OlympiadOther, "Yosh fiziklar"), (named.Rule, named.Values["{olimpiada}"]));
        Assert.Equal("Fan olimpiadasi",
            CertificateMessage.Build(olympiad, new Certificate { Place = 3 }, ["Fizika"]).Values["{olimpiada}"]);

        Assert.NotNull(CertificateMessage.Build(olympiad, new Certificate(), ["Fizika"]).Error);   // no place
        Assert.NotNull(CertificateMessage.Build(ielts, new Certificate { Score = 7m }, []).Error);  // no subject

        // The approved text renders with these values.
        var html = AutoMessageService.Render(AutoMessageService.DefaultText[AutoMessageKind.OlympiadStage],
            new Dictionary<string, string>(staged.Values) { ["{fish}"] = "Aliyev Ali", ["{sinf}"] = "7-B" });
        Assert.Contains("<b>Shahar</b> bosqichida o'tkazilgan <b>Matematika</b> fan olimpiadasida <b>2-o'rinni</b>", html);
    }

    [Fact]
    public async Task Yutuq_xabari_ochiq_qoidada_yuborilmaydi_yoqilganda_fayl_bilan_va_jurnalda()
    {
        var db = await FreshAsync("ach_certificate");
        var ali = Pupil("Aliyev Ali Valiyevich", "7-B");
        db.Students.Add(ali);
        db.TelegramRegistrations.AddRange(
            new TelegramRegistration { StudentId = ali.Id, ChatId = 1001, ParentName = "Vali" },
            new TelegramRegistration { StudentId = ali.Id, ChatId = 1002 },
            new TelegramRegistration { StudentId = ali.Id, ChatId = 1003, TeacherId = "t-1" });   // a teacher — not a parent
        await db.SaveChangesAsync();

        var handler = new RecordingHandler();
        var messenger = new AchievementMessenger(db, Telegram(handler), NullLogger<AchievementMessenger>.Instance);
        var values = new Dictionary<string, string> { ["{fan}"] = "Ingliz tili", ["{sertifikat}"] = "IELTS 7.0" };

        var off = await messenger.SendAsync(AutoMessageKind.Certificate, ali.Id, values, null, "c1", "u1");
        Assert.Contains("o'chiq", off.Error);
        Assert.Empty(handler.Requests);

        var rule = await db.AutoMessageRules.SingleAsync(r => r.Key == AutoMessageKind.Certificate);
        rule.Enabled = true;
        await db.SaveChangesAsync();

        var pdf = new AchievementFile("%PDF-1.4"u8.ToArray(), "sertifikat.pdf", "application/pdf");
        var r = await messenger.SendAsync(AutoMessageKind.Certificate, ali.Id, values, pdf, "c1", "u1");
        Assert.Equal((2, 0, 0, (string?)null), (r.Sent, r.Failed, r.NoTelegram, r.Error));
        Assert.All(handler.Requests, q => Assert.EndsWith("/sendDocument", q));
        Assert.Contains("<b>Ingliz tili</b> fanidan <b>IELTS 7.0</b> sertifikatini", handler.Texts[0]);
        Assert.Contains("Aliyev Ali Valiyevich (7-B)", handler.Texts[0]);

        var log = await db.AutoMessageLog.AsNoTracking().Where(l => l.RuleKey == AutoMessageKind.Certificate).ToListAsync();
        Assert.Equal([1001L, 1002L], log.Select(l => l.ChatId!.Value).Order());
        Assert.All(log, l => Assert.Equal(("c1", AutoMessageSource.Manual, "u1"), (l.RefId, l.Source, l.SentBy)));
    }

    // =====================================================================
    //  Haftaning namunali o'quvchisi
    // =====================================================================

    [Fact]
    public void Faxriy_yorliq_rasmi_chiziladi()
    {
        Assert.Equal("ALIYEV ALI", FaxriyYorliqDocument.NameOnBlank("Aliyev Ali Valiyevich"));
        Assert.Equal("O'ROLOV SHERZOD", FaxriyYorliqDocument.NameOnBlank("Oʻrolov  Sherzod"));
        Assert.Equal("7-B", FaxriyYorliqDocument.ClassOnBlank("7-b sinf"));

        var png = FaxriyYorliqDocument.Png("Aliyev Ali Valiyevich", "7-B", new DateOnly(2026, 12, 12));
        Assert.True(png.Length > 50_000);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], png[..4]);
        if (Environment.GetEnvironmentVariable("YORLIQ_SAMPLE") is { Length: > 0 } path) File.WriteAllBytes(path, png);
    }

    [Theory]
    [InlineData("2026-12-07", "2026-12-07")]
    [InlineData("2026-12-10", "2026-12-07")]
    [InlineData("2026-12-13", "2026-12-07")]
    [InlineData("2026-12-14", "2026-12-14")]
    public void Hafta_dushanbadan(string day, string monday) =>
        Assert.Equal(DateOnly.Parse(monday), WeeklyBestService.WeekOf(DateOnly.Parse(day)));

    [Fact]
    public async Task Namunali_oquvchi_tasdiqlanganda_yorliq_bilan_bir_marta()
    {
        var db = await FreshAsync("ach_weekly_best");
        var ali = Pupil("Aliyev Ali Valiyevich", "7-B");
        var bek = Pupil("Bekov Bek", "5-A");   // no parent in the bot
        var other = Pupil("Boshqa Sinf", "6-A");
        db.Students.AddRange(ali, bek, other);
        db.TelegramRegistrations.Add(new TelegramRegistration { StudentId = ali.Id, ChatId = 1101 });
        await db.SaveChangesAsync();

        var handler = new RecordingHandler();
        var service = new WeeklyBestService(db,
            new AchievementMessenger(db, Telegram(handler), NullLogger<AchievementMessenger>.Instance));
        var monday = new DateOnly(2026, 12, 7);

        Assert.Null(await service.SetAsync(monday, "7-B", ali.Id, "u1"));
        Assert.Null(await service.SetAsync(monday, "5-A", bek.Id, "u1"));
        Assert.Contains("sinfida emas", await service.SetAsync(monday, "5-A", other.Id, "u1"));

        Assert.Contains("o'chiq", (await service.ApproveAsync(monday, "u2")).Error);
        var rule = await db.AutoMessageRules.SingleAsync(r => r.Key == AutoMessageKind.WeeklyBest);
        rule.Enabled = true;
        await db.SaveChangesAsync();

        var r = await service.ApproveAsync(monday, "u2");
        Assert.Equal((2, 1, 0, 1, (string?)null), (r.Pupils, r.Sent, r.Failed, r.NoTelegram, r.Error));
        Assert.Equal("/sendPhoto", Assert.Single(handler.Requests)[^10..]);
        Assert.Contains("haftaning eng namunali o'quvchisi", Assert.Single(handler.Texts));

        var rows = await db.WeeklyBestPupils.AsNoTracking().ToListAsync();
        Assert.All(rows, w => Assert.Equal(("u2", (DateOnly?)AppClock.Today), (w.ApprovedBy, w.YorliqDate)));
        // sent — final: no second send, no change
        Assert.NotNull((await service.ApproveAsync(monday, "u2")).Error);
        Assert.Contains("yuborilgan", await service.SetAsync(monday, "7-B", null, "u1"));
        Assert.Single(handler.Requests);
        Assert.NotNull(await service.YorliqAsync(rows[0].Id));
    }

    [Fact]
    public async Task Yonalish_bor_sinf_yonalishlarga_bolinadi_xabarda_yonalish_nomi()
    {
        var db = await FreshAsync("ach_best_tracks");
        var c7 = new SchoolClass { Name = "7-B", Grade = 7, Language = "uz" };
        var c9 = new SchoolClass { Name = "9-A", Grade = 9, Language = "uz" };
        var c10 = new SchoolClass { Name = "10-A", Grade = 10, Language = "uz" };
        db.Classes.AddRange(c7, c9, c10);
        var creator = new AppUser { FullName = "Admin", Role = Roles.Admin, Email = "admin.best" };
        db.Users.Add(creator);
        var filo = new StudyGroup { Name = "Filologiya yo'nalishi", IsTrack = true, CreatedBy = creator.Id, CreatedAt = AppClock.NowInstant };
        var tabiiy = new StudyGroup { Name = "Tabiiy fanlar yo'nalishi", IsTrack = true, CreatedBy = creator.Id, CreatedAt = AppClock.NowInstant };
        db.StudyGroups.AddRange(filo, tabiiy);
        var vali = Pupil("Valiyev Vali", "9-A");
        var sami = Pupil("Samiyev Sami", "10-A");
        var other = Pupil("Boshqa Yonalish", "9-A");
        db.Students.AddRange(vali, sami, other);
        await db.SaveChangesAsync();
        db.StudyGroupClasses.AddRange(
            new StudyGroupClass { GroupId = filo.Id, ClassId = c9.Id }, new StudyGroupClass { GroupId = filo.Id, ClassId = c10.Id },
            new StudyGroupClass { GroupId = tabiiy.Id, ClassId = c9.Id }, new StudyGroupClass { GroupId = tabiiy.Id, ClassId = c10.Id });
        StudyGroupMember Member(StudyGroup g, Student s) => new()
        {
            GroupId = g.Id, StudentId = s.Id, JoinedOn = new DateOnly(2025, 9, 1), CreatedBy = creator.Id, CreatedAt = AppClock.NowInstant,
        };
        db.StudyGroupMembers.AddRange(Member(filo, vali), Member(filo, sami), Member(tabiiy, other));
        db.TelegramRegistrations.Add(new TelegramRegistration { StudentId = vali.Id, ChatId = 1301 });
        await db.SaveChangesAsync();

        var handler = new RecordingHandler();
        var service = new MonthlyBestService(db,
            new AchievementMessenger(db, Telegram(handler), NullLogger<AchievementMessenger>.Instance));
        var first = new DateOnly(2026, 11, 1);

        // 7-B — its own row; 9-A and 10-A — none: one row per yo'nalish instead, with its members to choose from.
        var month = await service.MonthAsync(first);
        Assert.Equal(["7-B", "Filologiya yo'nalishi", "Tabiiy fanlar yo'nalishi"], month.Rows.Select(r => r.Label));
        var filoRow = month.Rows.Single(r => r.GroupId == filo.Id);
        Assert.Equal(["Valiyev Vali", "Samiyev Sami"], filoRow.Candidates!.Select(c => c.FullName));

        Assert.Contains("yo'nalishda emas", await service.SetAsync(first, "", other.Id, "u1", filo.Id));
        // Up to three a yo'nalish (2026-12-16): no row id — a new row; the same pupil only once.
        Assert.Null(await service.SetAsync(first, "", sami.Id, "u1", filo.Id));
        Assert.Contains("allaqachon tanlangan", await service.SetAsync(first, "", sami.Id, "u1", filo.Id));
        var samiRow = await db.MonthlyBestPupils.AsNoTracking().SingleAsync();
        Assert.Equal("10-A", samiRow.ClassName);
        // With the row id — that row changes (and the class stored with it), no new row.
        Assert.Null(await service.SetAsync(first, "", vali.Id, "u1", filo.Id, samiRow.Id));
        Assert.Equal(("9-A", 1), ((await db.MonthlyBestPupils.AsNoTracking().SingleAsync()).ClassName, await db.MonthlyBestPupils.CountAsync()));
        Assert.Null(await service.SetAsync(first, "", sami.Id, "u1", filo.Id));
        Assert.Equal(2, await db.MonthlyBestPupils.CountAsync());

        // The screen: Filologiya's two rows, then one row to add the third; Tabiiy fanlar — its empty row.
        var rows = (await service.MonthAsync(first)).Rows.Where(x => x.GroupId == filo.Id).ToList();
        Assert.Equal([true, true, false], rows.Select(x => x.Id is not null));

        // The fourth is refused (two more members make room to try).
        var a = Pupil("Uchinchi A", "9-A"); var b = Pupil("Tortinchi B", "10-A");
        db.Students.AddRange(a, b);
        await db.SaveChangesAsync();
        db.StudyGroupMembers.AddRange(Member(filo, a), Member(filo, b));
        await db.SaveChangesAsync();
        Assert.Null(await service.SetAsync(first, "", a.Id, "u1", filo.Id));
        Assert.Equal(3, (await service.MonthAsync(first)).Rows.Count(x => x.GroupId == filo.Id));
        Assert.Contains("ko'pi bilan 3", await service.SetAsync(first, "", b.Id, "u1", filo.Id));
        var aRow = await db.MonthlyBestPupils.AsNoTracking().SingleAsync(x => x.StudentId == a.Id);
        Assert.Null(await service.SetAsync(first, "", null, "u1", filo.Id, aRow.Id));   // cleared
        Assert.Equal(2, await db.MonthlyBestPupils.CountAsync());

        (await db.AutoMessageRules.SingleAsync(r => r.Key == AutoMessageKind.MonthlyBest)).Enabled = true;
        await db.SaveChangesAsync();
        var r = await service.ApproveAsync(first, "u2");
        Assert.Equal((2, 1), (r.Pupils, r.Sent));   // Sami's parents are not in the bot
        Assert.Contains("Valiyev Vali (9-A, Filologiya yo'nalishi)", Assert.Single(handler.Texts));
        var valiRow = await db.MonthlyBestPupils.AsNoTracking().SingleAsync(x => x.StudentId == vali.Id);
        Assert.Contains("yuborilgan", await service.SetAsync(first, "", sami.Id, "u1", filo.Id, valiRow.Id));
    }

    // =====================================================================
    //  Oyning namunali o'quvchisi (2026-12-15)
    // =====================================================================

    [Fact]
    public void Tashakkurnoma_rasmi_chiziladi()
    {
        var png = TashakkurnomaDocument.Png("Aliyev Ali Valiyevich", new DateOnly(2026, 12, 15));
        Assert.True(png.Length > 50_000);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], png[..4]);
        if (Environment.GetEnvironmentVariable("TASHAKKURNOMA_SAMPLE") is { Length: > 0 } path) File.WriteAllBytes(path, png);
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-01", "Dekabr 2026")]
    [InlineData("2026-11-30", "2026-11-01", "Noyabr 2026")]
    public void Oy_birinchi_kundan(string day, string first, string label)
    {
        var f = MonthlyBestService.MonthOf(DateOnly.Parse(day));
        Assert.Equal((DateOnly.Parse(first), label), (f, MonthlyBestService.MonthLabel(f)));
    }

    [Fact]
    public async Task Oyning_namunali_oquvchisi_tashakkurnoma_bilan_bir_marta()
    {
        var db = await FreshAsync("ach_monthly_best");
        var ali = Pupil("Aliyev Ali Valiyevich", "7-B");
        var other = Pupil("Boshqa Sinf", "6-A");
        db.Students.AddRange(ali, other);
        db.TelegramRegistrations.Add(new TelegramRegistration { StudentId = ali.Id, ChatId = 1201 });
        await db.SaveChangesAsync();

        var handler = new RecordingHandler();
        var service = new MonthlyBestService(db,
            new AchievementMessenger(db, Telegram(handler), NullLogger<AchievementMessenger>.Instance));
        var first = new DateOnly(2026, 11, 1);

        Assert.Null(await service.SetAsync(first, "7-B", ali.Id, "u1"));
        Assert.Contains("sinfida emas", await service.SetAsync(first, "7-B", other.Id, "u1"));
        Assert.Contains("o'chiq", (await service.ApproveAsync(first, "u2")).Error);

        var rule = await db.AutoMessageRules.SingleAsync(r => r.Key == AutoMessageKind.MonthlyBest);
        rule.Enabled = true;
        await db.SaveChangesAsync();

        var r = await service.ApproveAsync(first, "u2");
        Assert.Equal((1, 1, 0, 0, (string?)null), (r.Pupils, r.Sent, r.Failed, r.NoTelegram, r.Error));
        Assert.Equal("/sendPhoto", Assert.Single(handler.Requests)[^10..]);
        var text = Assert.Single(handler.Texts);
        Assert.Contains("oyning eng namunali o'quvchisi", text);
        Assert.Contains("Noyabr oyida", text);

        // sent — final; the weekly list is untouched
        Assert.NotNull((await service.ApproveAsync(first, "u2")).Error);
        Assert.Contains("yuborilgan", await service.SetAsync(first, "7-B", null, "u1"));
        Assert.Single(handler.Requests);
        Assert.Empty(await db.WeeklyBestPupils.AsNoTracking().ToListAsync());
        var row = await db.MonthlyBestPupils.AsNoTracking().SingleAsync();
        Assert.NotNull(await service.TashakkurnomaAsync(row.Id));
    }


    // =====================================================================
    //  Menga sinov yuborish
    // =====================================================================

    [Fact]
    public async Task Menga_sinov_ruxsat_bilan_bot_sozlanmagan_bolsa_aniq_xato()
    {
        using var teacher = await fixture.Api.ClientAsAsync(Roles.Teacher);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await teacher.PostAsJsonAsync("/api/admin/auto-messages/paid_on_time/test-send", new { text = (string?)null })).StatusCode);

        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PostAsJsonAsync("/api/admin/auto-messages/yoq/test-send", new { text = (string?)null })).StatusCode);
        // The test host has no bot token: a readable refusal, and no parent is touched.
        var r = await admin.PostAsJsonAsync("/api/admin/auto-messages/paid_on_time/test-send", new { text = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("Telegram", await r.Content.ReadAsStringAsync());
    }

    // =====================================================================
    //  Telegram rad etish sababi
    // =====================================================================

    [Theory]
    [InlineData("Forbidden: bot was blocked by the user", "Ota-ona botni bloklagan")]
    [InlineData("Forbidden: user is deactivated", "Telegram akkaunti o'chirilgan")]
    [InlineData("Bad Request: chat not found", "Chat topilmadi (bot bilan suhbat yo'q)")]
    [InlineData(null, "Telegram xabarni qabul qilmadi")]
    [InlineData("Bad Request: something new", "Telegram rad etdi: Bad Request: something new")]
    public void Rad_etish_sababi_ozbekcha(string? description, string expected) =>
        Assert.Equal(expected, TelegramErrors.Explain(description));

    [Fact]
    public async Task Rad_etish_sababi_telegram_javobidan_ushlanadi()
    {
        var capture = new TelegramErrorCapture { InnerHandler = new Refusing() };
        using var client = new HttpClient(capture);
        string? outside;
        using (var watch = TelegramErrors.Watch())
        {
            var resp = await client.PostAsync("https://api.telegram.org/botX/sendMessage", new StringContent("{}"));
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
            Assert.Contains("blocked", await resp.Content.ReadAsStringAsync());   // the caller still reads the body
            Assert.Equal("Ota-ona botni bloklagan", watch.Reason);
        }
        using (var fresh = TelegramErrors.Watch()) outside = fresh.Description;
        Assert.Null(outside);
    }

    private sealed class Refusing : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("{\"ok\":false,\"error_code\":403,\"description\":\"Forbidden: bot was blocked by the user\"}"),
            });
    }
    // =====================================================================
    //  Helpers
    // =====================================================================

    private async Task<AppDbContext> FreshAsync(string name)
    {
        var database = await fixture.Postgres.CreateDatabaseAsync(name);
        _connectionStrings.Add(database.OwnerConnectionString);
        return PostgresFixture.NewContext(database.OwnerConnectionString);
    }

    private static Student Pupil(string fullName, string className)
    {
        var s = GeneralSettingsFlagsTests.NewStudent(fullName, className, "+998900000001");
        s.Id = Guid.NewGuid().ToString();
        s.FirstName = "";
        return s;
    }

    private TelegramService Telegram(HttpMessageHandler handler)
    {
        var service = new TelegramService(
            fixture.Api.Services.GetRequiredService<IConfiguration>(),
            new Factory(handler),
            fixture.Api.Services.GetRequiredService<ILogger<TelegramService>>());
        service.Set("test-token", "test_bot");
        return service;
    }

    /// <summary>Answers every call with 200; keeps the method and the text or caption — nothing leaves the machine.</summary>
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public List<string> Texts { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request.RequestUri!.AbsolutePath);
            if (request.Content is MultipartFormDataContent form)
            {
                foreach (var part in form)
                    if (part.Headers.ContentDisposition?.Name?.Trim('"') == "caption") Texts.Add(await part.ReadAsStringAsync(ct));
            }
            else if (request.Content is not null)
            {
                using var doc = System.Text.Json.JsonDocument.Parse(await request.Content.ReadAsStringAsync(ct));
                if (doc.RootElement.TryGetProperty("text", out var text)) Texts.Add(text.GetString()!);
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"ok\":true,\"result\":{}}") };
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
