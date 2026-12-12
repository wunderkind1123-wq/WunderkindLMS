using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolLms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReceiptCopies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "receipt_copies",
                table: "billing_settings",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddCheckConstraint(
                name: "ck_billing_settings_receipt_copies",
                table: "billing_settings",
                sql: "receipt_copies between 1 and 2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_billing_settings_receipt_copies",
                table: "billing_settings");

            migrationBuilder.DropColumn(
                name: "receipt_copies",
                table: "billing_settings");
        }
    }
}
