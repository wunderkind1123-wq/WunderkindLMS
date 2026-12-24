using Microsoft.EntityFrameworkCore;
using SchoolLms.Domain;

namespace SchoolLms.Infrastructure.Data;

/// <summary>Management observations about teachers (<c>TeacherObservations</c> migration, docs/modules/teacher-observations.md).</summary>
internal static class TeacherObservationsModel
{
    public static void Apply(ModelBuilder b)
    {
        b.Entity<TeacherObservation>(e =>
        {
            e.ToTable("teacher_observations", t =>
            {
                t.HasCheckConstraint("ck_teacher_observations_time",
                    "observed_time is null or observed_time ~ '^([01][0-9]|2[0-3]):[0-5][0-9]$'");
                // "Boshqa" says nothing by itself — it needs the manager's words.
                t.HasCheckConstraint("ck_teacher_observations_other_note",
                    "category <> 'other' or coalesce(btrim(note), '') <> ''");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.ObservedTime).HasMaxLength(5);
            e.Property(x => x.Category).HasMaxLength(32);
            e.Property(x => x.Place).HasMaxLength(120);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property(x => x.PhotoPath).HasMaxLength(300);
            e.Property(x => x.CreatedBy).HasMaxLength(64);
            e.Property(x => x.CreatedByName).HasMaxLength(200);
            e.HasIndex(x => new { x.TeacherId, x.ObservedOn }).HasDatabaseName("ix_teacher_observations_teacher_day");
            e.HasIndex(x => x.ObservedOn).HasDatabaseName("ix_teacher_observations_day");
            e.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
