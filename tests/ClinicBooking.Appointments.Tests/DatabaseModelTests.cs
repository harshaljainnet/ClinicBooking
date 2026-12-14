using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Tests;

/// <summary>What the database itself enforces, whatever the booking rules do.</summary>
public class DatabaseModelTests : IDisposable
{
    private readonly BookingFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public async Task The_database_rejects_a_second_appointment_for_a_doctor_at_the_same_time()
    {
        await _f.AddAsync(doctorId: 1, patientId: 1, BookingFixture.Tomorrow9);

        await AssertUniqueViolation("DoctorId", () => _f.AddAsync(doctorId: 1, patientId: 2, BookingFixture.Tomorrow9));
    }

    [Fact]
    public async Task The_database_rejects_a_second_appointment_for_a_patient_at_the_same_time()
    {
        await _f.AddAsync(doctorId: 1, patientId: 1, BookingFixture.Tomorrow9);

        await AssertUniqueViolation("PatientId", () => _f.AddAsync(doctorId: 2, patientId: 1, BookingFixture.Tomorrow9));
    }

    [Fact]
    public async Task A_cancelled_appointment_frees_the_slot()
    {
        await _f.AddAsync(doctorId: 1, patientId: 1, BookingFixture.Tomorrow9, AppointmentStatus.Cancelled);

        await _f.AddAsync(doctorId: 1, patientId: 1, BookingFixture.Tomorrow9);

        Assert.Equal(2, await _f.Db.Appointments.CountAsync());
    }

    [Fact]
    public void The_model_has_no_changes_missing_from_the_migrations()
    {
        // Compared as SQL Server, which the migrations are written for. No server is contacted.
        var options = new DbContextOptionsBuilder<AppointmentsDbContext>().UseSqlServer("Server=unused").Options;
        using var db = new AppointmentsDbContext(options);

        Assert.False(db.Database.HasPendingModelChanges(), "Add a migration for the model changes.");
    }

    private static async Task AssertUniqueViolation(string column, Func<Task> save)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(save);
        var sqlite = Assert.IsType<SqliteException>(error.InnerException);
        Assert.Contains("UNIQUE constraint failed", sqlite.Message);
        Assert.Contains($"Appointments.{column}", sqlite.Message);
    }
}
