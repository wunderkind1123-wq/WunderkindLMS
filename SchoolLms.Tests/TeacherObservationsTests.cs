using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SchoolLms.Application.Dtos;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Server.Controllers;
using SchoolLms.Tests.Fixtures;

namespace SchoolLms.Tests;

/// <summary>
/// Rahbariyat kuzatuvi (mijoz, 2026-12-24: "o'qituvchi profiliga yozib borish, lekin o'qituvchida
/// ko'rinmasin — faqat rahbariyat uchun"). docs/modules/teacher-observations.md. The tests are about the
/// PRIVACY rule first: who can read, who can write, the caller's own record, the photo and the audit log.
/// </summary>
[Collection(SchoolLmsCollection.Name)]
public class TeacherObservationsTests(ApiFixture fixture)
{
    private const string Url = "/api/admin/teacher-observations";
    private const string Key = TeacherObservationAccess.PermissionKey;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string Today => AppClock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<Teacher> SeedTeacherAsync(string? userId = null)
    {
        var teacher = new Teacher { FullName = $"Ustoz {Guid.NewGuid():N}"[..20], UserId = userId };
        await fixture.Api.WithDbAsync(async db =>
        {
            db.Teachers.Add(teacher);
            await db.SaveChangesAsync();
        });
        return teacher;
    }

    private async Task<(HttpClient Client, AppUser User)> StaffAsync(params string[] permissions)
    {
        var (user, _) = await fixture.Api.SeedUserAsync(Roles.Staff, permissions: permissions);
        return (fixture.Api.ClientWithToken(fixture.Api.TokenFor(Roles.Staff, user.Id, user.FullName, user.Email)), user);
    }

    private static MultipartFormDataContent Form(
        string teacherId, string category = "late", string? note = null, string? day = null, bool withPhoto = false)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(teacherId), "teacherId" },
            { new StringContent(day ?? Today), "observedOn" },
            { new StringContent("09:15"), "observedTime" },
            { new StringContent(category), "category" },
            { new StringContent("2-qavat, 21-xona"), "place" },
        };
        if (note is not null) form.Add(new StringContent(note), "note");
        if (withPhoto)
        {
            var photo = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4]);
            photo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(photo, "photo", "kamera.jpg");
        }
        return form;
    }

    private static async Task<TeacherObservationDto> CreatedAsync(HttpResponseMessage res)
    {
        Assert.True(res.StatusCode == HttpStatusCode.OK, $"{(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return (await res.Content.ReadFromJsonAsync<TeacherObservationDto>(Json))!;
    }

    [Fact]
    public async Task Oqituvchi_va_kalitsiz_xodim_kira_olmaydi()
    {
        var teacher = await SeedTeacherAsync();
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        await CreatedAsync(await admin.PostAsync(Url, Form(teacher.Id, note: "sinf bo'sh qoldi")));

        // A teacher never reaches the section — not even with a staff-like key on the account.
        using var asTeacher = await fixture.Api.ClientAsAsync(Roles.Teacher, Key);
        Assert.Equal(HttpStatusCode.Forbidden, (await asTeacher.GetAsync($"{Url}?teacherId={teacher.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await asTeacher.GetAsync($"{Url}/categories")).StatusCode);

        // Any other staff key reads most admin sections — not this one (gated read).
        var (other, _) = await StaffAsync("teachers", "staff", "cameras", "lessonAnalysis");
        using (other)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(Url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync(Url, Form(teacher.Id))).StatusCode);
        }

        using var anonymous = fixture.Api.AnonymousClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Korish_kaliti_oqiydi_yoza_olmaydi()
    {
        var teacher = await SeedTeacherAsync();
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        var row = await CreatedAsync(await admin.PostAsync(Url, Form(teacher.Id)));

        var (viewer, _) = await StaffAsync(Key + Roles.ViewSuffix);
        using (viewer)
        {
            var list = await viewer.GetFromJsonAsync<TeacherObservationListDto>($"{Url}?teacherId={teacher.Id}", Json);
            var item = Assert.Single(list!.Items);
            Assert.Equal(row.Id, item.Id);
            Assert.False(item.CanEdit);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsync(Url, Form(teacher.Id))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.DeleteAsync($"{Url}/{row.Id}")).StatusCode);
        }
    }

    [Fact]
    public async Task Tolik_kalit_yozadi_rasm_faqat_yopiq_yol_bilan()
    {
        var teacher = await SeedTeacherAsync();
        var (writer, writerUser) = await StaffAsync(Key);
        using (writer)
        {
            var row = await CreatedAsync(await writer.PostAsync(Url, Form(teacher.Id, "phone", withPhoto: true)));
            Assert.True(row.HasPhoto);
            Assert.True(row.CanEdit);
            Assert.Equal(TeacherObservationKinds.Negative, row.Kind);
            Assert.Equal(writerUser.FullName, row.AuthorName);

            var photo = await writer.GetAsync($"{Url}/{row.Id}/photo");
            Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
            Assert.Equal("image/jpeg", photo.Content.Headers.ContentType?.MediaType);

            // The file sits under uploads/private — never served statically.
            string? path = null;
            await fixture.Api.WithDbAsync(async db =>
                path = (await db.TeacherObservations.FindAsync(row.Id))?.PhotoPath);
            Assert.StartsWith("private/observations/", path);
            using var anonymous = fixture.Api.AnonymousClient();
            Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/uploads/{path}")).StatusCode);

            var (other, _) = await StaffAsync("teachers");
            using (other)
                Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"{Url}/{row.Id}/photo")).StatusCode);
        }
    }

    [Fact]
    public async Task Ozi_haqidagi_yozuvni_korolmaydi_va_yozolmaydi()
    {
        var (deputy, deputyUser) = await StaffAsync(Key);
        var self = await SeedTeacherAsync(userId: deputyUser.Id);
        var colleague = await SeedTeacherAsync();

        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        var aboutSelf = await CreatedAsync(await admin.PostAsync(Url, Form(self.Id, "late", withPhoto: true)));
        await CreatedAsync(await admin.PostAsync(Url, Form(colleague.Id, "late")));

        using (deputy)
        {
            var mine = await deputy.GetFromJsonAsync<TeacherObservationListDto>($"{Url}?teacherId={self.Id}", Json);
            Assert.Empty(mine!.Items);
            Assert.Equal(0, mine.Total);

            var all = await deputy.GetFromJsonAsync<TeacherObservationListDto>(Url, Json);
            Assert.DoesNotContain(all!.Items, o => o.TeacherId == self.Id);
            Assert.DoesNotContain(all.Teachers, t => t.TeacherId == self.Id);
            Assert.Contains(all.Items, o => o.TeacherId == colleague.Id);

            Assert.Equal(HttpStatusCode.NotFound, (await deputy.GetAsync($"{Url}/{aboutSelf.Id}/photo")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await deputy.DeleteAsync($"{Url}/{aboutSelf.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await deputy.PostAsync(Url, Form(self.Id))).StatusCode);
        }
    }

    [Fact]
    public async Task Audit_jurnalida_faqat_ruxsati_borlarga_korinadi()
    {
        var teacher = await SeedTeacherAsync();
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        await CreatedAsync(await admin.PostAsync(Url, Form(teacher.Id, note: "maxfiy izoh")));

        static bool HasObservation(string body) => body.Contains(AuditService.EntityTeacherObservation, StringComparison.Ordinal);

        // The per-record history is open to every staff account — the observation rows are not.
        var (plain, _) = await StaffAsync("teachers");
        using (plain)
            Assert.False(HasObservation(await plain.GetStringAsync($"/api/admin/audit?teacherId={teacher.Id}")));

        // Even the audit screen's own key does not open them.
        var (auditor, _) = await StaffAsync(AuditAccess.Permission);
        using (auditor)
            Assert.False(HasObservation(await auditor.GetStringAsync($"/api/admin/audit/log?teacherId={teacher.Id}")));

        var (manager, _) = await StaffAsync(AuditAccess.Permission, Key + Roles.ViewSuffix);
        using (manager)
            Assert.True(HasObservation(await manager.GetStringAsync($"/api/admin/audit/log?teacherId={teacher.Id}")));

        Assert.True(HasObservation(await admin.GetStringAsync($"/api/admin/audit?teacherId={teacher.Id}")));
    }

    [Fact]
    public async Task Faqat_muallif_yoki_admin_ozgartiradi()
    {
        var teacher = await SeedTeacherAsync();
        var (author, _) = await StaffAsync(Key);
        var (colleague, _) = await StaffAsync(Key);
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);
        using (author)
        using (colleague)
        {
            var row = await CreatedAsync(await author.PostAsync(Url, Form(teacher.Id, "late")));

            var list = await colleague.GetFromJsonAsync<TeacherObservationListDto>($"{Url}?teacherId={teacher.Id}", Json);
            Assert.False(Assert.Single(list!.Items).CanEdit);
            Assert.Equal(HttpStatusCode.Forbidden, (await colleague.PutAsync($"{Url}/{row.Id}", Form(teacher.Id, "phone"))).StatusCode);

            var edited = await CreatedAsync(await author.PutAsync($"{Url}/{row.Id}", Form(teacher.Id, "good_lesson")));
            Assert.Equal(TeacherObservationKinds.Positive, edited.Kind);

            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{Url}/{row.Id}")).StatusCode);
        }
    }

    [Fact]
    public async Task Notogri_malumot_rad_etiladi()
    {
        var teacher = await SeedTeacherAsync();
        using var admin = await fixture.Api.ClientAsAsync(Roles.Admin);

        // "Boshqa" says nothing without words.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(Url, Form(teacher.Id, "other"))).StatusCode);
        await CreatedAsync(await admin.PostAsync(Url, Form(teacher.Id, "other", note: "Darsda ovqatlandi")));

        var tomorrow = AppClock.Today.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(Url, Form(teacher.Id, day: tomorrow))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(Url, Form(teacher.Id, "yoq_toifa"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(Url, Form("yoq-oqituvchi"))).StatusCode);
    }
}
