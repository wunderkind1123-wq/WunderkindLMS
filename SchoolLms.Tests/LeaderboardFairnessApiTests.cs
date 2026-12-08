using System.Text.Json;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Infrastructure.Auth;
using SchoolLms.Tests.Fixtures;

namespace SchoolLms.Tests;

// ===========================================================================
//  The leaderboard end to end (client, 2026-12-07): a pupil away "Kasal" keeps their attendance, one
//  away "Sababsiz" does not; behaviour above 300 is measured against the class's best pupil.
// ===========================================================================

[Collection(SchoolLmsCollection.Name)]
public class LeaderboardFairnessApiTests(ApiFixture fixture)
{
    [Fact]
    public async Task Kasal_davomatni_tushirmaydi_sababsiz_tushiradi_va_ball_sinf_eng_yuqorisiga_nisbatan()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var cls = new SchoolClass { Name = $"F{tag}", Grade = 6 };
        var ill = Pupil($"Kasal {tag}", cls.Name);
        var truant = Pupil($"Sababsiz {tag}", cls.Name);
        var sick = new AbsenceReason { Name = $"Kasal {tag}", Short = $"k{tag}"[..4], Excuse = AbsenceExcuse.Excused };
        var plain = new AbsenceReason { Name = $"Sababsiz {tag}", Short = $"s{tag}"[..4] };

        await fixture.Api.WithDbAsync(async db =>
        {
            var (_, last) = await LeaderboardService.YearAsync(db, AppClock.Today);
            var day = last.ToString("yyyy-MM-dd");
            JournalEntry Entry(Student s, int period, int? grade, string? reason) => new()
            {
                ClassId = cls.Id, SubjectId = $"subj-{tag}", Quarter = 1, StudentId = s.Id, Date = day,
                Period = period, Grade = grade, ReasonId = reason,
            };
            // Ten 4s each, then two lessons away: Kasal for one, Sababsiz for the other.
            db.JournalEntries.AddRange(Enumerable.Range(1, 10).SelectMany(p => new[] { Entry(ill, p, 4, null), Entry(truant, p, 4, null) }));
            db.JournalEntries.AddRange(Entry(ill, 11, null, sick.Id), Entry(ill, 12, null, sick.Id));
            db.JournalEntries.AddRange(Entry(truant, 11, null, plain.Id), Entry(truant, 12, null, plain.Id));
            // Behaviour: 100 + 350 = 450 (the class's best) and 100 + 230 = 330.
            db.DisciplinePoints.AddRange(
                new DisciplinePoint { StudentId = ill.Id, ReasonName = "Faol", Points = 350, CreatedAt = day, CreatedBy = "test" },
                new DisciplinePoint { StudentId = truant.Id, ReasonName = "Faol", Points = 230, CreatedAt = day, CreatedBy = "test" });
            db.AbsenceReasons.AddRange(sick, plain);
            db.Classes.Add(cls);
            db.Students.AddRange(ill, truant);
            await db.SaveChangesAsync();
        });

        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        using var doc = JsonDocument.Parse(await admin.GetStringAsync($"/api/admin/leaderboard?scope=class&id={cls.Id}"));
        var rows = doc.RootElement.GetProperty("rows").EnumerateArray()
            .ToDictionary(r => r.GetProperty("studentId").GetString()!);

        // Kasal: the two lessons are left out (one excused day used); no lesson remains → no attendance part.
        var a = rows[ill.Id];
        Assert.Equal(JsonValueKind.Null, a.GetProperty("attendance").ValueKind);
        Assert.Equal(0, a.GetProperty("absent").GetInt32());
        Assert.Equal(1, a.GetProperty("excusedDays").GetInt32());
        // Sababsiz: both lessons missed → 0%.
        var b = rows[truant.Id];
        Assert.Equal(0, b.GetProperty("attendance").GetDouble());
        Assert.Equal(2, b.GetProperty("absent").GetInt32());
        Assert.Equal(0, b.GetProperty("excusedDays").GetInt32());

        // Full behaviour marks in this class: 450, the best pupil's score.
        Assert.Equal(450, a.GetProperty("behaviourFull").GetInt32());
        Assert.Equal(450, b.GetProperty("behaviourFull").GetInt32());
        Assert.True(a.GetProperty("total").GetDouble() > b.GetProperty("total").GetDouble());
    }

    private static Student Pupil(string fullName, string className)
    {
        var s = GeneralSettingsFlagsTests.NewStudent(fullName, className, "+998901112233");
        s.Id = Guid.NewGuid().ToString();
        return s;
    }
}
