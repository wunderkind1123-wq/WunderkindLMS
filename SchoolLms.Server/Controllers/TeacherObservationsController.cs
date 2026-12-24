using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Dtos;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Infrastructure.Data;

namespace SchoolLms.Server.Controllers;

// ===========================================================================
//  RAHBARIYAT KUZATUVI — docs/modules/teacher-observations.md (mijoz, 2026-12-24)
// ===========================================================================
//
//  Rahbariyat kamerani o'z qurilmasida ko'radi va natijani shu yerga yozadi. O'QITUVCHIGA
//  KO'RINMAYDI: bu yo'l faqat admin, superadmin va `teacherObservations` kalitli xodimga
//  ochiq — o'qishi ham (GatedRead), chunki odatiy "har qanday xodim o'qiy oladi" qoidasi
//  bu yerda maxfiylikni buzardi. O'qituvchi roli AdminPerm'dan umuman o'tmaydi.
//
//  O'ZI HAQIDA: o'qituvchi hisobiga bog'langan xodim/admin (teachers.user_id = o'zi) o'sha
//  o'qituvchi haqidagi yozuvlarni ko'rmaydi va yozmaydi — ro'yxatda ham, hisobda ham, rasmda ham.
//
//  Hozircha faqat QAYD: maosh, jarima, reyting, KPI hech biri bu jadvalni o'qimaydi.
// ===========================================================================

/// <summary>Management observations about teachers (<c>/api/admin/teacher-observations</c>).</summary>
[ApiController]
[Authorize(Roles = "admin,superadmin,staff")]
[AdminPerm(TeacherObservationAccess.PermissionKey, GatedRead = true)]
[Route("api/admin/teacher-observations")]
public sealed partial class TeacherObservationsController(AppDbContext db, AuditService audit, IWebHostEnvironment env)
    : ControllerBase
{
    /// <summary>Most rows one list returns; the summary still counts every match.</summary>
    public const int MaxRows = 500;

    private string Uid => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";

    /// <summary>Teacher records linked to the caller's own account — never shown to them.</summary>
    private async Task<List<string>> OwnTeacherIdsAsync(CancellationToken ct)
    {
        var uid = Uid;
        if (uid.Length == 0) return [];
        return await db.Teachers.AsNoTracking().Where(t => t.UserId == uid).Select(t => t.Id).ToListAsync(ct);
    }

    [HttpGet("categories")]
    public ActionResult<IEnumerable<TeacherObservationCategoryDto>> Categories() =>
        TeacherObservationCategories.All.Select(c => new TeacherObservationCategoryDto(c.Key, c.Label, c.Kind)).ToList();

    /// <summary>
    /// Observations, newest first. Filters (all optional): teacher, period (<c>yyyy-MM-dd</c>, inclusive),
    /// category, kind (negative | positive | neutral). The per-teacher summary counts every match.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<TeacherObservationListDto>> List(
        [FromQuery] string? teacherId, [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] string? category, [FromQuery] string? kind, CancellationToken ct)
    {
        if (!TryDay(from, out var fromDay)) return BadRequest(new { message = "Boshlanish sanasi YYYY-MM-DD ko'rinishida bo'lsin" });
        if (!TryDay(to, out var toDay)) return BadRequest(new { message = "Tugash sanasi YYYY-MM-DD ko'rinishida bo'lsin" });

        var own = await OwnTeacherIdsAsync(ct);
        var q = db.TeacherObservations.AsNoTracking().Where(o => !own.Contains(o.TeacherId));
        if (!string.IsNullOrWhiteSpace(teacherId)) q = q.Where(o => o.TeacherId == teacherId);
        if (fromDay is { } f) q = q.Where(o => o.ObservedOn >= f);
        if (toDay is { } t) q = q.Where(o => o.ObservedOn <= t);
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(o => o.Category == category);
        if (!string.IsNullOrWhiteSpace(kind))
        {
            var keys = TeacherObservationCategories.KeysOfKind(kind.Trim());
            q = q.Where(o => keys.Contains(o.Category));
        }

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(o => o.ObservedOn).ThenByDescending(o => o.ObservedTime)
            .ThenByDescending(o => o.CreatedAt).Take(MaxRows).ToListAsync(ct);

        // The summary over EVERY match, not only the rows returned.
        var all = await q.Select(o => new { o.TeacherId, o.Category, o.ObservedOn }).ToListAsync(ct);
        var teacherIds = all.Select(a => a.TeacherId).Distinct().ToList();
        var names = await db.Teachers.AsNoTracking().Where(x => teacherIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.FullName, ct);

        var summary = all.GroupBy(a => a.TeacherId)
            .Select(g => new TeacherObservationTeacherSummaryDto(
                g.Key, names.GetValueOrDefault(g.Key, "—"), g.Count(),
                g.Count(a => TeacherObservationCategories.KindOf(a.Category) == TeacherObservationKinds.Negative),
                g.Count(a => TeacherObservationCategories.KindOf(a.Category) == TeacherObservationKinds.Positive),
                Day(g.Max(a => a.ObservedOn))))
            .OrderByDescending(s => s.Negative).ThenByDescending(s => s.Total).ThenBy(s => s.TeacherName)
            .ToList();

        var items = rows.Select(o => ToDto(o, names.GetValueOrDefault(o.TeacherId, "—"))).ToList();
        return new TeacherObservationListDto(items, summary, total, total > rows.Count);
    }

    [HttpPost]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<TeacherObservationDto>> Create([FromForm] TeacherObservationForm form, IFormFile? photo, CancellationToken ct)
    {
        var teacherId = (form.TeacherId ?? "").Trim();
        var teacher = await db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == teacherId, ct);
        if (teacher is null) return NotFound(new { message = "O'qituvchi topilmadi" });
        if (teacher.UserId is { Length: > 0 } && teacher.UserId == Uid)
            return BadRequest(new { message = "O'zingiz haqingizda kuzatuv yozib bo'lmaydi" });
        if (teacher.IsArchived) return BadRequest(new { message = "O'qituvchi arxivda" });

        var row = new TeacherObservation
        {
            TeacherId = teacher.Id,
            CreatedBy = Uid,
            CreatedByName = await AuthorNameAsync(ct),
            CreatedAt = AppClock.NowInstant,
        };
        if (Apply(row, form) is { } error) return BadRequest(new { message = error });
        if (photo is not null && TeacherObservationFiles.Validate(photo) is { } photoError) return BadRequest(new { message = photoError });

        row.UpdatedAt = row.CreatedAt;
        if (photo is not null) row.PhotoPath = await TeacherObservationFiles.SaveAsync(env, photo, ct);
        db.TeacherObservations.Add(row);
        audit.Record(AuditService.EntityTeacherObservation, row.Id.ToString(), "create",
            $"Rahbariyat kuzatuvi yozildi: {teacher.FullName} — {TeacherObservationCategories.LabelOf(row.Category)}, {Day(row.ObservedOn)}",
            after: Snapshot(row), teacherId: teacher.Id);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            TeacherObservationFiles.Delete(env, row.PhotoPath);
            throw;
        }
        return ToDto(row, teacher.FullName);
    }

    [HttpPut("{id:guid}")]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<TeacherObservationDto>> Update(
        Guid id, [FromForm] TeacherObservationForm form, IFormFile? photo, CancellationToken ct)
    {
        var (row, teacherName) = await FindVisibleAsync(id, ct);
        if (row is null) return NotFound(new { message = "Yozuv topilmadi" });
        if (!TeacherObservationGate.CanEdit(User, row, Uid))
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bu yozuvni faqat uni yozgan xodim yoki admin o'zgartira oladi" });

        var before = Snapshot(row);
        if (Apply(row, form) is { } error) return BadRequest(new { message = error });
        if (photo is not null && TeacherObservationFiles.Validate(photo) is { } photoError) return BadRequest(new { message = photoError });

        var oldPhoto = row.PhotoPath;
        string? newPhoto = null;
        if (photo is not null) row.PhotoPath = newPhoto = await TeacherObservationFiles.SaveAsync(env, photo, ct);
        else if (form.RemovePhoto) row.PhotoPath = null;
        row.UpdatedAt = AppClock.NowInstant;

        audit.Record(AuditService.EntityTeacherObservation, row.Id.ToString(), "update",
            $"Rahbariyat kuzatuvi o'zgardi: {teacherName} — {TeacherObservationCategories.LabelOf(row.Category)}, {Day(row.ObservedOn)}",
            before: before, after: Snapshot(row), teacherId: row.TeacherId);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            TeacherObservationFiles.Delete(env, newPhoto);
            throw;
        }
        if (oldPhoto != row.PhotoPath) TeacherObservationFiles.Delete(env, oldPhoto);
        return ToDto(row, teacherName);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var (row, teacherName) = await FindVisibleAsync(id, ct);
        if (row is null) return NotFound(new { message = "Yozuv topilmadi" });
        if (!TeacherObservationGate.CanEdit(User, row, Uid))
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bu yozuvni faqat uni yozgan xodim yoki admin o'chira oladi" });

        db.TeacherObservations.Remove(row);
        audit.Record(AuditService.EntityTeacherObservation, row.Id.ToString(), "delete",
            $"Rahbariyat kuzatuvi o'chirildi: {teacherName} — {TeacherObservationCategories.LabelOf(row.Category)}, {Day(row.ObservedOn)}",
            before: Snapshot(row), teacherId: row.TeacherId);
        await db.SaveChangesAsync(ct);
        TeacherObservationFiles.Delete(env, row.PhotoPath);
        return NoContent();
    }

    /// <summary>The photo, through the authenticated client — the file is never public.</summary>
    [HttpGet("{id:guid}/photo")]
    public async Task<IActionResult> Photo(Guid id, CancellationToken ct)
    {
        var (row, _) = await FindVisibleAsync(id, ct, track: false);
        if (TeacherObservationFiles.FullPath(env, row?.PhotoPath) is not { } full) return NotFound(new { message = "Rasm topilmadi" });
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(full, TeacherObservationFiles.ContentType(full));
    }

    // ----- helpers -------------------------------------------------------------------------------------

    /// <summary>The row and its teacher's name — null when missing or about the caller themself.</summary>
    private async Task<(TeacherObservation? Row, string TeacherName)> FindVisibleAsync(Guid id, CancellationToken ct, bool track = true)
    {
        var set = track ? db.TeacherObservations : db.TeacherObservations.AsNoTracking();
        var row = await set.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (row is null) return (null, "");
        var teacher = await db.Teachers.AsNoTracking().Where(t => t.Id == row.TeacherId)
            .Select(t => new { t.FullName, t.UserId }).FirstOrDefaultAsync(ct);
        if (teacher?.UserId is { Length: > 0 } owner && owner == Uid) return (null, "");
        return (row, teacher?.FullName ?? "—");
    }

    private async Task<string> AuthorNameAsync(CancellationToken ct)
    {
        var uid = Uid;
        var name = await db.Users.AsNoTracking().Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        name = string.IsNullOrWhiteSpace(name) ? User.FindFirst(ClaimTypes.Name)?.Value : name;
        name = string.IsNullOrWhiteSpace(name) ? "—" : name.Trim();
        return name.Length > 200 ? name[..200] : name;
    }

    /// <summary>Validates <paramref name="form"/> and copies it onto <paramref name="row"/>; an Uzbek message on error.</summary>
    private static string? Apply(TeacherObservation row, TeacherObservationForm form)
    {
        if (!DateOnly.TryParseExact((form.ObservedOn ?? "").Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var day))
            return "Sanani kiriting (YYYY-MM-DD)";
        if (day > AppClock.Today) return "Sana kelajakda bo'lmasin";
        if (day < AppClock.Today.AddYears(-2)) return "Sana juda eski";

        var time = string.IsNullOrWhiteSpace(form.ObservedTime) ? null : form.ObservedTime.Trim();
        if (time is not null && !TimeRx().IsMatch(time)) return "Vaqt SS:DD ko'rinishida bo'lsin (masalan 09:15)";

        var category = TeacherObservationCategories.Find((form.Category ?? "").Trim());
        if (category is null) return "Toifani tanlang";

        var note = Clip(form.Note, 2000);
        if (category.Key == TeacherObservationCategories.Other && note is null) return "«Boshqa» uchun izoh yozing";

        row.ObservedOn = day;
        row.ObservedTime = time;
        row.Category = category.Key;
        row.Place = Clip(form.Place, 120);
        row.Note = note;
        return null;
    }

    private static string? Clip(string? value, int max)
    {
        var v = value?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }

    private static bool TryDay(string? value, out DateOnly? day)
    {
        day = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return false;
        day = d;
        return true;
    }

    private static string Day(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private TeacherObservationDto ToDto(TeacherObservation o, string teacherName) => new(
        o.Id, o.TeacherId, teacherName, Day(o.ObservedOn), o.ObservedTime,
        o.Category, TeacherObservationCategories.LabelOf(o.Category), TeacherObservationCategories.KindOf(o.Category),
        o.Place, o.Note, o.PhotoPath is not null, o.CreatedByName, o.CreatedAt, o.UpdatedAt,
        TeacherObservationGate.CanEdit(User, o, Uid));

    private static object Snapshot(TeacherObservation o) => new
    {
        o.TeacherId, ObservedOn = Day(o.ObservedOn), o.ObservedTime, o.Category, o.Place, o.Note,
        HasPhoto = o.PhotoPath is not null,
    };

    [GeneratedRegex(@"^([01][0-9]|2[0-3]):[0-5][0-9]$")]
    private static partial Regex TimeRx();
}

/// <summary>Multipart form of one observation (the photo travels beside it as <c>photo</c>).</summary>
public sealed class TeacherObservationForm
{
    public string? TeacherId { get; set; }
    /// <summary>"yyyy-MM-dd".</summary>
    public string? ObservedOn { get; set; }
    /// <summary>"HH:mm" or empty.</summary>
    public string? ObservedTime { get; set; }
    public string? Category { get; set; }
    public string? Place { get; set; }
    public string? Note { get; set; }
    /// <summary>On update: drop the attached photo (ignored when a new photo is sent).</summary>
    public bool RemovePhoto { get; set; }
}
