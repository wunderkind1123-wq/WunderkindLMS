using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BestPupilTracks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_weekly_best_pupils_week_start_class_name",
                table: "weekly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_monthly_best_pupils_month_start_class_name",
                table: "monthly_best_pupils");

            migrationBuilder.AddColumn<Guid>(
                name: "track_group_id",
                table: "weekly_best_pupils",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "track_group_id",
                table: "monthly_best_pupils",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_weekly_best_pupils_track_group_id",
                table: "weekly_best_pupils",
                column: "track_group_id");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_best_pupils_week_start_class_name",
                table: "weekly_best_pupils",
                columns: new[] { "week_start", "class_name" },
                unique: true,
                filter: "track_group_id is null");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_best_pupils_week_start_track_group_id",
                table: "weekly_best_pupils",
                columns: new[] { "week_start", "track_group_id" },
                unique: true,
                filter: "track_group_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_monthly_best_pupils_month_start_class_name",
                table: "monthly_best_pupils",
                columns: new[] { "month_start", "class_name" },
                unique: true,
                filter: "track_group_id is null");

            migrationBuilder.CreateIndex(
                name: "ix_monthly_best_pupils_month_start_track_group_id",
                table: "monthly_best_pupils",
                columns: new[] { "month_start", "track_group_id" },
                unique: true,
                filter: "track_group_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_monthly_best_pupils_track_group_id",
                table: "monthly_best_pupils",
                column: "track_group_id");

            migrationBuilder.AddForeignKey(
                name: "fk_monthly_best_pupils_study_groups_track_group_id",
                table: "monthly_best_pupils",
                column: "track_group_id",
                principalTable: "study_groups",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_weekly_best_pupils_study_groups_track_group_id",
                table: "weekly_best_pupils",
                column: "track_group_id",
                principalTable: "study_groups",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_monthly_best_pupils_study_groups_track_group_id",
                table: "monthly_best_pupils");

            migrationBuilder.DropForeignKey(
                name: "fk_weekly_best_pupils_study_groups_track_group_id",
                table: "weekly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_weekly_best_pupils_track_group_id",
                table: "weekly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_weekly_best_pupils_week_start_class_name",
                table: "weekly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_weekly_best_pupils_week_start_track_group_id",
                table: "weekly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_monthly_best_pupils_month_start_class_name",
                table: "monthly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_monthly_best_pupils_month_start_track_group_id",
                table: "monthly_best_pupils");

            migrationBuilder.DropIndex(
                name: "ix_monthly_best_pupils_track_group_id",
                table: "monthly_best_pupils");

            migrationBuilder.DropColumn(
                name: "track_group_id",
                table: "weekly_best_pupils");

            migrationBuilder.DropColumn(
                name: "track_group_id",
                table: "monthly_best_pupils");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_best_pupils_week_start_class_name",
                table: "weekly_best_pupils",
                columns: new[] { "week_start", "class_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_monthly_best_pupils_month_start_class_name",
                table: "monthly_best_pupils",
                columns: new[] { "month_start", "class_name" },
                unique: true);
        }
    }
}
