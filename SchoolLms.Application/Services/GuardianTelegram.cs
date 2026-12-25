using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

/// <summary>
/// Vasiyga Telegram orqali yetib borish mumkinmi. Oilalar odatda FARZANDINING logini bilan
/// kiradi, ya'ni bog'lanish vasiyda emas, o'quvchida turadi. Faqat vasiy akkauntiga qaralsa,
/// "Ota-onalar" ekrani hammani "bog'lanmagan" deb ko'rsatadi. O'quvchilar ro'yxatidagi ta'rif
/// bilan bir xil manbalar: <see cref="StudentListQuery"/>.
/// </summary>
/// <param name="Own">Vasiyning o'zi: akkaunti bog'langan yoki botda aynan o'z raqamini ulashgan.</param>
/// <param name="ViaChild">
/// Faqat farzandi orqali: kim kirgani (ota, ona yoki bolaning o'zi) noma'lum. <see cref="Own"/> bilan
/// kesishmaydi. Arxivdagi farzand hisobga olinmaydi.
/// </param>
public sealed record GuardianTelegram(HashSet<string> Own, HashSet<string> ViaChild)
{
    public bool IsLinked(string guardianId) => Own.Contains(guardianId) || ViaChild.Contains(guardianId);

    /// <summary>To'plamli so'rovlar — vasiy soniga bog'liq emas (N+1 yo'q).</summary>
    public static async Task<GuardianTelegram> ForAsync(
        IAppDbContext db, IReadOnlyCollection<Guardian> guardians, CancellationToken ct = default)
    {
        var ids = guardians.Select(g => g.Id).ToList();
        var children = await (from l in db.StudentGuardians.AsNoTracking()
                              join s in db.Students.AsNoTracking() on l.StudentId equals s.Id
                              where ids.Contains(l.GuardianId) && !s.IsArchived
                              select new { l.GuardianId, s.Id, s.UserId }).ToListAsync(ct);

        var userIds = guardians.Select(g => g.UserId).Concat(children.Select(c => c.UserId))
            .OfType<string>().Distinct().ToList();
        var accounts = (await db.TelegramAccounts.AsNoTracking()
                .Where(a => userIds.Contains(a.UserId))
                .Select(a => a.UserId).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var studentIds = children.Select(c => c.Id).Distinct().ToList();
        var registrations = (await db.TelegramRegistrations.AsNoTracking()
                .Where(r => studentIds.Contains(r.StudentId))
                .Select(r => new { r.StudentId, r.Phone }).ToListAsync(ct))
            .ToLookup(r => r.StudentId, r => PhoneUtil.Key(r.Phone), StringComparer.Ordinal);

        var childrenOf = children.ToLookup(c => c.GuardianId, StringComparer.Ordinal);
        var own = new HashSet<string>(StringComparer.Ordinal);
        var viaChild = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in guardians)
        {
            var kids = childrenOf[g.Id].ToList();
            var phone = PhoneUtil.Key(g.Phone);
            if ((g.UserId is not null && accounts.Contains(g.UserId))
                || (phone.Length > 0 && kids.Any(k => registrations[k.Id].Contains(phone))))
                own.Add(g.Id);
            else if (kids.Any(k => registrations.Contains(k.Id) || (k.UserId is not null && accounts.Contains(k.UserId))))
                viaChild.Add(g.Id);
        }

        return new GuardianTelegram(own, viaChild);
    }
}
