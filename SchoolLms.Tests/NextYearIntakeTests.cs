using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Dtos;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Infrastructure.Data;
using SchoolLms.Tests.Fixtures;

namespace SchoolLms.Tests;

/// <summary>Kelgusi yilga yozilish (docs/modules/next-year-intake.md).</summary>
[Collection(SchoolLmsCollection.Name)]
public class NextYearIntakeTests(ApiFixture fixture)
{
    private const string Url = "/api/admin/leads/next-year";
    private AppDbContext NewDb() => PostgresFixture.NewContext(fixture.Database.OwnerConnectionString);

    [Theory]
    [InlineData("", 2026, 12, 25, "2026-2027")]
    [InlineData(null, 2027, 8, 31, "2026-2027")]
    [InlineData(null, 2027, 9, 1, "2027-2028")]
    [InlineData("2027/2028", 2027, 6, 20, "2027-2028")] // yil iyunda almashtirilgan
    [InlineData("2027/2029", 2026, 12, 25, "2026-2027")] // noto'g'ri yozuv — sana bo'yicha
    public void Joriy_yil(string? stored, int y, int m, int d, string expected) =>
        Assert.Equal(expected, SchoolYears.Current(stored, new DateOnly(y, m, d)));

    [Theory]
    [InlineData("Rad qildi", true)]
    [InlineData("RAD", true)]
    [InlineData("Radio reklama", false)]
    [InlineData("Shartnoma tuzdi", false)]
    public void Rad_ustuni_soz_boyicha_topiladi(string title, bool expected) =>
        Assert.Equal(expected, NextYearIntakeQuery.IsRejectedStage(title));

    private async Task<string> StageAsync(string title)
    {
        await using var db = NewDb();
        var stage = new LeadStage { Title = title, Color = "blue", Order = 900 };
        db.LeadStages.Add(stage);
        await db.SaveChangesAsync();
        return stage.Id;
    }

    private static object Body(string name, string stage, int grade, string? year) => new
    {
        fullName = name, gender = "male", birthDate = "2020-03-14", parentFullName = "Karimov Aziz",
        parentPhone = "+998901234567", targetGrade = grade, note = "", stage, targetYear = year,
    };

    private static async Task<NextYearIntakeDto> GetAsync(HttpClient c) =>
        (await c.GetFromJsonAsync<NextYearIntakeDto>(Url))!;

    [Fact]
    public async Task Joy_hisobi_kotariladigan_sinf_va_yozilganlardan()
    {
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        var before = await GetAsync(admin);
        var tag = Guid.NewGuid().ToString("N")[..6];
        await using (var db = NewDb())
        {
            // 7-sinf va uning o'quvchilari faqat farq (delta) bo'yicha tekshiriladi: baza umumiy.
            await db.Classes.Where(c => c.Grade == 7 && c.Capacity == null)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Capacity, (short)20));
            before = await GetAsync(admin);
            db.Classes.Add(new SchoolClass { Name = $"7-{tag}", Grade = 7, Capacity = 10 });
            db.Students.Add(new Student { FullName = $"Bor {tag}", ClassName = $"7-{tag}" });
            db.Students.Add(new Student { FullName = $"Arxiv {tag}", ClassName = $"7-{tag}", IsArchived = true });
            await db.SaveChangesAsync();
        }
        var open = await StageAsync("Bog'lanildi");
        var rejected = await StageAsync("Rad qildi");
        foreach (var body in new[]
                 {
                     Body($"A {tag}", open, 8, before.NextYear), Body($"B {tag}", rejected, 8, before.NextYear),
                     Body($"C {tag}", open, 8, before.CurrentYear), Body($"D {tag}", open, 8, null),
                 })
            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/api/admin/leads", body)).StatusCode);

        var after = await GetAsync(admin);
        var (b, a) = (before.Grades.Single(g => g.Grade == 8), after.Grades.Single(g => g.Grade == 8));
        Assert.Equal((b.Seats ?? 0) + 10, a.Seats);
        Assert.Equal(b.Staying + 1, a.Staying);
        Assert.Equal(b.Applied + 1, a.Applied); // rad qilingan, bu yilgi va yilsiz lid sanalmaydi
        Assert.Equal(a.Seats - a.Staying - a.Applied, a.Left);
        Assert.Equal(before.LeadsWithoutYear + 1, after.LeadsWithoutYear);
        Assert.True(after.Leads.Single(l => l.FullName == $"B {tag}").Rejected);
        Assert.DoesNotContain(after.Leads, l => l.FullName == $"C {tag}");

        await using (var db = NewDb())
        {
            db.Classes.Add(new SchoolClass { Name = $"7x{tag}", Grade = 7 }); // sig'imi yo'q
            await db.SaveChangesAsync();
        }
        var unknown = (await GetAsync(admin)).Grades.Single(g => g.Grade == 8);
        Assert.Null(unknown.Seats);
        Assert.Null(unknown.Left);
        await using (var db = NewDb())
            await db.Classes.Where(c => c.Name == $"7x{tag}").ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Birinchi_sinf_joyi_saqlanadi()
    {
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        foreach (var seats in new[] { 48, 72 })
        {
            var r = await admin.PutAsJsonAsync($"{Url}/first-grade-seats", new { seats });
            Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
            var dto = await GetAsync(admin);
            Assert.True(dto.FirstGradeSeatsPlanned);
            Assert.Equal(seats, dto.Grades[0].Seats);
            Assert.Equal(0, dto.Grades[0].Staying);
        }
        var bad = await admin.PutAsJsonAsync($"{Url}/first-grade-seats", new { seats = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Yil_tahrirda_saqlanadi_ochiriladi_va_eski_oyna_ochirib_yubormaydi()
    {
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        var stage = await StageAsync("Yil");
        var created = await (await admin.PostAsJsonAsync("/api/admin/leads", Body("Yil", stage, 1, "2027-2028")))
            .Content.ReadFromJsonAsync<Lead>();
        var url = $"/api/admin/leads/{created!.Id}";

        async Task<string?> PutAsync(string? year)
        {
            Assert.Equal(HttpStatusCode.NoContent,
                (await admin.PutAsJsonAsync(url, Body("Yil", stage, 1, year))).StatusCode);
            await using var db = NewDb();
            return (await db.Leads.AsNoTracking().SingleAsync(l => l.Id == created.Id)).TargetYear;
        }

        Assert.Equal("2027-2028", await PutAsync(null));
        Assert.Null(await PutAsync(""));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync(url, Body("Yil", stage, 1, "2027-2029"))).StatusCode);
    }

    [Fact]
    public async Task Oqituvchi_kora_olmaydi()
    {
        using var teacher = await fixture.Api.ClientAsAsync(Roles.Teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await teacher.GetAsync(Url)).StatusCode);
    }
}
