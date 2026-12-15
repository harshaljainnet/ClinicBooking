using System.ComponentModel.DataAnnotations;
using ClinicBooking.Patients.Api.Clients;
using ClinicBooking.Patients.Api.Contracts;
using ClinicBooking.Patients.Api.Controllers;
using ClinicBooking.Patients.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Patients.Tests;

/// <summary>Email is optional for a patient, but when it is given it must be valid and unique. The database is a throw-away SQLite one in memory.</summary>
public sealed class PatientEmailTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly PatientsDbContext _db;
    private readonly PatientsController _controller;

    public PatientEmailTests()
    {
        _connection.Open();
        _db = new PatientsDbContext(new DbContextOptionsBuilder<PatientsDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _controller = new PatientsController(_db, new NoAppointments());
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
        var result = await _controller.Create(Request(email), None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Null(Assert.IsType<PatientResponse>(created.Value).Email);
    }

    [Fact]
    public async Task Several_patients_can_be_without_an_email()
    {
        await _controller.Create(Request(null), None);
        await _controller.Create(Request(""), None);

        Assert.Equal(2, await _db.Patients.CountAsync(p => p.Email == null));
    }

    [Fact]
    public async Task An_email_that_is_given_must_still_be_unique_even_with_extra_spaces()
    {
        await _controller.Create(Request("diya@dummyclinicappdemo.com"), None);
        await _controller.Create(Request(null), None);

        var result = await _controller.Create(Request("  diya@dummyclinicappdemo.com "), None);

        Assert.IsType<ConflictObjectResult>(result.Result);
        Assert.Equal(2, await _db.Patients.CountAsync());
    }

    [Fact]
    public async Task The_email_can_be_removed_and_added_again_when_editing()
    {
        var id = await AddAsync("diya@dummyclinicappdemo.com");
        await AddAsync(null);

        Assert.IsType<PatientResponse>((await _controller.Update(id, Request(null), None)).Value);
        Assert.Null((await _db.Patients.AsNoTracking().SingleAsync(p => p.Id == id)).Email);

        Assert.IsType<PatientResponse>((await _controller.Update(id, Request("new@dummyclinicappdemo.com"), None)).Value);
        Assert.Equal("new@dummyclinicappdemo.com", (await _db.Patients.AsNoTracking().SingleAsync(p => p.Id == id)).Email);
    }

    [Fact]
    public async Task Search_finds_a_patient_by_email_and_ignores_those_without_one()
    {
        await AddAsync("diya@dummyclinicappdemo.com");
        await AddAsync(null);

        var result = await _controller.GetAll("diya@", None);

        Assert.Single(result.Value!);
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

    private async Task<int> AddAsync(string? email)
    {
        var created = Assert.IsType<CreatedAtActionResult>((await _controller.Create(Request(email), None)).Result);
        return Assert.IsType<PatientResponse>(created.Value).Id;
    }

    private static PatientRequest Request(string? email) => new()
    {
        FirstName = "Diya",
        LastName = "Malhotra",
        Email = email,
        DateOfBirth = new DateOnly(1990, 1, 1),
        Gender = "Female"
    };

    private sealed class NoAppointments : IAppointmentsClient
    {
        public Task<int?> CountUpcomingForPatientAsync(int patientId, CancellationToken ct) => Task.FromResult<int?>(0);
    }
}
