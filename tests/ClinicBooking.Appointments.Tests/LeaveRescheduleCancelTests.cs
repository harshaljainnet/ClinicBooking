using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Tests;

public sealed class LeaveRescheduleCancelTests : IDisposable
{
    private static readonly DateTime Tomorrow9 = BookingFixture.Tomorrow9;
    private static readonly DateTime Tomorrow10 = Tomorrow9.AddHours(1);
    private static readonly DateOnly Tomorrow = DateOnly.FromDateTime(Tomorrow9);
    private static readonly CancellationToken None = CancellationToken.None;

    private readonly BookingFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public async Task A_doctor_on_leave_cannot_be_booked_and_has_no_free_slots()
    {
        _f.Doctors.Leave.Add((1, Tomorrow));

        var outcome = await _f.BookAsync(1, 1, Tomorrow9);

        Assert.Equal(BookingError.DoctorOnLeave, outcome.Error);
        Assert.Equal("The doctor is not available on that day.", outcome.Message);
        Assert.Empty(await _f.Service.GetFreeSlotsAsync(1, Tomorrow, None));
        Assert.True((await _f.BookAsync(2, 1, Tomorrow9)).Succeeded); // another doctor is not affected
    }

    [Theory]
    [InlineData(3)]  // inactive
    [InlineData(99)] // unknown
    public async Task There_are_no_free_slots_for_a_doctor_who_cannot_be_booked(int doctorId) =>
        Assert.Empty(await _f.Service.GetFreeSlotsAsync(doctorId, Tomorrow, None));

    [Fact]
    public async Task Free_slots_need_the_Doctors_service()
    {
        _f.Doctors.Unavailable = true;

        await Assert.ThrowsAsync<DependencyUnavailableException>(() => _f.Service.GetFreeSlotsAsync(1, Tomorrow, None));
    }

    [Fact]
    public async Task Rescheduling_moves_the_appointment_and_frees_the_old_slot()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);

        var outcome = await _f.Service.RescheduleAsync(appointment.Id, Tomorrow10, None);

        Assert.True(outcome.Succeeded);
        Assert.Equal(Tomorrow10, outcome.Appointment!.StartsAt);
        var free = await _f.Service.GetFreeSlotsAsync(1, Tomorrow, None);
        Assert.Contains(Tomorrow9, free);
        Assert.DoesNotContain(Tomorrow10, free);
    }

    // Negative
    [Theory]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task Only_scheduled_appointments_can_be_rescheduled(AppointmentStatus status)
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9, status);

        var outcome = await _f.Service.RescheduleAsync(appointment.Id, Tomorrow10, None);

        Assert.Equal(RescheduleError.NotScheduled, outcome.Error);
    }

    [Fact]
    public async Task A_started_or_missing_appointment_cannot_be_rescheduled()
    {
        var started = await _f.AddAsync(1, 1, BookingFixture.Now.AddHours(-1));

        Assert.Equal(RescheduleError.AlreadyStarted, (await _f.Service.RescheduleAsync(started.Id, Tomorrow10, None)).Error);
        Assert.Equal(RescheduleError.NotFound, (await _f.Service.RescheduleAsync(999, Tomorrow10, None)).Error);
    }

    [Theory]
    [InlineData("2026-12-02T09:00")] // the time it already has
    [InlineData("2026-12-01T09:00")] // past
    [InlineData("2026-12-02T09:15")] // off the grid
    [InlineData("2026-12-05T09:00")] // Saturday
    [InlineData("2027-03-02T09:00")] // more than 90 days ahead
    public async Task The_new_time_follows_the_booking_rules(string startsAt)
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);

        var outcome = await _f.Service.RescheduleAsync(appointment.Id, DateTime.Parse(startsAt), None);

        Assert.Equal(RescheduleError.InvalidSlot, outcome.Error);
    }

    [Fact]
    public async Task Rescheduling_is_refused_onto_leave_or_for_an_inactive_doctor()
    {
        var onLeave = await _f.AddAsync(1, 1, Tomorrow9);
        var inactive = await _f.AddAsync(3, 2, Tomorrow9);
        _f.Doctors.Leave.Add((1, Tomorrow.AddDays(1)));

        Assert.Equal(RescheduleError.DoctorUnavailable,
            (await _f.Service.RescheduleAsync(onLeave.Id, Tomorrow9.AddDays(1), None)).Error);
        Assert.Equal(RescheduleError.DoctorUnavailable,
            (await _f.Service.RescheduleAsync(inactive.Id, Tomorrow10, None)).Error);
    }

    [Fact]
    public async Task Rescheduling_is_refused_onto_a_busy_slot()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);
        await _f.AddAsync(1, 2, Tomorrow10);              // the doctor is busy at 10:00
        await _f.AddAsync(2, 1, Tomorrow10.AddHours(1));  // the patient is busy at 11:00

        Assert.Equal(RescheduleError.DoctorBusy,
            (await _f.Service.RescheduleAsync(appointment.Id, Tomorrow10, None)).Error);
        Assert.Equal(RescheduleError.PatientBusy,
            (await _f.Service.RescheduleAsync(appointment.Id, Tomorrow10.AddHours(1), None)).Error);
    }

    [Fact]
    public async Task A_change_made_in_the_meantime_is_not_overwritten()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);
        // Someone else cancels it, after this request has already read it.
        await _f.Db.Database.ExecuteSqlAsync($"UPDATE Appointments SET Status = 'Cancelled', Version = Version + 1 WHERE Id = {appointment.Id}");

        var outcome = await _f.Service.RescheduleAsync(appointment.Id, Tomorrow10, None);

        Assert.Equal(RescheduleError.Changed, outcome.Error);
        var stored = await new AppointmentRepository(_f.Db).GetAsync(appointment.Id, None);
        Assert.Equal(AppointmentStatus.Cancelled, stored!.Status);
        Assert.Equal(Tomorrow9, stored.StartsAt);
    }

    [Fact]
    public async Task Delete_all_removes_every_appointment_whatever_its_status()
    {
        await _f.AddAsync(1, 1, Tomorrow9);
        await _f.AddAsync(2, 2, Tomorrow10, AppointmentStatus.Cancelled);
        await _f.AddAsync(1, 1, BookingFixture.Now.AddDays(-7), AppointmentStatus.Completed);

        Assert.Equal(3, await _f.Service.DeleteAllAsync(None));
        Assert.Empty(await _f.Db.Appointments.AsNoTracking().ToListAsync());
    }

    // Positive
    [Fact]
    public async Task Cancel_all_touches_only_upcoming_scheduled_appointments_of_that_doctor_on_those_days()
    {
        var first = await _f.AddAsync(1, 1, Tomorrow9);
        var second = await _f.AddAsync(1, 2, Tomorrow10);
        var otherDoctor = await _f.AddAsync(2, 1, Tomorrow10.AddHours(1));
        var otherDay = await _f.AddAsync(1, 1, Tomorrow9.AddDays(1));
        var completed = await _f.AddAsync(1, 1, Tomorrow10.AddHours(2), AppointmentStatus.Completed);
        var started = await _f.AddAsync(1, 1, BookingFixture.Now.AddHours(-1));
        var today = DateOnly.FromDateTime(BookingFixture.Now);

        var outcome = await _f.Service.CancelDoctorDaysAsync(1, [today, Tomorrow], reason: null, None);

        Assert.Equal(2, outcome.Cancelled);
        Assert.Equal(AppointmentStatus.Cancelled, first.Status);
        Assert.Equal(AppointmentStatus.Cancelled, second.Status);
        Assert.Equal(AppointmentStatus.Scheduled, otherDoctor.Status);
        Assert.Equal(AppointmentStatus.Scheduled, otherDay.Status);
        Assert.Equal(AppointmentStatus.Completed, completed.Status);
        Assert.Equal(AppointmentStatus.Scheduled, started.Status);
    }
}
