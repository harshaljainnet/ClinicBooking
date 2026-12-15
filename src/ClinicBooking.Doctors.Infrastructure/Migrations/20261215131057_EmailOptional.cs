using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicBooking.Doctors.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EmailOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_Doctors_Email",
                schema: "doctors",
                table: "Doctors");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                schema: "doctors",
                table: "Doctors",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateIndex(
                name: "UQ_Doctors_Email",
                schema: "doctors",
                table: "Doctors",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_Doctors_Email",
                schema: "doctors",
                table: "Doctors");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                schema: "doctors",
                table: "Doctors",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Doctors_Email",
                schema: "doctors",
                table: "Doctors",
                column: "Email",
                unique: true);
        }
    }
}
