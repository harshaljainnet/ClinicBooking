using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Tests;

/// <summary>A clock that always says the same time, so tests do not depend on today's date.</summary>
public sealed class FixedClock(DateTime localNow) : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(localNow, DateTimeKind.Utc));
}

public sealed class FakeDoctorsClient : IDoctorsClient
{
    public Dictionary<int, DoctorInfo> Doctors { get; } = new()
    {
        [1] = new(1, "Sarah", "Mitchell", IsActive: true),
        [2] = new(2, "James", "Carter", IsActive: true),
        [3] = new(3, "Omar", "Haddad", IsActive: false)
    };

    public bool Unavailable { get; set; }

    /// <summary>Leave days as (doctor id, day).</summary>
    public HashSet<(int DoctorId, DateOnly Day)> Leave { get; } = [];

    public Task<List<DateOnly>> GetLeaveDaysAsync(int id, DateOnly from, DateOnly to, CancellationToken ct) =>
        Unavailable
            ? throw new DependencyUnavailableException("Doctors service")
            : Task.FromResult(Leave.Where(l => l.DoctorId == id && l.Day >= from && l.Day <= to).Select(l => l.Day).ToList());

    public Task<DoctorInfo?> GetAsync(int id, CancellationToken ct) =>
        Unavailable
            ? throw new DependencyUnavailableException("Doctors service")
            : Task.FromResult(Doctors.GetValueOrDefault(id));
}

public sealed class FakePatientsClient : IPatientsClient
{
    public Dictionary<int, PatientInfo> Patients { get; } = new()
    {
        [1] = new(1, "Olivia", "Bennett"),
        [2] = new(2, "Noah", "Garcia")
    };

    public Task<PatientInfo?> GetAsync(int id, CancellationToken ct) =>
        Task.FromResult(Patients.GetValueOrDefault(id));
}

/// <summary>
/// A real <see cref="AppointmentService"/> on a throw-away SQLite database in memory.
/// "Now" is Tuesday 1 December 2026, 10:00.
/// </summary>
public sealed class BookingFixture : IDisposable
{
    public static readonly DateTime Now = new(2026, 12, 1, 10, 0, 0);
    public static readonly DateTime Tomorrow9 = new(2026, 12, 2, 9, 0, 0);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public AppointmentsDbContext Db { get; }
    public FakeDoctorsClient Doctors { get; } = new();
    public FakePatientsClient Patients { get; } = new();
    public AppointmentService Service { get; }

    public BookingFixture()
    {
        _connection.Open();
        Db = new AppointmentsDbContext(new DbContextOptionsBuilder<AppointmentsDbContext>().UseSqlite(_connection).Options);
        Db.Database.EnsureCreated();
        Service = new AppointmentService(new AppointmentRepository(Db), Doctors, Patients, new FixedClock(Now));
    }

    public Task<BookingOutcome> BookAsync(int doctorId, int patientId, DateTime startsAt) =>
        Service.BookAsync(doctorId, patientId, startsAt, reason: null, CancellationToken.None);

    /// <summary>Puts an appointment straight into the database, skipping the booking rules.</summary>
    public async Task<Appointment> AddAsync(
        int doctorId, int patientId, DateTime startsAt, AppointmentStatus status = AppointmentStatus.Scheduled,
        CancelledBy? cancelledBy = null, string? cancelReason = null, string doctorName = "Doctor", string patientName = "Patient")
    {
        var appointment = new Appointment
        {
            DoctorId = doctorId, PatientId = patientId, DoctorName = doctorName, PatientName = patientName,
            StartsAt = startsAt, Status = status, CancelledBy = cancelledBy, CancelReason = cancelReason
        };
        Db.Appointments.Add(appointment);
        await Db.SaveChangesAsync();
        return appointment;
    }

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
