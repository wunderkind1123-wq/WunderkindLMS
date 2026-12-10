using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AchievementMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_auto_message_rules_key",
                table: "auto_message_rules");

            migrationBuilder.AddColumn<string>(
                name: "olympiad_name",
                table: "certificates",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "olympiad_stage",
                table: "certificates",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "parents_notified_at",
                table: "certificates",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "place",
                table: "certificates",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_olympiad",
                table: "certificate_types",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "weekly_best_pupils",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    week_start = table.Column<DateOnly>(type: "date", nullable: false),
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
                    table.PrimaryKey("pk_weekly_best_pupils", x => x.id);
                    table.ForeignKey(
                        name: "fk_weekly_best_pupils_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_certificates_olympiad_stage",
                table: "certificates",
                sql: "olympiad_stage is null or olympiad_stage in ('tuman','shahar','viloyat','respublika')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_certificates_place",
                table: "certificates",
                sql: "place is null or place between 1 and 100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_auto_message_rules_key",
                table: "auto_message_rules",
                sql: "key in ('absence','invoice','debt','birthday','payment','weekly_report','monthly_report','paid_on_time','certificate','olympiad_stage','olympiad_other','weekly_best') or key ~ '^c_[0-9a-f]{8}$'");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_best_pupils_student_id",
                table: "weekly_best_pupils",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "ix_weekly_best_pupils_week_start_class_name",
                table: "weekly_best_pupils",
                columns: new[] { "week_start", "class_name" },
                unique: true);

            // The management-approved parents' messages (test send 2026-12-03, approved 2026-12-10). Every one ships
            // switched OFF — the school turns each on in Xabarlar → Avto-xabarlar. paid_on_time: monthly, the 11th
            // at 10:00; the other four are event-driven (a person sends them), their time is unused.
            migrationBuilder.Sql("""
                INSERT INTO auto_message_rules
                    (key, enabled, send_time, day_of_month, min_amount, text, requires_approval, image_urls,
                     class_ids, week_days, student_ids, is_archived, only_debtors, copy_to_staff, updated_at)
                VALUES
                ('paid_on_time', false, '10:00', 11, 0, $t$**O'z vaqtida qilingan to'lov uchun rahmat!**

                Hurmatli ota-ona, farzandingiz {fish} ({sinf}) uchun {oy} oyi to'lovi o'z vaqtida amalga oshirildi.
                Sizning mas'uliyatingiz {ism}ning sifatli ta'lim olishiga katta hissa qo'shadi.
                Ishonchingiz va hamkorligingiz uchun chin dildan minnatdormiz!

                Hurmat bilan, Wunderkind maktabi Moliya bo'limi.$t$, false, '{}', '{}', '{}', '{}', false, false, false, now()),
                ('certificate', false, '10:00', 1, 0, $t$**Yangi yutuq: sertifikat!**

                Hurmatli ota-ona, farzandingiz {fish} ({sinf}) **{fan}** fanidan **{sertifikat}** sertifikatini qo'lga kiritdi!
                Bu — uning mehnati va qat'iyatining natijasi.
                Bu yutuqda sizning qo'llab-quvvatlashingiz ham katta o'rin tutadi — rahmat!
                Farzandingiz bilan faxrlanamiz!

                Hurmat bilan, Wunderkind maktabi jamoasi.$t$, false, '{}', '{}', '{}', '{}', false, false, false, now()),
                ('olympiad_stage', false, '10:00', 1, 0, $t$**Olimpiada g'olibi!**

                Hurmatli ota-ona, farzandingiz {fish} ({sinf}) **{bosqich}** bosqichida o'tkazilgan **{fan}** fan olimpiadasida **{orin}-o'rinni** egalladi!
                Bu — farzandingiz, ustozi va sizning birgalikdagi mehnatingiz samarasi. Farzandingiz bilan faxrlanamiz!
                Keyingi bosqichda ham omad tilaymiz!

                Hurmat bilan, Wunderkind maktabi jamoasi.$t$, false, '{}', '{}', '{}', '{}', false, false, false, now()),
                ('olympiad_other', false, '10:00', 1, 0, $t$**Olimpiada g'olibi!**

                Hurmatli ota-ona, farzandingiz {ism} **{fan}** fanidan «**{olimpiada}**» olimpiadasida **{orin}-o'rinni** egalladi!
                Bu — farzandingiz, ustozi va sizning birgalikdagi mehnatingiz samarasi.
                Farzandingiz bilan faxrlanamiz!

                Hurmat bilan, Wunderkind maktabi jamoasi.$t$, false, '{}', '{}', '{}', '{}', false, false, false, now()),
                ('weekly_best', false, '10:00', 1, 0, $t$**Tabriklaymiz — farzandingiz haftaning eng namunali o'quvchisi!**

                Hurmatli ota-ona, farzandingiz {fish} ({sinf}) namunali xulq-atvori, darslardagi faol ishtiroki, bilimga intilishi va intizomi uchun yakunlangan haftada «**Haftaning eng namunali o'quvchisi**» deb e'tirof etildi va Faxriy yorliq bilan taqdirlandi!
                Farzandingizni uyda ham albatta maqtab qo'ying — bu uning uchun eng katta mukofot!
                Bu yutuqda sizning qo'llab-quvvatlashingiz ham katta o'rin tutadi — rahmat!
                Farzandingiz bilan faxrlanamiz!

                Hurmat bilan, Wunderkind maktabi jamoasi.$t$, false, '{}', '{}', '{}', '{}', false, false, false, now())
                ON CONFLICT (key) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "delete from auto_message_rules where key in ('paid_on_time','certificate','olympiad_stage','olympiad_other','weekly_best');");

            migrationBuilder.DropTable(
                name: "weekly_best_pupils");

            migrationBuilder.DropCheckConstraint(
                name: "ck_certificates_olympiad_stage",
                table: "certificates");

            migrationBuilder.DropCheckConstraint(
                name: "ck_certificates_place",
                table: "certificates");

            migrationBuilder.DropCheckConstraint(
                name: "ck_auto_message_rules_key",
                table: "auto_message_rules");

            migrationBuilder.DropColumn(
                name: "olympiad_name",
                table: "certificates");

            migrationBuilder.DropColumn(
                name: "olympiad_stage",
                table: "certificates");

            migrationBuilder.DropColumn(
                name: "parents_notified_at",
                table: "certificates");

            migrationBuilder.DropColumn(
                name: "place",
                table: "certificates");

            migrationBuilder.DropColumn(
                name: "is_olympiad",
                table: "certificate_types");

            migrationBuilder.AddCheckConstraint(
                name: "ck_auto_message_rules_key",
                table: "auto_message_rules",
                sql: "key in ('absence','invoice','debt','birthday','payment','weekly_report','monthly_report') or key ~ '^c_[0-9a-f]{8}$'");
        }
    }
}
