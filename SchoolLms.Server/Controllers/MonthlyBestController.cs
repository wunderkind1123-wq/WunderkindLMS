using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolLms.Application.Services;
using SchoolLms.Domain;

namespace SchoolLms.Server.Controllers;

/// <summary>
/// Xabarlar → Oyning namunalilari (client, 2026-12-15): the month's best pupil per class, the Tashakkurnoma
/// preview, and the approval that sends them to the parents. Same permission as the other messages.
/// </summary>
[ApiController]
[Authorize]
[AdminPerm("messages")]
[Route("api/admin/monthly-best")]
public class MonthlyBestController(MonthlyBestService service, AuditService audit, SchoolLms.Infrastructure.Data.AppDbContext db) : ControllerBase
{
    private string Uid => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";

    /// <summary>The month of <paramref name="month"/> (yyyy-MM-dd, any day); none — the month just ended.</summary>
    private static DateOnly First(string? month) =>
        DateOnly.TryParseExact(month, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? MonthlyBestService.MonthOf(d)
            : MonthlyBestService.MonthOf(AppClock.Today).AddMonths(-1);

    [HttpGet]
    public async Task<ActionResult<MonthlyBestMonthDto>> Month([FromQuery] string? month, CancellationToken ct) =>
        await service.MonthAsync(First(month), ct);

    /// <param name="GroupId">A yo'nalish row (9–11, 2026-12-16); null — a class row.</param>
    /// <param name="RowId">The yo'nalish row entered before (change or clear); null — add one (up to three).</param>
    public sealed record SetRequest(string Month, string? ClassName, string? StudentId, Guid? GroupId = null, Guid? RowId = null);

    [HttpPut]
    public async Task<IActionResult> Set(SetRequest req, CancellationToken ct)
    {
        var error = await service.SetAsync(First(req.Month), req.ClassName ?? "", req.StudentId, Uid, req.GroupId, req.RowId, ct);
        return error is null ? NoContent() : BadRequest(new { message = error });
    }

    [HttpGet("{id:guid}/tashakkurnoma")]
    public async Task<IActionResult> Tashakkurnoma(Guid id, CancellationToken ct) =>
        await service.TashakkurnomaAsync(id, ct) is { } png ? File(png, "image/png") : NotFound();

    public sealed record ApproveRequest(string Month);

    /// <summary>"Tasdiqlash va yuborish": every draft row of the month goes to its parents.</summary>
    [HttpPost("approve")]
    public async Task<ActionResult<WeeklyBestApproveResult>> Approve(ApproveRequest req, CancellationToken ct)
    {
        var first = First(req.Month);
        var r = await service.ApproveAsync(first, Uid, ct);
        if (r.Error is not null) return BadRequest(new { message = r.Error });
        audit.Record("monthly_best", first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "approve",
            $"Oyning namunali o'quvchilari ({MonthlyBestService.MonthLabel(first)}) tasdiqlandi: {r.Pupils} o'quvchi, " +
            $"{r.Sent} chatga yuborildi");
        await db.SaveChangesAsync(ct);
        return r;
    }
}
