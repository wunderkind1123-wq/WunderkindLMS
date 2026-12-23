using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Tests.Fixtures;

namespace SchoolLms.Tests;

// ===========================================================================
//  No double points (client, 2026-12-22): "bitta darsda bitta sabab bo'yicha ikki marta ball" and
//  "internet xatoligi sabab ikki marta qo'yilib qolishi mumkin".
//    · a teacher gives one reason once per pupil in a lesson (owner + subject + date + period);
//    · a retry with the same request number returns the saved entry;
//    · the office is asked before the very same points within two minutes, and may confirm.
// ===========================================================================

[Collection(SchoolLmsCollection.Name)]
public class DisciplineNoDoubleTests(ApiFixture fixture)
{
    private const string Teacher = "/api/teacher/discipline/points";
    private const string Office = "/api/admin/discipline/points";

    [Fact]
    public async Task Same_reason_in_the_same_lesson_is_refused_and_greyed_out()
    {
        var w = await SeedAsync();
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Pupil, w.Plus, 2, "k1")).StatusCode);
        var again = await Give(w, w.Pupil, w.Plus, 2, "k2");
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains("Bu darsda", await again.Content.ReadAsStringAsync());

        // Another reason, another pupil and the subject's second lesson of the day stay open.
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Pupil, w.Minus, 2, "k3")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Other, w.Plus, 2, "k4")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Pupil, w.Plus, 3, "k5")).StatusCode);

        var sheet = await JsonAsync(await w.T.GetAsync(
            $"{Teacher}?studentId={w.Pupil}&ownerId={w.ClassId}&subjectId={w.SubjectId}&period=2"));
        var taken = sheet.GetProperty("lessonTakenReasonIds").EnumerateArray().Select(x => x.GetString()).ToList();
        Assert.Equal(new[] { w.Plus, w.Minus }.Order(), taken.Order());
        Assert.Equal(3, await CountAsync(w.Pupil));
    }

    [Fact]
    public async Task Retry_with_the_same_number_returns_the_saved_entry()
    {
        var w = await SeedAsync();
        var first = await JsonAsync(await Give(w, w.Pupil, w.Plus, 2, "same"));
        var retry = await JsonAsync(await Give(w, w.Pupil, w.Plus, 2, "same"));
        Assert.False(first.GetProperty("alreadySaved").GetBoolean());
        Assert.True(retry.GetProperty("alreadySaved").GetBoolean());
        Assert.Equal(first.GetProperty("id").GetString(), retry.GetProperty("id").GetString());
        Assert.Equal(1, await CountAsync(w.Pupil));
    }

    [Fact]
    public async Task Retry_of_a_weekly_reason_hears_saved_not_already_given()
    {
        var w = await SeedAsync();
        await fixture.Api.WithDbAsync(async db =>
        {
            (await db.DisciplineReasons.SingleAsync(r => r.Id == w.Plus)).Period = DisciplinePeriod.Week;
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Pupil, w.Plus, 2, "week")).StatusCode);
        Assert.True((await JsonAsync(await Give(w, w.Pupil, w.Plus, 2, "week"))).GetProperty("alreadySaved").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Give(w, w.Pupil, w.Plus, 3, "week2")).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Taps_at_the_same_moment_write_one_entry(bool sameNumber)
    {
        var w = await SeedAsync();
        var answers = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(i => Give(w, w.Pupil, w.Plus, 2, sameNumber ? "tap" : $"tap{i}")));
        Assert.Equal(1, await CountAsync(w.Pupil));
        Assert.All(answers, a => Assert.True(a.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, a.StatusCode.ToString()));
        if (sameNumber) Assert.All(answers, a => Assert.Equal(HttpStatusCode.OK, a.StatusCode));
        else Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
    }

    [Fact]
    public async Task Taken_back_entry_can_be_given_again()
    {
        var w = await SeedAsync();
        var id = (await JsonAsync(await Give(w, w.Pupil, w.Plus, 2, "a"))).GetProperty("id").GetString();
        Assert.True((await w.T.DeleteAsync($"{Teacher}/{id}")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Pupil, w.Plus, 2, "a")).StatusCode);
        Assert.Equal(1, await CountAsync(w.Pupil));
    }

    [Fact]
    public async Task Old_app_without_a_lesson_saves_once_a_day()
    {
        var w = await SeedAsync();
        var body = new { studentId = w.Pupil, reasonId = w.Plus, ownerId = w.ClassId, subjectId = w.SubjectId };
        Assert.Equal(HttpStatusCode.OK, (await w.T.PostAsJsonAsync(Teacher, body)).StatusCode);
        var again = await w.T.PostAsJsonAsync(Teacher, body);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains("qayta oching", await again.Content.ReadAsStringAsync());
        Assert.Equal(1, await CountAsync(w.Pupil));

        // Another reason and another pupil stay open; the reopened app names the lesson and may go on.
        Assert.Equal(HttpStatusCode.OK, (await w.T.PostAsJsonAsync(Teacher, body with { reasonId = w.Minus })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await w.T.PostAsJsonAsync(Teacher, body with { studentId = w.Other })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Pupil, w.Plus, 5, "reopened")).StatusCode);
    }

    [Fact]
    public async Task Old_app_sees_the_entry_of_the_new_app()
    {
        var w = await SeedAsync();
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Pupil, w.Plus, 2, "new")).StatusCode);
        var body = new { studentId = w.Pupil, reasonId = w.Plus, ownerId = w.ClassId, subjectId = w.SubjectId };
        Assert.Equal(HttpStatusCode.Conflict, (await w.T.PostAsJsonAsync(Teacher, body)).StatusCode);
        Assert.Equal(1, await CountAsync(w.Pupil));
    }

    [Fact]
    public async Task Old_app_taps_at_the_same_moment_write_one_entry()
    {
        var w = await SeedAsync();
        var body = new { studentId = w.Pupil, reasonId = w.Plus, ownerId = w.ClassId, subjectId = w.SubjectId };
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => w.T.PostAsJsonAsync(Teacher, body)));
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, answers.Count(a => a.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await CountAsync(w.Pupil));
    }

    [Fact]
    public async Task Office_is_asked_before_the_same_points_and_may_confirm()
    {
        var w = await SeedAsync();
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        Task<HttpResponseMessage> Post(string key, bool confirm = false, string? subjectId = null) =>
            admin.PostAsJsonAsync(Office, new { studentId = w.Pupil, reasonId = w.Plus, requestKey = key, confirm, subjectId });

        Assert.Equal(HttpStatusCode.OK, (await Post("o1")).StatusCode);
        Assert.True((await JsonAsync(await Post("o1"))).GetProperty("alreadySaved").GetBoolean());
        var asked = await Post("o2");
        Assert.Equal(HttpStatusCode.Conflict, asked.StatusCode);
        using (var body = JsonDocument.Parse(await asked.Content.ReadAsStringAsync()))
            Assert.Equal("repeat", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(1, await CountAsync(w.Pupil));
        Assert.Equal(HttpStatusCode.OK, (await Post("o2", confirm: true)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post("o3", subjectId: w.SubjectId)).StatusCode);
        Assert.Equal(3, await CountAsync(w.Pupil));
    }

    [Fact]
    public async Task Class_points_are_not_repeated_by_a_retry()
    {
        var w = await SeedAsync();
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        Task<HttpResponseMessage> Post(string key, bool confirm = false) =>
            admin.PostAsJsonAsync($"{Office}/class", new { classId = w.ClassId, reasonId = w.Plus, requestKey = key, confirm });

        Assert.Equal(2, (await JsonAsync(await Post("c1"))).GetProperty("applied").GetInt32());
        var retry = await JsonAsync(await Post("c1"));
        Assert.True(retry.GetProperty("alreadySaved").GetBoolean());
        Assert.Equal(2, retry.GetProperty("applied").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Post("c2")).StatusCode);
        Assert.Equal(1, await CountAsync(w.Pupil));
        Assert.Equal(HttpStatusCode.OK, (await Post("c2", confirm: true)).StatusCode);
        Assert.Equal(2, await CountAsync(w.Pupil));
    }

    [Fact]
    public async Task Office_edit_onto_a_reason_already_in_the_lesson_is_saved()
    {
        var w = await SeedAsync();
        Assert.Equal(HttpStatusCode.OK, (await Give(w, w.Pupil, w.Plus, 2, "e1")).StatusCode);
        var id = (await JsonAsync(await Give(w, w.Pupil, w.Minus, 2, "e2"))).GetProperty("id").GetString();
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Office}/{id}", new { reasonId = w.Plus, note = "" })).StatusCode);
    }

    // =====================================================================

    private sealed record World(HttpClient T, string ClassId, string SubjectId, string Pupil, string Other, string Plus, string Minus);

    private static Task<HttpResponseMessage> Give(World w, string pupil, string reason, int period, string key) =>
        w.T.PostAsJsonAsync(Teacher, new
        {
            studentId = pupil, reasonId = reason, ownerId = w.ClassId, subjectId = w.SubjectId, period,
            requestKey = $"{w.ClassId[..8]}-{key}",
        });

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<int> CountAsync(string pupil)
    {
        var n = 0;
        await fixture.Api.WithDbAsync(async db => n = await db.DisciplinePoints.CountAsync(p => p.StudentId == pupil));
        return n;
    }

    private async Task<World> SeedAsync()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var cls = new SchoolClass { Name = $"ND-{tag}", Grade = 5 };
        var subject = new Subject { Name = $"Matematika {tag}" };
        var pupil = GeneralSettingsFlagsTests.NewStudent($"Ali {tag}", cls.Name, "+998900000191");
        var other = GeneralSettingsFlagsTests.NewStudent($"Vali {tag}", cls.Name, "+998900000192");
        var (user, _) = await fixture.Api.SeedUserAsync(Roles.Teacher);
        var plus = new DisciplineReason { Name = $"Faol {tag}", Points = 5, OwnerUserIds = [user.Id] };
        var minus = new DisciplineReason { Name = $"Gaplashdi {tag}", Points = -5, OwnerUserIds = [user.Id] };
        await fixture.Api.WithDbAsync(async db =>
        {
            db.Classes.Add(cls);
            db.Subjects.Add(subject);
            db.Students.AddRange(pupil, other);
            db.DisciplineReasons.AddRange(plus, minus);
            var teacher = await db.Teachers.SingleAsync(t => t.UserId == user.Id);
            teacher.Permissions = [TeacherPermissions.Journal];
            db.ClassHomeroomTeachers.Add(new ClassHomeroomTeacher { ClassId = cls.Id, TeacherId = teacher.Id, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        });
        var client = fixture.Api.ClientWithToken(fixture.Api.TokenFor(Roles.Teacher, user.Id, user.FullName, user.Email));
        return new World(client, cls.Id, subject.Id, pupil.Id, other.Id, plus.Id, minus.Id);
    }

}
