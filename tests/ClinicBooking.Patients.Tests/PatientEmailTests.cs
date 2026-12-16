using System.ComponentModel.DataAnnotations;
using ClinicBooking.Patients.Application;
using ClinicBooking.Patients.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Patients.Tests;

/// <summary>Email is optional for a patient, but when it is given it must be valid and unique. The database is a throw-away SQLite one in memory.</summary>
public sealed class PatientEmailTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly PatientsDbContext _db;
    private readonly FakeAppointments _appointments = new();
    private readonly PatientService _service;

    public PatientEmailTests()
    {
        _connection.Open();
        _db = new PatientsDbContext(new DbContextOptionsBuilder<PatientsDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _service = new PatientService(new PatientRepository(_db), _appointments);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public void The_model_has_no_changes_missing_from_the_migrations()
    {
        using var db = new PatientsDbContext(new DbContextOptionsBuilder<PatientsDbContext>().UseSqlServer("Server=unused").Options);

        Assert.False(db.Database.HasPendingModelChanges(), "Add a migration for the model changes.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_patient_can_be_added_without_an_email(string? email)
    {
        var outcome = await _service.CreateAsync(Request(email), None);

        Assert.True(outcome.Succeeded);
        Assert.Null(outcome.Value!.Email);
    }

    [Fact]
    public async Task Several_patients_can_be_without_an_email()
    {
        await _service.CreateAsync(Request(null), None);
        await _service.CreateAsync(Request(""), None);

        Assert.Equal(2, await _db.Patients.CountAsync(p => p.Email == null));
    }

    [Fact]
    public async Task An_email_that_is_given_must_still_be_unique_even_with_extra_spaces()
    {
        await _service.CreateAsync(Request("diya@dummyclinicappdemo.com"), None);
        await _service.CreateAsync(Request(null), None);

        var outcome = await _service.CreateAsync(Request("  diya@dummyclinicappdemo.com "), None);

        Assert.Equal(PatientError.EmailInUse, outcome.Error);
        Assert.Equal(2, await _db.Patients.CountAsync());
    }

    [Fact]
    public async Task The_email_can_be_removed_and_added_again_when_editing()
    {
        var id = await AddAsync("diya@dummyclinicappdemo.com");
        await AddAsync(null);

        Assert.True((await _service.UpdateAsync(id, Request(null), None)).Succeeded);
        Assert.Null((await _db.Patients.AsNoTracking().SingleAsync(p => p.Id == id)).Email);

        Assert.True((await _service.UpdateAsync(id, Request("new@dummyclinicappdemo.com"), None)).Succeeded);
        Assert.Equal("new@dummyclinicappdemo.com", (await _db.Patients.AsNoTracking().SingleAsync(p => p.Id == id)).Email);
    }

    [Fact]
    public async Task Another_patients_email_cannot_be_used_when_editing()
    {
        await AddAsync("diya@dummyclinicappdemo.com");
        var id = await AddAsync(null);

        var outcome = await _service.UpdateAsync(id, Request("diya@dummyclinicappdemo.com"), None);

        Assert.Equal(PatientError.EmailInUse, outcome.Error);
    }

    [Fact]
    public async Task Search_finds_a_patient_by_email_and_ignores_those_without_one()
    {
        await AddAsync("diya@dummyclinicappdemo.com");
        await AddAsync(null);

        var result = await _service.ListAsync(new PatientListRequest { Search = "diya@" }, None);

        Assert.Single(result.Items);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("diya@dummyclinicappdemo.com", true)]
    [InlineData("not-an-email", false)]
    public void The_request_accepts_a_blank_or_valid_email_only(string? email, bool valid)
    {
        var request = Request(email);

        var ok = Validator.TryValidateObject(request, new ValidationContext(request), [], validateAllProperties: true);

        Assert.Equal(valid, ok);
    }

    [Fact]
    public async Task A_patient_without_upcoming_appointments_can_be_deleted()
    {
        var id = await AddAsync(null);

        var outcome = await _service.DeleteAsync(id, None);

        Assert.True(outcome.Succeeded);
        Assert.Equal(0, await _db.Patients.CountAsync());
    }

    [Fact]
    public async Task A_patient_with_upcoming_appointments_is_not_deleted()
    {
        var id = await AddAsync(null);
        _appointments.Upcoming = 2;

        var outcome = await _service.DeleteAsync(id, None);

        Assert.Equal(PatientError.HasAppointments, outcome.Error);
        Assert.Contains("2 upcoming", outcome.Message);
        Assert.Equal(1, await _db.Patients.CountAsync());
    }

    [Fact]
    public async Task A_patient_is_not_deleted_when_the_appointments_service_is_down()
    {
        var id = await AddAsync(null);
        _appointments.Upcoming = null;

        var outcome = await _service.DeleteAsync(id, None);

        Assert.Equal(PatientError.AppointmentsUnavailable, outcome.Error);
        Assert.Equal(1, await _db.Patients.CountAsync());
    }

    [Fact]
    public async Task Deleting_a_patient_that_does_not_exist_says_so()
    {
        var outcome = await _service.DeleteAsync(999, None);

        Assert.Equal(PatientError.NotFound, outcome.Error);
    }

    private async Task<int> AddAsync(string? email)
    {
        var outcome = await _service.CreateAsync(Request(email), None);
        Assert.True(outcome.Succeeded);
        return outcome.Value!.Id;
    }

    private static PatientRequest Request(string? email) => new()
    {
        FirstName = "Diya",
        LastName = "Malhotra",
        Email = email,
        DateOfBirth = new DateOnly(1990, 1, 1),
        Gender = "Female"
    };

    private sealed class FakeAppointments : IAppointmentsClient
    {
        /// <summary>The number of upcoming appointments to report, or null for "service unavailable".</summary>
        public int? Upcoming { get; set; } = 0;

        public Task<int?> CountUpcomingForPatientAsync(int patientId, CancellationToken ct) => Task.FromResult(Upcoming);
    }
}
