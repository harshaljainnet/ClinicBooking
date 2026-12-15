using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Tests;

public class BookingServiceTests : IDisposable
{
    private readonly BookingFixture _f = new();

    public void Dispose() => _f.Dispose();

    // ---- booking: the happy path ----

    [Fact]
    public async Task Booking_a_free_slot_creates_a_scheduled_appointment_with_names()
    {
        var outcome = await _f.Service.BookAsync(1, 1, BookingFixture.Tomorrow9, "  Check-up  ", CancellationToken.None);

        Assert.True(outcome.Succeeded);
        var saved = Assert.Single(_f.Db.Appointments);
        Assert.Equal(AppointmentStatus.Scheduled, saved.Status);
        Assert.Equal("Sarah Mitchell", saved.DoctorName);
        Assert.Equal("Olivia Bennett", saved.PatientName);
        Assert.Equal("Check-up", saved.Reason);
    }

    [Fact]
    public async Task Different_doctors_and_patients_can_book_the_same_time()
    {
        Assert.True((await _f.BookAsync(1, 1, BookingFixture.Tomorrow9)).Succeeded);
        Assert.True((await _f.BookAsync(2, 2, BookingFixture.Tomorrow9)).Succeeded);
    }

    // ---- booking: slot rules ----

    [Fact]
    public async Task A_time_in_the_past_is_rejected()
    {
        var outcome = await _f.BookAsync(1, 1, new DateTime(2026, 11, 30, 9, 0, 0));

        Assert.Equal(BookingError.InvalidSlot, outcome.Error);
    }

    [Fact]
    public async Task A_slot_earlier_today_is_rejected()
    {
        var outcome = await _f.BookAsync(1, 1, new DateTime(2026, 12, 1, 9, 30, 0)); // "now" is 10:00

        Assert.Equal(BookingError.InvalidSlot, outcome.Error);
    }

    [Theory]
    [InlineData("2026-12-05T10:00:00")] // Saturday
    [InlineData("2026-12-02T09:15:00")] // off the grid
    [InlineData("2026-12-02T17:00:00")] // closing time
    [InlineData("2026-12-02T08:30:00")] // before opening
    public async Task Times_outside_the_clinic_schedule_are_rejected(string startsAt)
    {
        var outcome = await _f.BookAsync(1, 1, DateTime.Parse(startsAt));

        Assert.Equal(BookingError.InvalidSlot, outcome.Error);
        Assert.Empty(_f.Db.Appointments);
    }

    // ---- booking: how far ahead ("now" is 1 December 2026, so day 90 is 1 March 2027) ----

    [Theory]
    [InlineData("2027-03-01T09:00:00")] // day 90, earlier in the day than "now"
    [InlineData("2027-03-01T16:30:00")] // day 90, last slot
    public async Task A_slot_on_the_last_bookable_day_is_accepted(string startsAt)
    {
        var outcome = await _f.BookAsync(1, 1, DateTime.Parse(startsAt));

        Assert.True(outcome.Succeeded);
    }

    [Theory]
    [InlineData("2027-03-02T09:00:00")] // day 91
    [InlineData("2027-12-01T10:00:00")] // a year ahead
    public async Task A_slot_more_than_90_days_ahead_is_rejected(string startsAt)
    {
        var outcome = await _f.BookAsync(1, 1, DateTime.Parse(startsAt));

        Assert.Equal(BookingError.InvalidSlot, outcome.Error);
        Assert.Equal("Appointments can be booked up to 90 days ahead.", outcome.Message);
        Assert.Empty(_f.Db.Appointments);
    }


    [Fact]
    public async Task An_unknown_doctor_is_rejected()
    {
        var outcome = await _f.BookAsync(99, 1, BookingFixture.Tomorrow9);

        Assert.Equal(BookingError.DoctorNotFound, outcome.Error);
    }

    [Fact]
    public async Task An_inactive_doctor_is_rejected()
    {
        var outcome = await _f.BookAsync(3, 1, BookingFixture.Tomorrow9);

        Assert.Equal(BookingError.DoctorInactive, outcome.Error);
    }

    [Fact]
    public async Task An_unknown_patient_is_rejected()
    {
        var outcome = await _f.BookAsync(1, 99, BookingFixture.Tomorrow9);

        Assert.Equal(BookingError.PatientNotFound, outcome.Error);
    }

    [Fact]
    public async Task When_the_doctors_service_is_down_the_error_surfaces_and_nothing_is_saved()
    {
        _f.Doctors.Unavailable = true;

        await Assert.ThrowsAsync<DependencyUnavailableException>(() => _f.BookAsync(1, 1, BookingFixture.Tomorrow9));
        Assert.Empty(_f.Db.Appointments);
    }

    // ---- booking: double booking ----

    [Fact]
    public async Task A_doctor_cannot_be_booked_twice_at_the_same_time()
    {
        await _f.AddAsync(doctorId: 1, patientId: 1, BookingFixture.Tomorrow9);

        var outcome = await _f.BookAsync(1, 2, BookingFixture.Tomorrow9);

        Assert.Equal(BookingError.DoctorBusy, outcome.Error);
    }

    [Fact]
    public async Task A_patient_cannot_be_booked_twice_at_the_same_time()
    {
        await _f.AddAsync(doctorId: 1, patientId: 1, BookingFixture.Tomorrow9);

        var outcome = await _f.BookAsync(2, 1, BookingFixture.Tomorrow9);

        Assert.Equal(BookingError.PatientBusy, outcome.Error);
    }

    [Fact]
    public async Task A_cancelled_slot_can_be_booked_again()
    {
        await _f.AddAsync(1, 1, BookingFixture.Tomorrow9, AppointmentStatus.Cancelled);

        var outcome = await _f.BookAsync(1, 1, BookingFixture.Tomorrow9);

        Assert.True(outcome.Succeeded);
    }

    // ---- cancelling ----

    // Positive
    [Fact]
    public async Task Cancelling_a_future_scheduled_appointment_works()
    {
        var appointment = await _f.AddAsync(1, 1, BookingFixture.Tomorrow9);

        var outcome = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, null, CancellationToken.None);

        Assert.True(outcome.Succeeded);
        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
    }

    // Negative
    [Fact]
    public async Task Cancelling_an_unknown_appointment_reports_not_found()
    {
        var outcome = await _f.Service.CancelAsync(999, CancelledBy.Patient, null, CancellationToken.None);

        Assert.Equal(CancelError.NotFound, outcome.Error);
    }

    // Negative
    [Theory]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task Only_scheduled_appointments_can_be_cancelled(AppointmentStatus status)
    {
        var appointment = await _f.AddAsync(1, 1, BookingFixture.Tomorrow9, status);

        var outcome = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, null, CancellationToken.None);

        Assert.Equal(CancelError.NotScheduled, outcome.Error);
        Assert.Equal(status, appointment.Status);
    }

    // Negative
    [Fact]
    public async Task An_appointment_that_has_already_started_cannot_be_cancelled()
    {
        var appointment = await _f.AddAsync(1, 1, new DateTime(2026, 12, 1, 9, 30, 0)); // "now" is 10:00

        var outcome = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, null, CancellationToken.None);

        Assert.Equal(CancelError.AlreadyStarted, outcome.Error);
        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
    }

    // ---- free slots ----

    [Fact]
    public async Task Free_slots_leave_out_booked_slots_but_not_cancelled_ones()
    {
        await _f.AddAsync(1, 1, BookingFixture.Tomorrow9);
        await _f.AddAsync(1, 2, BookingFixture.Tomorrow9.AddMinutes(30), AppointmentStatus.Cancelled);
        await _f.AddAsync(2, 2, BookingFixture.Tomorrow9.AddMinutes(60)); // another doctor

        var free = await _f.Service.GetFreeSlotsAsync(1, new DateOnly(2026, 12, 2), CancellationToken.None);

        Assert.Equal(15, free.Count);
        Assert.DoesNotContain(BookingFixture.Tomorrow9, free);
        Assert.Contains(BookingFixture.Tomorrow9.AddMinutes(30), free);
        Assert.Contains(BookingFixture.Tomorrow9.AddMinutes(60), free);
    }

    [Fact]
    public async Task Free_slots_today_start_after_the_current_time()
    {
        var free = await _f.Service.GetFreeSlotsAsync(1, new DateOnly(2026, 12, 1), CancellationToken.None);

        Assert.Equal(new DateTime(2026, 12, 1, 10, 30, 0), free.First()); // "now" is 10:00
    }

    [Fact]
    public async Task Free_slots_on_a_weekend_are_empty()
    {
        var free = await _f.Service.GetFreeSlotsAsync(1, new DateOnly(2026, 12, 5), CancellationToken.None);

        Assert.Empty(free);
    }

    [Fact]
    public async Task Free_slots_are_offered_up_to_90_days_ahead_and_not_beyond()
    {
        var lastDay = await _f.Service.GetFreeSlotsAsync(1, new DateOnly(2027, 3, 1), CancellationToken.None);
        var dayAfter = await _f.Service.GetFreeSlotsAsync(1, new DateOnly(2027, 3, 2), CancellationToken.None);

        Assert.Equal(16, lastDay.Count);
        Assert.Empty(dayAfter);
    }

    // ---- counting, used to protect doctors and patients from being deleted ----

    [Fact]
    public async Task Only_upcoming_scheduled_appointments_are_counted()
    {
        await _f.AddAsync(1, 1, BookingFixture.Tomorrow9);                                          // counts
        await _f.AddAsync(1, 2, BookingFixture.Tomorrow9.AddMinutes(30));                           // counts
        await _f.AddAsync(1, 1, BookingFixture.Tomorrow9.AddMinutes(60), AppointmentStatus.Cancelled);
        await _f.AddAsync(1, 1, new DateTime(2026, 11, 30, 9, 0, 0), AppointmentStatus.Completed);
        await _f.AddAsync(2, 1, BookingFixture.Tomorrow9.AddMinutes(90));                           // other doctor

        Assert.Equal(2, await _f.Service.CountUpcomingAsync(doctorId: 1, patientId: null, CancellationToken.None));
        Assert.Equal(2, await _f.Service.CountUpcomingAsync(doctorId: null, patientId: 1, CancellationToken.None));
        Assert.Equal(0, await _f.Service.CountUpcomingAsync(doctorId: 3, patientId: null, CancellationToken.None));
    }
}
