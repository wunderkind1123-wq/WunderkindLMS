using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MonthlyBest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_auto_message_rules_key",
                table: "auto_message_rules");

            migrationBuilder.CreateTable(
                name: "monthly_best_pupils",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    month_start = table.Column<DateOnly>(type: "date", nullable: false),
                    class_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    student_id = table.Column<string>(type: "text", nullable: false),
                    created_by = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    approved_by = table.Column<string>(type: "text", nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    yorliq_date = table.Column<DateOnly>(type: "date", nullable: true),
                    sent = table.Column<int>(type: "integer", nullable: false),
                    failed = table.Column<int>(type: "integer", nullable: false),
                    no_telegram = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_monthly_best_pupils", x => x.id);
                    table.ForeignKey(
                        name: "fk_monthly_best_pupils_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_auto_message_rules_key",
                table: "auto_message_rules",
                sql: "key in ('absence','invoice','debt','birthday','payment','weekly_report','monthly_report','paid_on_time','certificate','olympiad_stage','olympiad_other','weekly_best','monthly_best') or key ~ '^c_[0-9a-f]{8}$'");

            migrationBuilder.CreateIndex(
                name: "ix_monthly_best_pupils_month_start_class_name",
                table: "monthly_best_pupils",
                columns: new[] { "month_start", "class_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_monthly_best_pupils_student_id",
                table: "monthly_best_pupils",
                column: "student_id");

            // "Oyning eng namunali o'quvchisi" (2026-12-15) — ships switched OFF like the others; event-driven
            // (the month's list is approved by a person), so its time is unused.
            migrationBuilder.Sql("""
                INSERT INTO auto_message_rules
                    (key, enabled, send_time, day_of_month, min_amount, text, requires_approval, image_urls,
                     class_ids, week_days, student_ids, is_archived, only_debtors, copy_to_staff, updated_at)
                VALUES
                ('monthly_best', false, '10:00', 1, 0, $t$**Tabriklaymiz — farzandingiz oyning eng namunali o'quvchisi!**

                Hurmatli ota-ona, farzandingiz {fish} ({sinf}) {oy} oyida namunali o'qishi, o'z ustida tinmay ishlashi, darslarda faol ishtirok etishi va tengqurlariga o'rnak bo'la olgani hamda fanlarni o'zlashtirishda sinfdagi eng yuqori natijalarni qayd etgani uchun «**Oyning eng namunali o'quvchisi**» deb e'tirof etildi va Tashakkurnoma bilan taqdirlandi!
                Ushbu tashakkurnoma sizga ham — farzandingiz ta'limi va tarbiyasiga qo'shgan beqiyos hissangiz uchun e'lon qilinadi. Rahmat!
                Farzandingiz bilan faxrlanamiz!

                Hurmat bilan, Wunderkind maktabi jamoasi.$t$, false, '{}', '{}', '{}', '{}', false, false, false, now())
                ON CONFLICT (key) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("delete from auto_message_rules where key = 'monthly_best';");

            migrationBuilder.DropTable(
                name: "monthly_best_pupils");

            migrationBuilder.DropCheckConstraint(
                name: "ck_auto_message_rules_key",
                table: "auto_message_rules");

            migrationBuilder.AddCheckConstraint(
                name: "ck_auto_message_rules_key",
                table: "auto_message_rules",
                sql: "key in ('absence','invoice','debt','birthday','payment','weekly_report','monthly_report','paid_on_time','certificate','olympiad_stage','olympiad_other','weekly_best') or key ~ '^c_[0-9a-f]{8}$'");
        }
    }
}
