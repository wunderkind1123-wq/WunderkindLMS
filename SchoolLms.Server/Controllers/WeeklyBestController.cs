using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolLms.Application.Services;
using SchoolLms.Domain;

namespace SchoolLms.Server.Controllers;

/// <summary>
/// Xabarlar → Namunali o'quvchilar (client, 2026-12-10): the week's best pupil per class, the Faxriy yorliq
/// preview, and the approval that sends them to the parents. Same permission as the other messages.
/// </summary>
[ApiController]
[Authorize]
[AdminPerm("messages")]
[Route("api/admin/weekly-best")]
public class WeeklyBestController(WeeklyBestService service, AuditService audit, SchoolLms.Infrastructure.Data.AppDbContext db) : ControllerBase
{
    private string Uid => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";

    private static DateOnly Monday(string? week) =>
        WeeklyBestService.WeekOf(DateOnly.TryParseExact(week, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : AppClock.Today);

    /// <param name="week">Any day of the week (yyyy-MM-dd); none — this week.</param>
    [HttpGet]
    public async Task<ActionResult<WeeklyBestWeekDto>> Week([FromQuery] string? week, CancellationToken ct) =>
        await service.WeekAsync(Monday(week), ct);

    /// <param name="GroupId">A yo'nalish row (9–11, 2026-12-16); null — a class row.</param>
    /// <param name="RowId">The yo'nalish row entered before (change or clear); null — add one (up to three).</param>
    public sealed record SetRequest(string Week, string? ClassName, string? StudentId, Guid? GroupId = null, Guid? RowId = null);

    [HttpPut]
    public async Task<IActionResult> Set(SetRequest req, CancellationToken ct)
    {
        var error = await service.SetAsync(Monday(req.Week), req.ClassName ?? "", req.StudentId, Uid, req.GroupId, req.RowId, ct);
        return error is null ? NoContent() : BadRequest(new { message = error });
    }

    [HttpGet("{id:guid}/yorliq")]
    public async Task<IActionResult> Yorliq(Guid id, CancellationToken ct) =>
        await service.YorliqAsync(id, ct) is { } png ? File(png, "image/png") : NotFound();

    public sealed record ApproveRequest(string Week);

    /// <summary>"Tasdiqlash va yuborish": every draft row of the week goes to its parents.</summary>
    [HttpPost("approve")]
    public async Task<ActionResult<WeeklyBestApproveResult>> Approve(ApproveRequest req, CancellationToken ct)
    {
        var monday = Monday(req.Week);
        var r = await service.ApproveAsync(monday, Uid, ct);
        if (r.Error is not null) return BadRequest(new { message = r.Error });
        audit.Record("weekly_best", monday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "approve",
            $"Haftaning namunali o'quvchilari ({WeeklyBestService.WeekLabel(monday)}) tasdiqlandi: {r.Pupils} o'quvchi, " +
            $"{r.Sent} chatga yuborildi");
        await db.SaveChangesAsync(ct);
        return r;
    }
}
