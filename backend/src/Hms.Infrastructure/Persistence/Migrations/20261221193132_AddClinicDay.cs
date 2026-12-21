using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hms.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClinicDay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "checked_in_at",
                table: "appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "checked_in_by",
                table: "appointments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "completed_at",
                table: "appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "consultation_started_at",
                table: "appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "fee_note",
                table: "appointments",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "fee_settled_at",
                table: "appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "fee_settled_by",
                table: "appointments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "no_show_at",
                table: "appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payment_method",
                table: "appointments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "receipt_number",
                table: "appointments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "token_number",
                table: "appointments",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_appointments_doctor_id_local_date_token_number",
                table: "appointments",
                columns: new[] { "doctor_id", "local_date", "token_number" },
                unique: true,
                filter: "token_number IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_appointments_hospital_id_receipt_number",
                table: "appointments",
                columns: new[] { "hospital_id", "receipt_number" },
                unique: true,
                filter: "receipt_number IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_appointments_one_consultation_per_doctor",
                table: "appointments",
                column: "doctor_id",
                unique: true,
                filter: "status = 'InConsultation'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_appointments_doctor_id_local_date_token_number",
                table: "appointments");

            migrationBuilder.DropIndex(
                name: "ix_appointments_hospital_id_receipt_number",
                table: "appointments");

            migrationBuilder.DropIndex(
                name: "ux_appointments_one_consultation_per_doctor",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "checked_in_at",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "checked_in_by",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "completed_at",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "consultation_started_at",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "fee_note",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "fee_settled_at",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "fee_settled_by",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "no_show_at",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "payment_method",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "receipt_number",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "token_number",
                table: "appointments");
        }
    }
}
