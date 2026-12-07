using System.Net;
using System.Net.Http.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Billing;
using SchoolLms.Domain;
using SchoolLms.Infrastructure.Auth;
using SchoolLms.Tests.Fixtures;

namespace SchoolLms.Tests;

// ===========================================================================
//  A homeroom teacher sees their own pupils' debts (client, 2026-10-12): the classes they lead and
//  the track groups they teach — debt, unpaid months and the parent's phone. A teacher who leads
//  nothing sees nothing, and no other class leaks in.
// ===========================================================================

[Collection(SchoolLmsCollection.Name)]
public class HomeroomDebtsTests(ApiFixture fixture)
{
    private const string Url = "/api/teacher/homeroom/debts";
    private static readonly Guid TuitionCategory = new("00000000-0000-0000-0000-0000000000c1");
    private static readonly DateOnly September = new(2026, 9, 1);
    private static readonly DateOnly October = new(2026, 10, 1);

    [Fact]
    public async Task Rahbar_oz_sinfi_va_yonalish_guruhi_oquvchilarining_qarzini_koradi()
    {
        var w = await SeedAsync();

        var res = await w.Teacher.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var raw = await res.Content.ReadAsStringAsync();
        var dto = System.Text.Json.JsonSerializer.Deserialize<HomeroomDebtsDto>(raw, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        Assert.Equal([w.LedClass, w.TrackName], dto.Groups);
        // Ali and Bobur (the class) and Doniyor (the track group) — not the archived pupil, not the other class.
        Assert.Equal(3, dto.PupilCount);
        Assert.Equal(2, dto.DebtorCount);
        // No amount reaches the teacher (client, 2026-10-30) — not even in the raw JSON.
        Assert.DoesNotContain("debt\"", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("amount", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("2600000", raw);
        Assert.DoesNotContain(dto.Pupils, p => p.StudentId == w.Archived || p.StudentId == w.OtherClassPupil);

        // Debtors first, with the unpaid months.
        var ali = dto.Pupils[0];
        Assert.Equal(w.Ali, ali.StudentId);
        Assert.Equal(w.LedClass, ali.Group);
        Assert.True(ali.IsDebtor);
        Assert.Equal("+998901112233", ali.ParentPhone);
        Assert.Equal(
            [new HomeroomUnpaidMonthDto(September), new HomeroomUnpaidMonthDto(October)],
            ali.UnpaidMonths);

        var doniyor = dto.Pupils.Single(p => p.StudentId == w.Doniyor);
        Assert.Equal(w.TrackName, doniyor.Group);
        Assert.True(doniyor.IsDebtor);

        var bobur = dto.Pupils.Single(p => p.StudentId == w.Bobur);
        Assert.False(bobur.IsDebtor);
        Assert.Empty(bobur.UnpaidMonths);
        Assert.Equal(w.Bobur, dto.Pupils[^1].StudentId);
    }

    [Fact]
    public async Task Rahbar_bolmagan_oqituvchi_hech_narsa_kormaydi()
    {
        await SeedAsync();
        var (_, plain) = await TeacherAsync();

        var dto = (await plain.GetFromJsonAsync<HomeroomDebtsDto>(Url))!;
        Assert.Empty(dto.Groups);
        Assert.Empty(dto.Pupils);
        Assert.Equal(0, dto.DebtorCount);
    }

    [Fact]
    public async Task Faqat_oqituvchi_tokeni_bilan()
    {
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Url)).StatusCode);
        using var anonymous = fixture.Api.AnonymousClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Excel_ekrandagi_filtr_bilan_sinf_guruh_va_hammasi()
    {
        var w = await SeedAsync();

        // Default: debtors of every group, with a count — no sums.
        var all = await SheetAsync(w.Teacher, "");
        Assert.Contains("qarzdorlar", all[0][0]);
        Assert.Equal(["№", "O'quvchi", "Sinf / guruh", "Holat", "To'lanmagan oylar", "Kechikkan, kun", "Ota-ona telefoni", "Oxirgi izoh"], all[2]);
        var body = all.Skip(3).ToList();
        Assert.Equal([$"Ali {w.Tag}", $"Doniyor {w.Tag}"], body.SkipLast(1).Select(r => r[1]).ToArray());
        Assert.Equal("Qarzdor", body[0][3]);
        Assert.Equal("Sentabr 2026; Oktabr 2026", body[0][4]);
        Assert.Equal("+998901112233", body[0][6]);
        Assert.Equal("Jami: 2 ta qarzdor", body[^1][1]);
        Assert.DoesNotContain(all, r => r.Any(c => c.Contains("00000")));

        // One track group.
        var track = await SheetAsync(w.Teacher, $"?group={Uri.EscapeDataString(w.TrackName)}");
        Assert.Equal([$"Doniyor {w.Tag}"], track.Skip(3).SkipLast(1).Select(r => r[1]).ToArray());

        // One class, everyone — the pupil who owes nothing too.
        var cls = await SheetAsync(w.Teacher, $"?group={Uri.EscapeDataString(w.LedClass)}&all=true");
        Assert.Equal([$"Ali {w.Tag}", $"Bobur {w.Tag}"], cls.Skip(3).SkipLast(1).Select(r => r[1]).ToArray());
    }

    [Fact]
    public async Task Excel_telegramga_ulanmagan_bolsa_409_ulangan_bolsa_bot_sozlanmagani_503()
    {
        var w = await SeedAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await w.Teacher.PostAsync($"{Url}/telegram", null)).StatusCode);

        await fixture.Api.WithDbAsync(async db =>
        {
            db.TelegramAccounts.Add(new TelegramAccount
            {
                TelegramUserId = Random.Shared.NextInt64(10_000, long.MaxValue), UserId = w.TeacherUserId, DisplayName = "Ustoz",
            });
            await db.SaveChangesAsync();
        });
        // The test host has no bot token: linked, but nothing can be sent.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await w.Teacher.PostAsync($"{Url}/telegram", null)).StatusCode);
    }

    [Fact]
    public async Task Rahbar_oz_oquvchisiga_izoh_yozadi_admin_ham_koradi_begonasiga_404()
    {
        var w = await SeedAsync();
        var comments = $"{Url}/{w.Ali}/comments";

        // Empty comment — 400, other class's pupil — 404 (as if it did not exist).
        Assert.Equal(HttpStatusCode.BadRequest,
            (await w.Teacher.PostAsJsonAsync(comments, new { comment = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await w.Teacher.PostAsJsonAsync($"{Url}/{w.OtherClassPupil}/comments", new { comment = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await w.Teacher.GetAsync($"{Url}/{w.OtherClassPupil}/comments")).StatusCode);

        var res = await w.Teacher.PostAsJsonAsync(comments, new { comment = "Onasi 5-noyabrgacha to'laydi" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        // The teacher's own history and the list row.
        var history = (await w.Teacher.GetFromJsonAsync<List<SchoolLms.Application.Dtos.Billing.DebtorActionDto>>(comments))!;
        Assert.Equal("Onasi 5-noyabrgacha to'laydi", Assert.Single(history).Comment);
        var ali = (await w.Teacher.GetFromJsonAsync<HomeroomDebtsDto>(Url))!.Pupils.Single(p => p.StudentId == w.Ali);
        Assert.Equal("Onasi 5-noyabrgacha to'laydi", ali.LastComment);
        Assert.Equal(1, ali.CommentCount);

        // The admin's "Qarzdorlar → Izoh" reads the same history.
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        var adminHistory = (await admin.GetFromJsonAsync<List<SchoolLms.Application.Dtos.Billing.DebtorActionDto>>(
            $"/api/admin/finance/debtors/{w.Ali}/actions"))!;
        Assert.Equal(w.TeacherUserId, Assert.Single(adminHistory).CreatedBy);
    }

    [Fact]
    public async Task Vada_sanasi_rahbar_va_adminda_buzilgani_korinadi()
    {
        // Client, 2026-12-07: the teacher may record the date the parent promised to pay; once it passes
        // and the pupil still owes, both the teacher and the admin see "Va'da buzildi".
        var w = await SeedAsync();
        var today = AppClock.Today;

        // A past date is refused at the door; a future one is kept and is not broken yet.
        Assert.Equal(HttpStatusCode.BadRequest, (await w.Teacher.PostAsJsonAsync($"{Url}/{w.Ali}/comments",
            new { comment = "Kecha to'lardi", promisedOn = today.AddDays(-1).ToString("yyyy-MM-dd") })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await w.Teacher.PostAsJsonAsync($"{Url}/{w.Ali}/comments",
            new { comment = "Oylikdan keyin", promisedOn = today.AddDays(5).ToString("yyyy-MM-dd") })).StatusCode);

        await fixture.Api.WithDbAsync(async db =>
        {
            // Doniyor (owes): promised yesterday → broken. Bobur (owes nothing): a past promise is not broken.
            // A promise written before the field came back (BrokenPromiseScan.CountsFrom) does not count at all.
            db.DebtorActions.AddRange(
                new DebtorAction { StudentId = w.Doniyor, Comment = "Kecha to'layman dedi", PromisedOn = today.AddDays(-1), CreatedBy = w.TeacherUserId, CreatedAt = AppClock.NowInstant },
                new DebtorAction { StudentId = w.Bobur, Comment = "To'ladi", PromisedOn = today.AddDays(-1), CreatedBy = w.TeacherUserId, CreatedAt = AppClock.NowInstant },
                new DebtorAction { StudentId = w.Ali, Comment = "Eski va'da", PromisedOn = new DateOnly(2026, 9, 10), CreatedBy = w.TeacherUserId, CreatedAt = BrokenPromiseScan.CountsFrom.AddDays(-80) });
            await db.SaveChangesAsync();
        });

        var pupils = (await w.Teacher.GetFromJsonAsync<HomeroomDebtsDto>(Url))!.Pupils.ToDictionary(p => p.StudentId);
        Assert.Equal(today.AddDays(5), pupils[w.Ali].PromisedOn);
        Assert.False(pupils[w.Ali].PromiseBroken);
        Assert.Equal(today.AddDays(-1), pupils[w.Doniyor].PromisedOn);
        Assert.True(pupils[w.Doniyor].PromiseBroken);
        Assert.False(pupils[w.Bobur].PromiseBroken);

        // The admin sees the same verdict, and the admin's window refuses a past date too.
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        var rows = (await admin.GetFromJsonAsync<List<SchoolLms.Application.Dtos.Billing.DebtorWorkflowRowDto>>(
            "/api/admin/finance/debtors/workflow"))!.ToDictionary(r => r.StudentId);
        Assert.True(rows[w.Doniyor].PromiseBroken);
        Assert.False(rows[w.Ali].PromiseBroken);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/admin/finance/debtors/{w.Ali}/actions",
            new { comment = "x", promisedOn = today.AddDays(-2).ToString("yyyy-MM-dd") })).StatusCode);
    }

    private static async Task<List<List<string>>> SheetAsync(HttpClient client, string query)
    {
        var res = await client.GetAsync($"{Url}/export{query}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        using var stream = new MemoryStream(await res.Content.ReadAsByteArrayAsync());
        using var doc = SpreadsheetDocument.Open(stream, false);
        var sheet = doc.WorkbookPart!.WorksheetParts.First().Worksheet;
        return [.. sheet.Descendants<Row>().Select(r => r.Elements<Cell>()
            .Select(c => c.DataType?.Value == CellValues.InlineString ? c.InlineString!.InnerText : c.CellValue?.Text ?? "")
            .ToList())];
    }

    // =====================================================================
    //  Seed
    // =====================================================================

    private sealed record World(
        HttpClient Teacher, string LedClass, string TrackName,
        string Ali, string Bobur, string Doniyor, string Archived, string OtherClassPupil,
        string Tag = "", string TeacherUserId = "");

    private async Task<(string TeacherId, HttpClient Client)> TeacherAsync()
    {
        var (user, _) = await fixture.Api.SeedUserAsync(Roles.Teacher);
        var teacherId = "";
        await fixture.Api.WithDbAsync(async db =>
            teacherId = (await db.Teachers.SingleAsync(t => t.UserId == user.Id)).Id);
        return (teacherId, fixture.Api.ClientWithToken(
            fixture.Api.TokenFor(Roles.Teacher, user.Id, user.FullName, user.Email)));
    }

    private async Task<World> SeedAsync()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var (teacherId, client) = await TeacherAsync();
        var led = new SchoolClass { Name = $"R{tag}-A", Grade = 7 };
        var other = new SchoolClass { Name = $"R{tag}-B", Grade = 7 };
        var track = new StudyGroup { Name = $"Aniq fanlar {tag}", IsTrack = true };

        var ali = Pupil($"Ali {tag}", led.Name);
        var bobur = Pupil($"Bobur {tag}", led.Name);
        var archived = Pupil($"Arxiv {tag}", led.Name);
        archived.IsArchived = true;
        var doniyor = Pupil($"Doniyor {tag}", other.Name);
        var stranger = Pupil($"Begona {tag}", other.Name);

        await fixture.Api.WithDbAsync(async db =>
        {
            var createdBy = await db.Teachers.Where(t => t.Id == teacherId).Select(t => t.UserId!).SingleAsync();
            track.CreatedBy = createdBy;
            db.Classes.AddRange(led, other);
            db.Students.AddRange(ali, bobur, archived, doniyor, stranger);
            db.StudyGroups.Add(track);
            await db.SaveChangesAsync();

            db.ClassHomeroomTeachers.Add(new ClassHomeroomTeacher { ClassId = led.Id, TeacherId = teacherId, CreatedAt = AppClock.NowInstant });
            db.StudyGroupTeachers.Add(new StudyGroupTeacher { GroupId = track.Id, TeacherId = teacherId });
            db.StudyGroupMembers.Add(new StudyGroupMember
            {
                GroupId = track.Id, StudentId = doniyor.Id, JoinedOn = September, CreatedBy = createdBy, CreatedAt = AppClock.NowInstant,
            });

            // Ali: September unpaid, October 600 000 paid of 1 600 000. Doniyor: 500 000.
            // The archived pupil and the other-class pupil owe too — and must not show.
            var aliOctober = Invoice(ali.Id, October, 1_600_000m);
            db.Invoices.AddRange(
                Invoice(ali.Id, September, 1_600_000m), aliOctober,
                Invoice(doniyor.Id, September, 500_000m),
                Invoice(archived.Id, September, 900_000m),
                Invoice(stranger.Id, September, 700_000m));
            await db.SaveChangesAsync();

            var cashier = new AppUser { FullName = "Kassir " + tag, Role = Roles.Cashier, Email = "kassir." + tag };
            cashier.SetInitialPassword("Test-" + tag);
            db.Users.Add(cashier);
            var shift = new CashShift { CashierId = cashier.Id, OpenedAt = AppClock.NowInstant, OpeningFloat = 0m, Status = CashShiftStatus.Open };
            db.CashShifts.Add(shift);
            await db.SaveChangesAsync();
            var payment = new Payment
            {
                ReceiptNo = 1, StudentId = ali.Id, Amount = 600_000m, Method = PaymentMethod.Cash,
                CashShiftId = shift.Id, CashierId = cashier.Id, ReceivedAt = AppClock.NowInstant,
            };
            db.Payments.Add(payment);
            await db.SaveChangesAsync();
            db.PaymentAllocations.Add(new PaymentAllocation { PaymentId = payment.Id, InvoiceId = aliOctober.Id, Amount = 600_000m });
            await db.SaveChangesAsync();
        });

        return new World(client, led.Name, track.Name, ali.Id, bobur.Id, doniyor.Id, archived.Id, stranger.Id,
            tag, track.CreatedBy);
    }

    private static Student Pupil(string fullName, string className)
    {
        var s = GeneralSettingsFlagsTests.NewStudent(fullName, className, "+998901112233");
        s.Id = Guid.NewGuid().ToString();
        return s;
    }

    private static Invoice Invoice(string studentId, DateOnly month, decimal amount) => new()
    {
        StudentId = studentId,
        CategoryId = TuitionCategory,
        PeriodMonth = month,
        Amount = amount,
        Discount = 0m,
        DueOn = month.AddDays(9),
        Status = InvoiceStatus.Open,
        CreatedAt = AppClock.NowInstant,
    };
}
