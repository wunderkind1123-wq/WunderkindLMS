using Microsoft.EntityFrameworkCore;
using SchoolLms.Domain;

namespace SchoolLms.Infrastructure.Data;

/// <summary>Kelgusi yilga yozilish (<c>NextYearIntake</c> migratsiyasi).</summary>
internal static class NextYearIntakeModel
{
    public static void Apply(ModelBuilder b)
    {
        // NULL = yil belgilanmagan: eski lidlarga taxminiy yil yozilmaydi.
        b.Entity<Lead>(e => e.ToTable(t => t.HasCheckConstraint(
            "ck_leads_target_year", "target_year is null or target_year ~ '^[0-9]{4}-[0-9]{4}$'")));

        b.Entity<FirstGradePlan>(e =>
        {
            e.ToTable("first_grade_plans", t =>
                t.HasCheckConstraint("ck_first_grade_plans_seats", "seats between 0 and 1000"));
            e.HasKey(x => x.Year);
        });
    }
}
