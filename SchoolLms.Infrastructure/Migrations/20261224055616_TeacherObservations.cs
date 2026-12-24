using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TeacherObservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "teacher_observations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_id = table.Column<string>(type: "text", nullable: false),
                    observed_on = table.Column<DateOnly>(type: "date", nullable: false),
                    observed_time = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    place = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    photo_path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_by = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_by_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teacher_observations", x => x.id);
                    table.CheckConstraint("ck_teacher_observations_other_note", "category <> 'other' or coalesce(btrim(note), '') <> ''");
                    table.CheckConstraint("ck_teacher_observations_time", "observed_time is null or observed_time ~ '^([01][0-9]|2[0-3]):[0-5][0-9]$'");
                    table.ForeignKey(
                        name: "fk_teacher_observations_teachers_teacher_id",
                        column: x => x.teacher_id,
                        principalTable: "teachers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_teacher_observations_day",
                table: "teacher_observations",
                column: "observed_on");

            migrationBuilder.CreateIndex(
                name: "ix_teacher_observations_teacher_day",
                table: "teacher_observations",
                columns: new[] { "teacher_id", "observed_on" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "teacher_observations");
        }
    }
}
