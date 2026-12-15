using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ClinicBooking.Doctors.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MasterData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Qualifications",
                schema: "doctors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Qualifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Specialties",
                schema: "doctors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Specialties", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "doctors",
                table: "Qualifications",
                columns: new[] { "Id", "IsActive", "Name" },
                values: new object[,]
                {
                    { 1, true, "MBBS" },
                    { 2, true, "MBBS, MD (Dermatology)" },
                    { 3, true, "MBBS, MD (Family Medicine)" },
                    { 4, true, "MBBS, MD (General Medicine)" },
                    { 5, true, "MBBS, MD (Pediatrics)" },
                    { 6, true, "MBBS, MD (Psychiatry)" },
                    { 7, true, "MBBS, MD, DM (Cardiology)" },
                    { 8, true, "MBBS, MD, DM (Neurology)" },
                    { 9, true, "MBBS, MD, DM (Paediatrics)" },
                    { 10, true, "MBBS, MS (ENT)" },
                    { 11, true, "MBBS, MS (Obstetrics and Gynaecology)" },
                    { 12, true, "MBBS, MS (Ophthalmology)" },
                    { 13, true, "MBBS, MS (Orthopedics)" },
                    { 14, true, "BDS" },
                    { 15, true, "BDS, MDS" },
                    { 16, true, "BPT" },
                    { 17, true, "BPT, MPT" }
                });

            migrationBuilder.InsertData(
                schema: "doctors",
                table: "Specialties",
                columns: new[] { "Id", "IsActive", "Name" },
                values: new object[,]
                {
                    { 1, true, "Cardiology" },
                    { 2, true, "Dentistry" },
                    { 3, true, "Dermatology" },
                    { 4, true, "ENT" },
                    { 5, true, "General Practice" },
                    { 6, true, "Gynecology" },
                    { 7, true, "Neurology" },
                    { 8, true, "Ophthalmology" },
                    { 9, true, "Orthopedics" },
                    { 10, true, "Pediatrics" },
                    { 11, true, "Physiotherapy" },
                    { 12, true, "Psychiatry" }
                });

            migrationBuilder.CreateIndex(
                name: "UQ_Qualifications_Name",
                schema: "doctors",
                table: "Qualifications",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Specialties_Name",
                schema: "doctors",
                table: "Specialties",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Qualifications",
                schema: "doctors");

            migrationBuilder.DropTable(
                name: "Specialties",
                schema: "doctors");
        }
    }
}
