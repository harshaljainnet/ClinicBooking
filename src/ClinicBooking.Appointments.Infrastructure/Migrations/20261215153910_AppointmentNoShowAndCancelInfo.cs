using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicBooking.Appointments.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AppointmentNoShowAndCancelInfo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Appointments_Status",
                schema: "appointments",
                table: "Appointments");

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                schema: "appointments",
                table: "Appointments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelledBy",
                schema: "appointments",
                table: "Appointments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Appointments_CancelInfo",
                schema: "appointments",
                table: "Appointments",
                sql: "([CancelledBy] IS NULL AND [CancelReason] IS NULL) OR [Status] = 'Cancelled'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Appointments_CancelledBy",
                schema: "appointments",
                table: "Appointments",
                sql: "[CancelledBy] IS NULL OR [CancelledBy] IN ('Patient', 'Clinic', 'Doctor')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Appointments_Status",
                schema: "appointments",
                table: "Appointments",
                sql: "[Status] IN ('Scheduled', 'Completed', 'Cancelled', 'NoShow')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Appointments_CancelInfo",
                schema: "appointments",
                table: "Appointments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Appointments_CancelledBy",
                schema: "appointments",
                table: "Appointments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Appointments_Status",
                schema: "appointments",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                schema: "appointments",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "CancelledBy",
                schema: "appointments",
                table: "Appointments");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Appointments_Status",
                schema: "appointments",
                table: "Appointments",
                sql: "[Status] IN ('Scheduled', 'Completed', 'Cancelled')");
        }
    }
}
