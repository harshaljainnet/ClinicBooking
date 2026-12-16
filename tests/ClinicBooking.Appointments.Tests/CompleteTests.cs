using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Tests;

/// <summary>Marking an appointment as completed. "Now" in these tests is Tuesday 1 December 2026, 10:00.</summary>
public sealed class CompleteTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTime Now = BookingFixture.Now;

    private readonly BookingFixture _f = new();

    public void Dispose() => _f.Dispose();

    private async Task<Appointment?> StoredAsync(int id) => await new AppointmentRepository(_f.Db).GetAsync(id, None);

    // ---- positive ----

    // Positive
    [Fact]
    public async Task A_scheduled_appointment_that_has_started_can_be_marked_completed()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        var outcome = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.True(outcome.Succeeded);
        Assert.Null(outcome.Error);
        Assert.Null(outcome.Message);
        Assert.Equal(AppointmentStatus.Completed, (await StoredAsync(appointment.Id))!.Status);
    }

    // Positive
    [Fact]
    public async Task Completing_raises_the_version_and_keeps_the_other_details()
    {
        var appointment = await _f.AddAsync(1, 2, Now.AddHours(-1));

        await _f.Service.CompleteAsync(appointment.Id, None);

        var stored = await StoredAsync(appointment.Id);
        Assert.Equal(1, stored!.Version);
        Assert.Equal((1, 2, Now.AddHours(-1)), (stored.DoctorId, stored.PatientId, stored.StartsAt));
        Assert.Equal(("Doctor", "Patient"), (stored.DoctorName, stored.PatientName));
    }

    // Positive
    [Fact]
    public async Task The_visit_reason_is_kept()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        appointment.Reason = "Check-up";
        await _f.Db.SaveChangesAsync();

        await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal("Check-up", (await StoredAsync(appointment.Id))!.Reason);
    }

    // Positive
    [Fact]
    public async Task The_response_shows_the_completed_status()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        var outcome = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(AppointmentStatus.Completed, AppointmentResponse.From(outcome.Appointment!).Status);
    }

    // Edge case: a completed visit has no reason for cancelling and nobody who cancelled it.
    [Fact]
    public async Task A_completed_appointment_carries_no_cancellation_details()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        var outcome = await _f.Service.CompleteAsync(appointment.Id, None);

        var response = AppointmentResponse.From(outcome.Appointment!);
        Assert.Null(response.CancelledBy);
        Assert.Null(response.CancelReason);
    }

    // Edge case: the start time itself counts as started.
    [Fact]
    public async Task An_appointment_starting_exactly_now_can_be_marked_completed()
    {
        var appointment = await _f.AddAsync(1, 1, Now);

        Assert.True((await _f.Service.CompleteAsync(appointment.Id, None)).Succeeded);
    }

    // Edge case: there is no moment when an appointment can be neither cancelled nor marked completed.
    [Fact]
    public async Task At_the_start_time_cancelling_stops_and_completing_starts()
    {
        var appointment = await _f.AddAsync(1, 1, Now);

        var cancel = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, null, None);
        var complete = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(CancelError.AlreadyStarted, cancel.Error);
        Assert.True(complete.Succeeded);
    }

    // Edge case: it works for an old appointment too.
    [Theory]
    [InlineData(-1)]            // one minute ago
    [InlineData(-60)]           // an hour ago
    [InlineData(-60 * 24)]      // yesterday
    [InlineData(-60 * 24 * 30)] // a month ago
    public async Task Any_time_after_the_start_works(int minutesFromNow)
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddMinutes(minutesFromNow));

        Assert.True((await _f.Service.CompleteAsync(appointment.Id, None)).Succeeded);
    }

    // Edge case: nothing is asked of the other services, so it still works when they are down or the doctor has been switched off.
    [Fact]
    public async Task Completing_does_not_need_the_doctors_service()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        _f.Doctors.Unavailable = true;

        Assert.True((await _f.Service.CompleteAsync(appointment.Id, None)).Succeeded);
    }

    [Fact]
    public async Task An_appointment_of_a_doctor_who_is_no_longer_active_can_be_completed()
    {
        var appointment = await _f.AddAsync(3, 1, Now.AddHours(-1)); // doctor 3 is inactive

        Assert.True((await _f.Service.CompleteAsync(appointment.Id, None)).Succeeded);
    }

    // Edge case: a doctor who is on leave today can still complete the visits already held.
    [Fact]
    public async Task An_appointment_on_a_leave_day_can_be_completed()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        _f.Doctors.Leave.Add((1, DateOnly.FromDateTime(Now)));

        Assert.True((await _f.Service.CompleteAsync(appointment.Id, None)).Succeeded);
    }

    // Edge case: only the chosen appointment changes.
    [Fact]
    public async Task Other_appointments_are_not_touched()
    {
        var chosen = await _f.AddAsync(1, 1, Now.AddHours(-2));
        var sameDoctor = await _f.AddAsync(1, 2, Now.AddHours(-1));
        var samePatient = await _f.AddAsync(2, 1, Now.AddHours(-1));

        await _f.Service.CompleteAsync(chosen.Id, None);

        Assert.Equal(AppointmentStatus.Scheduled, sameDoctor.Status);
        Assert.Equal(AppointmentStatus.Scheduled, samePatient.Status);
        Assert.Equal(0, sameDoctor.Version);
        Assert.Equal(0, samePatient.Version);
    }

    // ---- negative ----

    // Negative
    [Fact]
    public async Task An_appointment_that_has_not_started_cannot_be_marked_completed()
    {
        var appointment = await _f.AddAsync(1, 1, BookingFixture.Tomorrow9);

        var outcome = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(CompleteError.NotStartedYet, outcome.Error);
        Assert.Equal("This appointment has not started yet, so it cannot be marked as completed.", outcome.Message);
        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
        Assert.Equal(0, appointment.Version);
    }

    // Edge case: one minute before the start is still too early.
    [Fact]
    public async Task An_appointment_starting_in_one_minute_cannot_be_marked_completed()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddMinutes(1));

        var outcome = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(CompleteError.NotStartedYet, outcome.Error);
    }

    // Edge case: a booking moved to a later time has to wait for the new time.
    [Fact]
    public async Task A_rescheduled_appointment_is_judged_by_its_new_time()
    {
        var booked = (await _f.BookAsync(1, 1, BookingFixture.Tomorrow9)).Appointment!;
        await _f.Service.RescheduleAsync(booked.Id, BookingFixture.Tomorrow9.AddMinutes(30), None);

        var outcome = await _f.Service.CompleteAsync(booked.Id, None);

        Assert.Equal(CompleteError.NotStartedYet, outcome.Error);
    }

    // Negative
    [Theory]
    [InlineData(999)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task An_unknown_appointment_reports_not_found(int id)
    {
        var outcome = await _f.Service.CompleteAsync(id, None);

        Assert.Equal(CompleteError.NotFound, outcome.Error);
        Assert.Null(outcome.Appointment);
        Assert.False(outcome.Succeeded);
    }

    // Negative
    [Theory]
    [InlineData(AppointmentStatus.Cancelled, "This one is cancelled.")]
    [InlineData(AppointmentStatus.Completed, "This one is completed.")]
    [InlineData(AppointmentStatus.NoShow, "This one is a no-show.")]
    public async Task Only_scheduled_appointments_can_be_marked_completed(AppointmentStatus status, string ending)
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1), status);

        var outcome = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(CompleteError.NotScheduled, outcome.Error);
        Assert.Equal($"Only scheduled appointments can be marked as completed. {ending}", outcome.Message);
        Assert.Equal(status, appointment.Status);
        Assert.Equal(0, appointment.Version);
    }

    // Edge case: a cancelled appointment stays cancelled, with its details.
    [Fact]
    public async Task A_cancelled_appointment_keeps_its_cancellation_details()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1), AppointmentStatus.Cancelled, CancelledBy.Clinic, "Power cut");

        await _f.Service.CompleteAsync(appointment.Id, None);

        var stored = await StoredAsync(appointment.Id);
        Assert.Equal((AppointmentStatus.Cancelled, CancelledBy.Clinic, "Power cut"), (stored!.Status, stored.CancelledBy, stored.CancelReason));
    }

    // Edge case: asking twice changes nothing the second time.
    [Fact]
    public async Task Marking_the_same_appointment_twice_is_refused_the_second_time()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        await _f.Service.CompleteAsync(appointment.Id, None);
        var second = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(CompleteError.NotScheduled, second.Error);
        Assert.Equal(1, appointment.Version);
    }

    // Negative: someone else changed the appointment after this request read it.
    [Fact]
    public async Task A_change_made_in_the_meantime_is_not_overwritten()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Db.Database.ExecuteSqlAsync($"UPDATE Appointments SET Status = 'NoShow', Version = Version + 1 WHERE Id = {appointment.Id}");

        var outcome = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(CompleteError.Changed, outcome.Error);
        Assert.Equal("Someone else just changed this appointment. Please reload and try again.", outcome.Message);
        Assert.Equal(AppointmentStatus.NoShow, (await StoredAsync(appointment.Id))!.Status);
    }

    // ---- completed is final ----

    // Negative
    [Fact]
    public async Task A_completed_appointment_cannot_be_cancelled()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.CompleteAsync(appointment.Id, None);

        var outcome = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, "Changed my mind", None);

        Assert.Equal(CancelError.NotScheduled, outcome.Error);
        Assert.Equal("Only scheduled appointments can be cancelled. This one is completed.", outcome.Message);
        Assert.Equal(AppointmentStatus.Completed, (await StoredAsync(appointment.Id))!.Status);
    }

    // Negative
    [Fact]
    public async Task A_completed_appointment_cannot_be_rescheduled()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.CompleteAsync(appointment.Id, None);

        var outcome = await _f.Service.RescheduleAsync(appointment.Id, BookingFixture.Tomorrow9, None);

        Assert.Equal(RescheduleError.NotScheduled, outcome.Error);
        Assert.Equal("Only scheduled appointments can be rescheduled. This one is completed.", outcome.Message);
        Assert.Equal(Now.AddHours(-1), (await StoredAsync(appointment.Id))!.StartsAt);
    }

    // Negative
    [Fact]
    public async Task A_completed_appointment_cannot_be_marked_no_show()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.CompleteAsync(appointment.Id, None);

        var outcome = await _f.Service.MarkNoShowAsync(appointment.Id, None);

        Assert.Equal(NoShowError.NotScheduled, outcome.Error);
        Assert.Equal("Only scheduled appointments can be marked as no-show. This one is completed.", outcome.Message);
    }

    // Negative: no-show and completed exclude each other, whichever comes first.
    [Fact]
    public async Task A_no_show_cannot_be_marked_completed_afterwards()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.MarkNoShowAsync(appointment.Id, None);

        var outcome = await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(CompleteError.NotScheduled, outcome.Error);
        Assert.Equal("Only scheduled appointments can be marked as completed. This one is a no-show.", outcome.Message);
        Assert.Equal(AppointmentStatus.NoShow, (await StoredAsync(appointment.Id))!.Status);
    }

    // Negative
    [Fact]
    public async Task A_cancelled_appointment_cannot_be_marked_completed_afterwards()
    {
        var booked = (await _f.BookAsync(1, 1, BookingFixture.Tomorrow9)).Appointment!;
        await _f.Service.CancelAsync(booked.Id, CancelledBy.Clinic, null, None);

        var outcome = await _f.Service.CompleteAsync(booked.Id, None);

        Assert.Equal(CompleteError.NotScheduled, outcome.Error);
    }

    // ---- what a completed appointment means elsewhere ----

    // Edge case: it is not upcoming, so it does not stop a doctor or a patient from being deleted.
    [Fact]
    public async Task A_completed_appointment_is_not_an_upcoming_appointment()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.CompleteAsync(appointment.Id, None);

        Assert.Equal(0, await _f.Service.CountUpcomingAsync(doctorId: 1, patientId: null, None));
        Assert.Equal(0, await _f.Service.CountUpcomingAsync(doctorId: null, patientId: 1, None));
    }

    // Edge case: it is listed under its own status filter and no other.
    [Fact]
    public async Task The_list_can_be_filtered_by_completed()
    {
        var done = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.AddAsync(2, 2, BookingFixture.Tomorrow9);
        await _f.Service.CompleteAsync(done.Id, None);

        var completed = (await _f.Service.ListAsync(new AppointmentListRequest { Status = AppointmentStatus.Completed }, None)).Items;
        var scheduled = (await _f.Service.ListAsync(new AppointmentListRequest { Status = AppointmentStatus.Scheduled }, None)).Items;

        Assert.Equal(done.Id, Assert.Single(completed).Id);
        Assert.DoesNotContain(scheduled, a => a.Id == done.Id);
    }

    // Edge case: the slot stays used. The time has passed, but the history must not show two visits at once.
    [Fact]
    public async Task A_completed_appointment_still_holds_its_slot()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.CompleteAsync(appointment.Id, None);
        var repository = new AppointmentRepository(_f.Db);

        Assert.True(await repository.IsDoctorBusyAsync(1, appointment.StartsAt, None));
        Assert.True(await repository.IsPatientBusyAsync(1, appointment.StartsAt, None));
    }

    // Edge case: cancelling a doctor's day leaves completed visits alone.
    [Fact]
    public async Task Cancelling_a_doctors_day_leaves_completed_appointments_alone()
    {
        var done = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.CompleteAsync(done.Id, None);

        var outcome = await _f.Service.CancelDoctorDaysAsync(1, [DateOnly.FromDateTime(Now)], reason: null, None);

        Assert.Equal(0, outcome.Cancelled);
        Assert.Equal(AppointmentStatus.Completed, done.Status);
    }

    // Edge case: delete-all removes completed appointments too.
    [Fact]
    public async Task Deleting_everything_removes_completed_appointments_too()
    {
        var done = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Service.CompleteAsync(done.Id, None);

        Assert.Equal(1, await _f.Service.DeleteAllAsync(None));
        Assert.Null(await StoredAsync(done.Id));
    }
}
