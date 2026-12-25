using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NextYearIntake : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "target_year",
                table: "leads",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "first_grade_plans",
                columns: table => new
                {
                    year = table.Column<string>(type: "text", nullable: false),
                    seats = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_first_grade_plans", x => x.year);
                    table.CheckConstraint("ck_first_grade_plans_seats", "seats between 0 and 1000");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_leads_target_year",
                table: "leads",
                sql: "target_year is null or target_year ~ '^[0-9]{4}-[0-9]{4}$'");

            // Yil shu paytgacha faqat izohda yozilgan edi; izohning o'zi o'zgarmaydi.
            migrationBuilder.Sql(
                "update leads set target_year = '2027-2028' where note ~ '2027\\s*[-/–]\\s*2028';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "first_grade_plans");

            migrationBuilder.DropCheckConstraint(
                name: "ck_leads_target_year",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "target_year",
                table: "leads");
        }
    }
}
