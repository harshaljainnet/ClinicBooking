using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicBooking.Patients.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EmailOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_Patients_Email",
                schema: "patients",
                table: "Patients");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                schema: "patients",
                table: "Patients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateIndex(
                name: "UQ_Patients_Email",
                schema: "patients",
                table: "Patients",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_Patients_Email",
                schema: "patients",
                table: "Patients");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                schema: "patients",
                table: "Patients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Patients_Email",
                schema: "patients",
                table: "Patients",
                column: "Email",
                unique: true);
        }
    }
}
