using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Application.Services;
using SchoolLms.Domain;

namespace SchoolLms.Application.Billing;

/// <summary>
/// The <c>{tarkib}</c> token (client, 2026-12-02): a pupil's bill for a month, one line per category —
/// "• O'qish to'lovi — 1 690 000 so'm". The payable sum (after the discount) only, and a category the
/// discount fully covers is left out. Plain text; the caller escapes it for Telegram HTML.
/// Used by the "new month bill" message, announcements and staff templates alike.
/// </summary>
public static class MonthBillLines
{
    public const string Token = "{tarkib}";

    /// <summary>Pupil id → the lines, joined with "\n". A pupil with nothing to pay in the month is absent.</summary>
    public static async Task<Dictionary<string, string>> ForManyAsync(
        IAppDbContext db, IReadOnlyCollection<string> studentIds, DateOnly month, CancellationToken ct = default)
    {
        if (studentIds.Count == 0) return new(StringComparer.Ordinal);
        var monthStart = new DateOnly(month.Year, month.Month, 1);
        var ids = studentIds.ToList();
        var rows = await (
            from i in db.Invoices.AsNoTracking()
            join c in db.FeeCategories.AsNoTracking() on i.CategoryId equals c.Id
            where ids.Contains(i.StudentId) && i.PeriodMonth == monthStart && i.Status != InvoiceStatus.Void
            select new { i.StudentId, c.Code, c.Name, Payable = i.Amount - i.Discount })
            .ToListAsync(ct);

        return rows
            .Where(r => r.Payable > 0m)
            .GroupBy(r => r.StudentId, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                // Tuition first — it is the bill; the rest by name.
                g => string.Join('\n', g
                    .OrderBy(r => r.Code == FeeCategoryCode.Tuition ? 0 : 1)
                    .ThenBy(r => r.Name, StringComparer.Ordinal)
                    .Select(r => $"• {r.Name} — {AutoMessageService.Money(r.Payable)} so'm")),
                StringComparer.Ordinal);
    }
}
