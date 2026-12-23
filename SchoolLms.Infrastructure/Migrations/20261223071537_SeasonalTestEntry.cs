using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SeasonalTestEntry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_seasonal_marks_not_empty",
                table: "seasonal_marks");

            migrationBuilder.AddColumn<bool>(
                name: "absent",
                table: "seasonal_marks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "correct_count",
                table: "seasonal_marks",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "question_count",
                table: "seasonal_marks",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_seasonal_marks_absent",
                table: "seasonal_marks",
                sql: "not absent or (score is null and correct_count is null)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_seasonal_marks_not_empty",
                table: "seasonal_marks",
                sql: "score is not null or comment is not null or absent");

            migrationBuilder.AddCheckConstraint(
                name: "ck_seasonal_marks_test",
                table: "seasonal_marks",
                sql: "(correct_count is null) = (question_count is null) and (question_count is null or (question_count between 1 and 200 and correct_count between 0 and question_count))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_seasonal_marks_absent",
                table: "seasonal_marks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_seasonal_marks_not_empty",
                table: "seasonal_marks");

            migrationBuilder.DropCheckConstraint(
                name: "ck_seasonal_marks_test",
                table: "seasonal_marks");

            migrationBuilder.DropColumn(
                name: "absent",
                table: "seasonal_marks");

            migrationBuilder.DropColumn(
                name: "correct_count",
                table: "seasonal_marks");

            migrationBuilder.DropColumn(
                name: "question_count",
                table: "seasonal_marks");

            migrationBuilder.AddCheckConstraint(
                name: "ck_seasonal_marks_not_empty",
                table: "seasonal_marks",
                sql: "score is not null or comment is not null");
        }
    }
}
