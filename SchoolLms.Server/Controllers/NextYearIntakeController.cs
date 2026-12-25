using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolLms.Application.Dtos;
using SchoolLms.Application.Services;
using SchoolLms.Domain;
using SchoolLms.Infrastructure.Data;

namespace SchoolLms.Server.Controllers;

/// <summary>Kelgusi yilga yozilish (docs/modules/next-year-intake.md).</summary>
[ApiController]
[Authorize]
[AdminPerm("leads", GatedRead = true)]
[Route("api/admin/leads/next-year")]
public class NextYearIntakeController(AppDbContext db, AuditService audit) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<NextYearIntakeDto>> Get() => await NextYearIntakeQuery.BuildAsync(db);

    [HttpGet("years")]
    public async Task<ActionResult<SchoolYearsDto>> Years() => await NextYearIntakeQuery.YearsAsync(db);

    /// <summary>Kelgusi yil 1-sinflaridagi jami joy.</summary>
    [HttpPut("first-grade-seats")]
    public async Task<IActionResult> SetFirstGradeSeats(FirstGradeSeatsRequest req)
    {
        if (req.Seats is < 0 or > 1000)
            return BadRequest(new { message = "Joylar soni 0 dan 1000 gacha bo'lsin" });

        var year = (await NextYearIntakeQuery.YearsAsync(db)).Next;
        var plan = await db.FirstGradePlans.FindAsync(year);
        var before = plan?.Seats;
        if (plan is null) db.FirstGradePlans.Add(new FirstGradePlan { Year = year, Seats = req.Seats });
        else plan.Seats = req.Seats;
        audit.Record(AuditService.EntityLead, $"first-grade-{year}", "update",
            $"{year} o'quv yili 1-sinf joylari: {before?.ToString() ?? "—"} → {req.Seats}");
        await db.SaveChangesAsync();
        return NoContent();
    }
}
