using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Tests;

/// <summary>Marking a patient as a no-show. "Now" in these tests is Tuesday 1 December 2026, 10:00.</summary>
public sealed class NoShowTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTime Now = BookingFixture.Now;

    private readonly BookingFixture _f = new();

    public void Dispose() => _f.Dispose();

    // Positive
    [Fact]
    public async Task A_scheduled_appointment_that_has_started_can_be_marked_no_show()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.True(outcome.Succeeded);
        var stored = await new AppointmentRepository(_f.Db).GetAsync(appointment.Id, None);
        Assert.Equal(AppointmentStatus.NoShow, stored!.Status);
    }

    // Positive
    [Fact]
    public async Task Marking_no_show_raises_the_version_and_keeps_the_other_details()
    {
        var appointment = await _f.AddAsync(1, 2, Now.AddHours(-1));

        await _f.Service.MarkNoShowAsync(appointment.Id, None);

        var stored = await new AppointmentRepository(_f.Db).GetAsync(appointment.Id, None);
        Assert.Equal(1, stored!.Version);
        Assert.Equal((1, 2, Now.AddHours(-1)), (stored.DoctorId, stored.PatientId, stored.StartsAt));
    }

    // Positive
    [Fact]
    public async Task The_response_shows_the_no_show_status()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(AppointmentStatus.NoShow, AppointmentResponse.From(outcome.Appointment!).Status);
    }

    // Edge case: a no-show has no reason and nobody who cancelled it.
    [Fact]
    public async Task A_no_show_carries_no_cancellation_details()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        var response = AppointmentResponse.From(outcome.Appointment!);
        Assert.Null(response.CancelledBy);
        Assert.Null(response.CancelReason);
    }

    // Edge case: the start time itself counts as started (cancelling is refused from that moment too).
    [Fact]
    public async Task An_appointment_starting_exactly_now_can_be_marked_no_show()
    {
        var appointment = await _f.AddAsync(1, 1, Now);

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.True(outcome.Succeeded);
    }

    // Edge case: there is no moment when an appointment can be neither cancelled nor marked no-show.
    [Fact]
    public async Task At_the_start_time_cancelling_stops_and_no_show_starts()
    {
        var appointment = await _f.AddAsync(1, 1, Now);

        var cancel = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, null, None);
        var noShow = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(CancelError.AlreadyStarted, cancel.Error);
        Assert.True(noShow.Succeeded);
    }

    // Edge case: it works for an old appointment too.
    [Theory]
    [InlineData(-1)]       // one minute ago
    [InlineData(-60)]      // an hour ago
    [InlineData(-60 * 24 * 30)] // a month ago
    public async Task Any_time_after_the_start_works(int minutesFromNow)
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddMinutes(minutesFromNow));

        Assert.True((await _f.Service.MarkNoShowAsync(appointment.Id, None)).Succeeded);
    }

    // Negative
    [Fact]
    public async Task An_appointment_that_has_not_started_cannot_be_marked_no_show()
    {
        var appointment = await _f.AddAsync(1, 1, BookingFixture.Tomorrow9);

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(NoShowError.NotStartedYet, outcome.Error);
        Assert.Equal("This appointment has not started yet, so it cannot be marked as no-show.", outcome.Message);
        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
        Assert.Equal(0, appointment.Version);
    }

    // Edge case: one minute before the start is still too early.
    [Fact]
    public async Task An_appointment_starting_in_one_minute_cannot_be_marked_no_show()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddMinutes(1));

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(NoShowError.NotStartedYet, outcome.Error);
    }

    // Negative
    [Fact]
    public async Task An_unknown_appointment_reports_not_found()
    {
        var outcome = await _f.Service.MarkNoShowAsync(999, None);

        Assert.Equal(NoShowError.NotFound, outcome.Error);
        Assert.Null(outcome.Appointment);
    }

    // Negative
    [Theory]
    [InlineData(AppointmentStatus.Cancelled, "This one is cancelled.")]
    [InlineData(AppointmentStatus.Completed, "This one is completed.")]
    [InlineData(AppointmentStatus.NoShow, "This one is a no-show.")]
    public async Task Only_scheduled_appointments_can_be_marked_no_show(AppointmentStatus status, string ending)
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1), status);

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(NoShowError.NotScheduled, outcome.Error);
        Assert.Equal($"Only scheduled appointments can be marked as no-show. {ending}", outcome.Message);
        Assert.Equal(status, appointment.Status);
    }

    // Edge case: asking twice does not change anything the second time.
    [Fact]
    public async Task Marking_the_same_appointment_twice_is_refused_the_second_time()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        await _f.Service.MarkNoShowAsync(appointment.Id, None);
        var second = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(NoShowError.NotScheduled, second.Error);
        Assert.Equal(1, appointment.Version);
    }

    // Negative: someone else changed the appointment after this request read it.
    [Fact]
    public async Task A_change_made_in_the_meantime_is_not_overwritten()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Db.Database.ExecuteSqlAsync($"UPDATE Appointments SET Status = 'Completed', Version = Version + 1 WHERE Id = {appointment.Id}");

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(NoShowError.Changed, outcome.Error);
        var stored = await new AppointmentRepository(_f.Db).GetAsync(appointment.Id, None);
        Assert.Equal(AppointmentStatus.Completed, stored!.Status);
    }

    // Edge case: no-shows are not counted as upcoming, so they do not block deleting a doctor or patient.
    [Fact]
    public async Task A_no_show_is_not_an_upcoming_appointment()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(0, await _f.Service.CountUpcomingAsync(doctorId: 1, patientId: null, None));
    }

    // Edge case: a no-show is listed under its own status filter and no other.
    [Fact]
    public async Task The_list_can_be_filtered_by_no_show()
    {
        var noShow = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.AddAsync(2, 2, BookingFixture.Tomorrow9);
        await _f.Service.MarkNoShowAsync(noShow.Id, None);

        var found = (await _f.Service.ListAsync(new AppointmentListRequest { Status = AppointmentStatus.NoShow }, None)).Items;

        Assert.Equal(noShow.Id, Assert.Single(found).Id);
    }

    // Edge case: cancelling a doctor's days leaves no-shows alone.
    [Fact]
    public async Task Cancelling_a_doctors_day_leaves_no_shows_alone()
    {
        var noShow = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.MarkNoShowAsync(noShow.Id, None);

        var outcome = await _f.Service.CancelDoctorDaysAsync(1, [DateOnly.FromDateTime(Now)], reason: null, None);

        Assert.Equal(0, outcome.Cancelled);
        Assert.Equal(AppointmentStatus.NoShow, noShow.Status);
    }
}
