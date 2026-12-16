using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BestPupilTrackThree : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_weekly_best_pupils_week_start_track_group_id",
                table: "weekly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_monthly_best_pupils_month_start_track_group_id",
                table: "monthly_best_pupils");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_best_pupils_week_start_track_group_id_student_id",
                table: "weekly_best_pupils",
                columns: new[] { "week_start", "track_group_id", "student_id" },
                unique: true,
                filter: "track_group_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_monthly_best_pupils_month_start_track_group_id_student_id",
                table: "monthly_best_pupils",
                columns: new[] { "month_start", "track_group_id", "student_id" },
                unique: true,
                filter: "track_group_id is not null");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_weekly_best_pupils_week_start_track_group_id_student_id",
                table: "weekly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_monthly_best_pupils_month_start_track_group_id_student_id",
                table: "monthly_best_pupils");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_best_pupils_week_start_track_group_id",
                table: "weekly_best_pupils",
                columns: new[] { "week_start", "track_group_id" },
                unique: true,
                filter: "track_group_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_monthly_best_pupils_month_start_track_group_id",
                table: "monthly_best_pupils",
                columns: new[] { "month_start", "track_group_id" },
                unique: true,
                filter: "track_group_id is not null");
        }
    }
}
