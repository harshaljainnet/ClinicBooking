using System.ComponentModel.DataAnnotations;
using ClinicBooking.Doctors.Application;
using ClinicBooking.Doctors.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Tests;

/// <summary>"Today" is Tuesday 1 December 2026. The database is a throw-away SQLite one in memory.</summary>
public sealed class DoctorServiceTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DoctorsDbContext _db;
    private readonly FakeAppointmentsClient _appointments = new();
    private readonly DoctorService _service;

    public DoctorServiceTests()
    {
        _connection.Open();
        _db = new DoctorsDbContext(new DbContextOptionsBuilder<DoctorsDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _service = new DoctorService(new DoctorRepository(_db), new MasterDataRepository(_db), _appointments, new FixedClock());
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public void The_model_has_no_changes_missing_from_the_migrations()
    {
        using var db = new DoctorsDbContext(new DbContextOptionsBuilder<DoctorsDbContext>().UseSqlServer("Server=unused").Options);

        Assert.False(db.Database.HasPendingModelChanges(), "Add a migration for the model changes.");
    }

    [Fact]
    public async Task Leave_covers_every_day_of_the_range_and_can_be_added_again()
    {
        var id = await AddDoctorAsync();

        await _service.AddLeaveAsync(id, Today, Today.AddDays(1), None);
        var outcome = await _service.AddLeaveAsync(id, Today, Today.AddDays(2), None);

        Assert.True(outcome.Succeeded);
        var days = await _service.GetLeaveDaysAsync(id, null, null, None);
        Assert.Equal([Today, Today.AddDays(1), Today.AddDays(2)], days.Value!);
    }

    [Theory]
    [InlineData(-1, 0)]  // starts in the past
    [InlineData(2, 1)]   // ends before it starts
    [InlineData(1, 91)]  // too far ahead
    public async Task Leave_with_bad_dates_is_refused(int from, int to)
    {
        var id = await AddDoctorAsync();

        var outcome = await _service.AddLeaveAsync(id, Today.AddDays(from), Today.AddDays(to), None);

        Assert.Equal(DoctorError.InvalidDates, outcome.Error);
        Assert.Empty((await _service.GetLeaveDaysAsync(id, Today.AddDays(-5), null, None)).Value!);
    }

    [Fact]
    public async Task Leave_is_recorded_even_when_the_doctor_has_appointments()
    {
        var id = await AddDoctorAsync();
        _appointments.Upcoming = 3;

        Assert.True((await _service.AddLeaveAsync(id, Today, Today, None)).Succeeded);
    }

    [Fact]
    public async Task A_leave_day_can_be_removed()
    {
        var id = await AddDoctorAsync();
        await _service.AddLeaveAsync(id, Today, Today.AddDays(1), None);

        Assert.True((await _service.RemoveLeaveAsync(id, Today, None)).Succeeded);

        Assert.Equal([Today.AddDays(1)], (await _service.GetLeaveDaysAsync(id, null, null, None)).Value!);
        Assert.Equal(DoctorError.NotFound, (await _service.RemoveLeaveAsync(id, Today, None)).Error);
        Assert.Equal(DoctorError.InvalidDates, (await _service.RemoveLeaveAsync(id, Today.AddDays(-1), None)).Error);
    }

    [Fact]
    public async Task An_unknown_doctor_has_no_leave_list()
    {
        Assert.Equal(DoctorError.NotFound, (await _service.GetLeaveDaysAsync(99, null, null, None)).Error);
        Assert.Equal(DoctorError.NotFound, (await _service.AddLeaveAsync(99, Today, Today, None)).Error);
    }

    [Fact]
    public async Task Two_doctors_cannot_share_an_email_address()
    {
        await AddDoctorAsync("asha@dummyclinicappdemo.com");

        var outcome = await _service.CreateAsync(Request("asha@dummyclinicappdemo.com"), None);

        Assert.Equal(DoctorError.EmailInUse, outcome.Error);
    }

    [Theory]
    [InlineData(null, DoctorError.AppointmentsUnavailable)]
    [InlineData(2, DoctorError.HasAppointments)]
    public async Task A_doctor_is_kept_when_deleting_is_not_safe(int? upcoming, DoctorError error)
    {
        var id = await AddDoctorAsync();
        _appointments.Upcoming = upcoming;

        Assert.Equal(error, (await _service.DeleteAsync(id, None)).Error);
        Assert.NotNull(await _service.GetAsync(id, None));
    }

    [Fact]
    public async Task Deleting_a_doctor_removes_their_leave_too()
    {
        var id = await AddDoctorAsync();
        await _service.AddLeaveAsync(id, Today, Today, None);

        Assert.True((await _service.DeleteAsync(id, None)).Succeeded);

        Assert.Null(await _service.GetAsync(id, None));
        Assert.False(await _db.Leaves.AnyAsync());
    }

    [Fact]
    public async Task Delete_all_removes_every_doctor_and_their_leave()
    {
        var id = await AddDoctorAsync();
        await AddDoctorAsync("asha@dummyclinicappdemo.com");
        await _service.AddLeaveAsync(id, Today, Today, None);

        Assert.Equal(2, await _service.DeleteAllAsync(None));

        Assert.False(await _db.Doctors.AnyAsync());
        Assert.False(await _db.Leaves.AnyAsync());
    }

    [Theory]
    [InlineData("Astrology", "MBBS", "specialty")]
    [InlineData("Cardiology", "Self taught", "qualification")]
    public async Task A_value_outside_the_list_is_refused(string specialty, string qualification, string field)
    {
        var request = Request("asha@dummyclinicappdemo.com");
        request.Specialty = specialty;
        request.Qualification = qualification;

        var outcome = await _service.CreateAsync(request, None);

        Assert.Equal(DoctorError.InvalidOption, outcome.Error);
        Assert.Contains(field, outcome.Message);
        Assert.False(await _db.Doctors.AnyAsync());
    }

    [Fact]
    public async Task A_doctor_cannot_be_changed_to_a_value_outside_the_list()
    {
        var id = await AddDoctorAsync();
        var request = Request("ravi@dummyclinicappdemo.com");
        request.Specialty = "Astrology";

        Assert.Equal(DoctorError.InvalidOption, (await _service.UpdateAsync(id, request, None)).Error);
        Assert.Equal("Cardiology", (await _service.GetAsync(id, None))!.Specialty);
    }

    [Fact]
    public async Task An_older_value_outside_the_list_can_be_kept_when_editing()
    {
        var id = await AddDoctorAsync();
        await _db.Doctors.ExecuteUpdateAsync(u => u.SetProperty(d => d.Qualification, "MBBS, FRCS"));
        _db.ChangeTracker.Clear();
        var request = Request("ravi@dummyclinicappdemo.com");
        request.Qualification = "MBBS, FRCS";
        request.ConsultationFee = 900;

        Assert.True((await _service.UpdateAsync(id, request, None)).Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_doctor_can_be_added_without_an_email(string? email)
    {
        var id = await AddDoctorAsync(email);

        Assert.Null((await _service.GetAsync(id, None))!.Email);
    }

    [Fact]
    public async Task Several_doctors_can_be_without_an_email()
    {
        await AddDoctorAsync(null);
        await AddDoctorAsync("");

        Assert.Equal(2, (await _service.ListAsync(new DoctorFilter(null, null, null), None)).Count(d => d.Email is null));
    }

    [Fact]
    public async Task An_email_that_is_given_must_still_be_unique_even_with_extra_spaces_or_case()
    {
        await AddDoctorAsync("asha@dummyclinicappdemo.com");
        await AddDoctorAsync(null);

        Assert.Equal(DoctorError.EmailInUse, (await _service.CreateAsync(Request("  asha@dummyclinicappdemo.com "), None)).Error);
    }

    [Fact]
    public async Task The_email_can_be_removed_and_added_again_when_editing()
    {
        var id = await AddDoctorAsync("ravi@dummyclinicappdemo.com");
        await AddDoctorAsync(null);

        Assert.True((await _service.UpdateAsync(id, Request(null), None)).Succeeded);
        Assert.Null((await _service.GetAsync(id, None))!.Email);

        Assert.True((await _service.UpdateAsync(id, Request("new@dummyclinicappdemo.com"), None)).Succeeded);
        Assert.Equal("new@dummyclinicappdemo.com", (await _service.GetAsync(id, None))!.Email);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("asha@dummyclinicappdemo.com", true)]
    [InlineData("not-an-email", false)]
    public void The_request_accepts_a_blank_or_valid_email_only(string? email, bool valid)
    {
        var request = Request(email);

        var ok = Validator.TryValidateObject(request, new ValidationContext(request), [], validateAllProperties: true);

        Assert.Equal(valid, ok);
    }

    [Fact]
    public async Task The_options_are_offered_for_both_drop_downs()
    {
        var options = await _service.GetOptionsAsync(None);

        Assert.Contains("Cardiology", options.Specialties);
        Assert.Contains("MBBS, MD, DM (Paediatrics)", options.Qualifications);
    }

    private async Task<int> AddDoctorAsync(string? email = "ravi@dummyclinicappdemo.com") =>
        (await _service.CreateAsync(Request(email), None)).Value!.Id;

    private static DoctorRequest Request(string? email) =>
        new() { FirstName = "Ravi", LastName = "Kumar", Specialty = "Cardiology", Qualification = "MBBS", Email = email };

    private sealed class FakeAppointmentsClient : IAppointmentsClient
    {
        public int? Upcoming { get; set; } = 0;

        public Task<int?> CountUpcomingForDoctorAsync(int doctorId, CancellationToken ct) => Task.FromResult(Upcoming);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    }
}
