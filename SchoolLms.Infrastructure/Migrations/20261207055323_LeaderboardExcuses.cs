using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LeaderboardExcuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Client, 2026-12-07: the leaderboard leaves out the first 10 excused days of the year (the
            // school row gets 10 at once). Every reason starts as a plain absence (excuse 0) — the admin marks
            // the excused ones in Davomat sabablari, so nothing moves until then.
            migrationBuilder.AddColumn<int>(
                name: "leaderboard_excused_days",
                table: "school_meta",
                type: "integer",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "excuse",
                table: "absence_reasons",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "leaderboard_excused_days",
                table: "school_meta");

            migrationBuilder.DropColumn(
                name: "excuse",
                table: "absence_reasons");
        }
    }
}
