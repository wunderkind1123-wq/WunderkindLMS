using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Tests.Fixtures;

namespace SchoolLms.Tests;

// ===========================================================================
//  Kunlik hisobot (client, 2026-11-16): the director's 17:00 PDF — lessons conducted or not, the day's
//  marks and the gamification entries, per teacher and per class.
// ===========================================================================

[Collection(SchoolLmsCollection.Name)]
public class DailyDirectorReportTests(ApiFixture fixture)
{
    [Fact]
    public async Task Day_shows_the_conducted_lesson_its_marks_and_the_points_by_teacher()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var today = AppClock.Today;
        var iso = today.ToString("yyyy-MM-dd");
        var cls = new SchoolClass { Name = $"DR-{tag}", Grade = 6 };
        var subject = new Subject { Name = $"Fizika {tag}" };
        var a = GeneralSettingsFlagsTests.NewStudent($"Aziz {tag}", cls.Name, "+998900000071");
        var b = GeneralSettingsFlagsTests.NewStudent($"Bobur {tag}", cls.Name, "+998900000072");
        var (user, _) = await fixture.Api.SeedUserAsync(Roles.Teacher);

        await fixture.Api.WithDbAsync(async db =>
        {
            db.Classes.Add(cls);
            db.Subjects.Add(subject);
            db.Students.AddRange(a, b);
            await db.SaveChangesAsync();
            var teacher = db.Teachers.Single(t => t.UserId == user.Id);
            var tpl = new ScheduleTemplate { ClassId = cls.Id, Name = "Asosiy " + tag };
            tpl.Lessons.Add(new ScheduleLesson { TemplateId = tpl.Id, Day = 0, Period = 3, SubjectId = subject.Id, TeacherId = teacher.Id });
            db.ScheduleTemplates.Add(tpl);
            db.LessonNotes.Add(new LessonNote
            {
                ClassId = cls.Id, SubjectId = subject.Id, Date = iso, Period = 3, Quarter = 2, Conducted = true, Topic = "Nyuton qonunlari",
            });
            db.JournalEntries.AddRange(
                new JournalEntry { ClassId = cls.Id, SubjectId = subject.Id, StudentId = a.Id, Date = iso, Period = 3, Quarter = 2, Grade = 5 },
                new JournalEntry { ClassId = cls.Id, SubjectId = subject.Id, StudentId = b.Id, Date = iso, Period = 3, Quarter = 2, Grade = 3 });
            db.DisciplinePoints.Add(new DisciplinePoint
            {
                StudentId = a.Id, ReasonId = "r", ReasonName = $"Faol {tag}", Points = 5,
                CreatedAt = iso + "T11:20:00", CreatedBy = teacher.FullName, CreatedByUserId = user.Id,
            });
            await db.SaveChangesAsync();
        });

        DailyDirectorReportModel? model = null;
        await fixture.Api.WithDbAsync(async db => model = await DailyDirectorReport.BuildAsync(db, today));
        Assert.NotNull(model);

        var lesson = Assert.Single(model!.Lessons, l => l.OwnerName == cls.Name);
        Assert.Equal(DailyLessonState.Conducted, lesson.State);
        Assert.True(lesson.HasTopic);
        Assert.Equal(new[] { 5, 3 }, lesson.Grades.OrderByDescending(x => x));

        var row = Assert.Single(model.Teachers, t => t.TeacherId != null && t.Name == user.FullName);
        Assert.Equal(1, row.Conducted);
        Assert.Equal(2, row.Grades);
        Assert.Equal(4.0, row.Average!.Value);
        Assert.Equal(1, row.GameEntries);
        Assert.Equal(0, row.NoTopic);
        Assert.DoesNotContain(model.NoPoints, t => t.TeacherId == row.TeacherId);
        Assert.DoesNotContain(model.NoGrades, t => t.TeacherId == row.TeacherId);

        var classRow = Assert.Single(model.Classes, c => c.Name == cls.Name);
        Assert.Equal((1, 0, 1, 0), (classRow.Five, classRow.Four, classRow.Three, classRow.Two));

        var pdf = new DailyDirectorReportDocument(model).Render();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
    }

    /// <summary>
    /// 2026-12-01 "Raqamlashtirish": a lesson with no topic, today's «2», no gamification point, pupils
    /// left without a mark over the window and a timetable subject with no ish reja — each lands in its list.
    /// </summary>
    [Fact]
    public async Task Control_lists_catch_the_untopiced_lesson_the_two_the_unasked_pupils_and_the_missing_plan()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var today = AppClock.Today;
        string Day(int back) => today.AddDays(-back).ToString("yyyy-MM-dd");
        var cls = new SchoolClass { Name = $"DC-{tag}", Grade = 7 };
        var subject = new Subject { Name = $"Kimyo {tag}" };
        var a = GeneralSettingsFlagsTests.NewStudent($"Anvar {tag}", cls.Name, "+998900000073");
        var b = GeneralSettingsFlagsTests.NewStudent($"Botir {tag}", cls.Name, "+998900000074");
        var c = GeneralSettingsFlagsTests.NewStudent($"Ciroy {tag}", cls.Name, "+998900000075");
        var (user, _) = await fixture.Api.SeedUserAsync(Roles.Teacher);

        await fixture.Api.WithDbAsync(async db =>
        {
            db.Classes.Add(cls);
            db.Subjects.Add(subject);
            db.Students.AddRange(a, b, c);
            await db.SaveChangesAsync();
            var teacher = db.Teachers.Single(t => t.UserId == user.Id);
            var tpl = new ScheduleTemplate { ClassId = cls.Id, Name = "Asosiy " + tag };
            tpl.Lessons.Add(new ScheduleLesson { TemplateId = tpl.Id, Day = 0, Period = 2, SubjectId = subject.Id, TeacherId = teacher.Id });
            db.ScheduleTemplates.Add(tpl);
            // Three lessons in the window; only Anvar is ever marked. Today's lesson has no topic.
            for (var back = 0; back < 3; back++)
                db.LessonNotes.Add(new LessonNote
                {
                    ClassId = cls.Id, SubjectId = subject.Id, Date = Day(back), Period = 2, Quarter = 2, Conducted = true,
                    Topic = back == 0 ? "" : "Atom tuzilishi",
                });
            db.JournalEntries.Add(new JournalEntry
            {
                ClassId = cls.Id, SubjectId = subject.Id, StudentId = a.Id, Date = Day(0), Period = 2, Quarter = 2, Grade = 2,
            });
            await db.SaveChangesAsync();
        });

        DailyDirectorReportModel? model = null;
        await fixture.Api.WithDbAsync(async db => model = await DailyDirectorReport.BuildAsync(db, today));
        Assert.NotNull(model);

        var row = Assert.Single(model!.Teachers, t => t.TeacherId != null && t.Name == user.FullName);
        Assert.Equal(1, row.NoTopic);
        Assert.Contains(model.NoPoints, t => t.TeacherId == row.TeacherId);

        var two = Assert.Single(model.Ctl.Twos, t => t.ClassName == cls.Name);
        Assert.Equal((a.FullName, user.FullName), (two.Student, two.Teacher));

        var unasked = Assert.Single(model.Ctl.Ungraded, u => u.OwnerName == cls.Name);
        Assert.Equal((3, 3, user.FullName), (unasked.Lessons, unasked.Pupils, unasked.Teacher));
        Assert.Equal(new[] { b.FullName, c.FullName }, unasked.Names);

        Assert.Contains(model.Ctl.PlanMissing, p => p.TeacherName == user.FullName && p.SubjectName == subject.Name && p.Owners.Contains(cls.Name));

        var pdf = new DailyDirectorReportDocument(model).Render();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
    }

    [Fact]
    public async Task Pdf_endpoint_needs_the_dailyReport_key()
    {
        using var withKey = await fixture.Api.ClientAsAsync(Roles.Staff, DailyDirectorReportService.PermissionKey);
        var ok = await withKey.GetAsync("/api/admin/daily-report/pdf");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("application/pdf", ok.Content.Headers.ContentType?.MediaType);

        using var without = await fixture.Api.ClientAsAsync(Roles.Staff, "teacherReports");
        Assert.Equal(HttpStatusCode.Forbidden, (await without.GetAsync("/api/admin/daily-report/pdf")).StatusCode);
    }

    [Fact]
    public async Task Nothing_is_sent_before_five_or_without_a_holder()
    {
        using var scope = fixture.Api.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<DailyDirectorReportService>();
        // A Monday at 16:59 — not yet due.
        Assert.Null(await service.RunDueAsync(new DateTime(2026, 11, 16, 16, 59, 0)));
        // Due, but no account holds the key in this world, so nothing goes and nothing is recorded.
        Assert.Equal(0, await service.SendAsync(new DateOnly(2026, 11, 16), actorId: null));
        Assert.False(await service.SentAsync(new DateOnly(2026, 11, 16)));
    }
}
