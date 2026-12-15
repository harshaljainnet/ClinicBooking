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

    // Positive
    [Fact]
    public async Task A_no_show_can_be_stored()
    {
        await _f.AddAsync(doctorId: 1, patientId: 1, BookingFixture.Tomorrow9, AppointmentStatus.NoShow);

        var stored = await _f.Db.Appointments.AsNoTracking().SingleAsync();
        Assert.Equal(AppointmentStatus.NoShow, stored.Status);
    }

    // Edge case: unlike a cancelled appointment, a no-show still holds its slot.
    [Fact]
    public async Task A_no_show_does_not_free_the_slot()
    {
        await _f.AddAsync(doctorId: 1, patientId: 1, BookingFixture.Tomorrow9, AppointmentStatus.NoShow);

        await AssertUniqueViolation("DoctorId", () => _f.AddAsync(doctorId: 1, patientId: 2, BookingFixture.Tomorrow9));
    }

    // Positive
    [Fact]
    public async Task Who_cancelled_and_why_are_stored_with_a_cancelled_appointment()
    {
        await _f.AddAsync(1, 1, BookingFixture.Tomorrow9, AppointmentStatus.Cancelled, CancelledBy.Clinic, "Power cut");

        var stored = await _f.Db.Appointments.AsNoTracking().SingleAsync();
        Assert.Equal(CancelledBy.Clinic, stored.CancelledBy);
        Assert.Equal("Power cut", stored.CancelReason);
    }

    // Edge case: appointments cancelled before this was added have no CancelledBy and stay valid.
    [Fact]
    public async Task A_cancelled_appointment_does_not_need_cancellation_details()
    {
        await _f.AddAsync(1, 1, BookingFixture.Tomorrow9, AppointmentStatus.Cancelled);

        Assert.Equal(1, await _f.Db.Appointments.CountAsync());
    }

    // Edge case: a cancelled appointment may have who cancelled but no reason.
    [Fact]
    public async Task A_cancelled_appointment_can_have_a_cancelled_by_and_no_reason()
    {
        await _f.AddAsync(1, 1, BookingFixture.Tomorrow9, AppointmentStatus.Cancelled, CancelledBy.Patient);

        var stored = await _f.Db.Appointments.AsNoTracking().SingleAsync();
        Assert.Equal(CancelledBy.Patient, stored.CancelledBy);
        Assert.Null(stored.CancelReason);
    }

    // Negative
    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task The_database_rejects_a_cancelled_by_on_an_appointment_that_is_not_cancelled(AppointmentStatus status)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(
            () => _f.AddAsync(1, 1, BookingFixture.Tomorrow9, status, CancelledBy.Patient));

        Assert.Contains("CHECK constraint failed", error.InnerException!.Message);
    }

    // Negative
    [Fact]
    public async Task The_database_rejects_a_cancel_reason_on_a_no_show()
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(
            () => _f.AddAsync(1, 1, BookingFixture.Tomorrow9, AppointmentStatus.NoShow, cancelReason: "Did not come"));

        Assert.Contains("CHECK constraint failed", error.InnerException!.Message);
    }

    // Negative
    [Fact]
    public async Task The_database_rejects_an_unknown_cancelled_by()
    {
        var appointment = await _f.AddAsync(1, 1, BookingFixture.Tomorrow9, AppointmentStatus.Cancelled, CancelledBy.Patient);

        var error = await Assert.ThrowsAsync<SqliteException>(() =>
            _f.Db.Database.ExecuteSqlAsync($"UPDATE Appointments SET CancelledBy = 'Receptionist' WHERE Id = {appointment.Id}"));

        Assert.Contains("CHECK constraint failed", error.Message);
    }

    // Negative: "Closed" was considered and left out, so the database must refuse it.
    [Fact]
    public async Task The_database_rejects_an_unknown_status()
    {
        var appointment = await _f.AddAsync(1, 1, BookingFixture.Tomorrow9);

        var error = await Assert.ThrowsAsync<SqliteException>(() =>
            _f.Db.Database.ExecuteSqlAsync($"UPDATE Appointments SET Status = 'Closed' WHERE Id = {appointment.Id}"));

        Assert.Contains("CHECK constraint failed", error.Message);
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
