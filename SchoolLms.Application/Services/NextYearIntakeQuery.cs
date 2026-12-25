using Microsoft.EntityFrameworkCore;
using SchoolLms.Application.Abstractions;
using SchoolLms.Application.Dtos;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

/// <summary>
/// Kelgusi yilga yozilish hisoboti (docs/modules/next-year-intake.md). Taxmin: har sinf o'z sig'imi va
/// o'quvchilari bilan bittaga ko'tariladi — "Yangi o'quv yiliga o'tish" ham aynan shunday qiladi.
/// </summary>
public static class NextYearIntakeQuery
{
    private const int MaxGrade = 11;

    public static async Task<SchoolYearsDto> YearsAsync(IAppDbContext db)
    {
        var stored = await db.SchoolMeta.Select(m => m.CurrentYear).FirstOrDefaultAsync();
        var current = SchoolYears.Current(stored, AppClock.Today);
        return new SchoolYearsDto(current, SchoolYears.Next(current));
    }

    /// <summary>
    /// Bazada "rad etildi" bayrog'i yo'q, ustunlarni maktab o'zi nomlaydi. Shuning uchun nomida "rad" SO'ZI
    /// bor ustun ("Rad qildi", "Rad etdi") rad deb olinadi; bunday lid ro'yxatdan yashirilmaydi.
    /// </summary>
    public static bool IsRejectedStage(string title) =>
        title.Split([' ', '-', '/', ',', '.', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
            .Any(w => w.Equals("rad", StringComparison.OrdinalIgnoreCase));

    public static async Task<NextYearIntakeDto> BuildAsync(IAppDbContext db)
    {
        var years = await YearsAsync(db);
        var classes = await db.Classes.AsNoTracking().Where(c => !c.IsArchived)
            .Select(c => new { c.Name, c.Grade, c.Capacity }).ToListAsync();
        var pupils = await db.Students.AsNoTracking().Where(s => !s.IsArchived && s.ClassName != "")
            .GroupBy(s => s.ClassName).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        var stages = await db.LeadStages.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Title);

        var leads = (await db.Leads.AsNoTracking().Where(l => l.TargetYear == years.Next).ToListAsync())
            .Select(l =>
            {
                var stage = stages.GetValueOrDefault(l.Stage, "");
                return new NextYearLeadDto(l.Id, l.FullName, l.BirthDate, l.ParentFullName, l.ParentPhone,
                    l.TargetGrade, l.Note, stage,
                    l.AdmissionStatus == LeadAdmissionStatus.Rejected || IsRejectedStage(stage));
            })
            .OrderBy(l => l.TargetGrade).ThenBy(l => l.FullName).ToList();

        var plan = await db.FirstGradePlans.AsNoTracking().FirstOrDefaultAsync(p => p.Year == years.Next);

        // Sig'imi kiritilmagan sinf bo'lsa jami noma'lum: 0 deb qo'shsak "joy yo'q" degan yolg'on son chiqardi.
        int? SeatsOf(int grade)
        {
            var own = classes.Where(c => c.Grade == grade).ToList();
            return own.Count == 0 || own.Any(c => c.Capacity is null) ? null : own.Sum(c => (int)c.Capacity!.Value);
        }

        var grades = new List<NextYearGradeDto>();
        for (var grade = 1; grade <= MaxGrade; grade++)
        {
            var seats = grade == 1 ? plan?.Seats ?? SeatsOf(1) : SeatsOf(grade - 1);
            var staying = grade == 1 ? 0
                : classes.Where(c => c.Grade == grade - 1).Sum(c => pupils.GetValueOrDefault(c.Name));
            var applied = leads.Count(l => l.TargetGrade == grade && !l.Rejected);
            grades.Add(new NextYearGradeDto(grade, seats, staying, applied, seats - staying - applied));
        }

        return new NextYearIntakeDto(years.Current, years.Next, plan is not null,
            await db.Leads.CountAsync(l => l.TargetYear == null), grades, leads);
    }
}
