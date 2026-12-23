using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DisciplineNoDouble : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "lesson_key",
                table: "discipline_points",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "request_key",
                table: "discipline_points",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_discipline_points_lesson",
                table: "discipline_points",
                columns: new[] { "student_id", "reason_id", "lesson_key" },
                unique: true,
                filter: "lesson_key is not null");

            migrationBuilder.CreateIndex(
                name: "ux_discipline_points_request",
                table: "discipline_points",
                columns: new[] { "request_key", "student_id", "reason_id" },
                unique: true,
                filter: "request_key is not null");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_discipline_points_lesson",
                table: "discipline_points");

            migrationBuilder.DropIndex(
                name: "ux_discipline_points_request",
                table: "discipline_points");

            migrationBuilder.DropColumn(
                name: "lesson_key",
                table: "discipline_points");

            migrationBuilder.DropColumn(
                name: "request_key",
                table: "discipline_points");
        }
    }
}
