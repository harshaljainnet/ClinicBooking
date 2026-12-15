using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicBooking.Appointments.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AppointmentVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "appointments",
                table: "Appointments",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Version",
                schema: "appointments",
                table: "Appointments");
        }
    }
}
