using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Tests;

/// <summary>Who cancelled an appointment and why. "Now" in these tests is Tuesday 1 December 2026, 10:00.</summary>
public sealed class CancelInfoTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTime Tomorrow9 = BookingFixture.Tomorrow9;

    private readonly BookingFixture _f = new();

    public void Dispose() => _f.Dispose();

    private async Task<Appointment?> StoredAsync(int id) => await new AppointmentRepository(_f.Db).GetAsync(id, None);

    // ---- cancelling one appointment ----

    // Positive
    [Theory]
    [InlineData(CancelledBy.Patient)]
    [InlineData(CancelledBy.Clinic)]
    [InlineData(CancelledBy.Doctor)]
    public async Task Who_cancelled_is_stored(CancelledBy who)
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);

        var outcome = await _f.Service.CancelAsync(appointment.Id, who, null, None);

        Assert.True(outcome.Succeeded);
        var stored = await StoredAsync(appointment.Id);
        Assert.Equal(AppointmentStatus.Cancelled, stored!.Status);
        Assert.Equal(who, stored.CancelledBy);
        Assert.Equal(1, stored.Version);
    }

    // Positive
    [Fact]
    public async Task The_reason_is_stored_and_trimmed()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);

        await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, "  Feeling better now  ", None);

        Assert.Equal("Feeling better now", (await StoredAsync(appointment.Id))!.CancelReason);
    }

    // Positive
    [Fact]
    public async Task The_response_shows_who_cancelled_and_why()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);

        var outcome = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Clinic, "Power cut", None);

        var response = AppointmentResponse.From(outcome.Appointment!);
        Assert.Equal(CancelledBy.Clinic, response.CancelledBy);
        Assert.Equal("Power cut", response.CancelReason);
    }

    // Edge case: the reason is optional, and an empty one is stored as NULL, never as "".
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_missing_or_blank_reason_is_stored_as_null(string? reason)
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);

        await _f.Service.CancelAsync(appointment.Id, CancelledBy.Doctor, reason, None);

        var stored = await StoredAsync(appointment.Id);
        Assert.Equal(CancelledBy.Doctor, stored!.CancelledBy);
        Assert.Null(stored.CancelReason);
    }

    // Edge case: the longest reason allowed is kept whole.
    [Fact]
    public async Task A_reason_of_the_longest_allowed_length_is_kept_whole()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);
        var reason = new string('a', Appointment.CancelReasonMaxLength);

        await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, reason, None);

        Assert.Equal(reason, (await StoredAsync(appointment.Id))!.CancelReason);
    }

    // Negative: a refused cancel does not write anything.
    [Fact]
    public async Task A_refused_cancel_stores_no_details()
    {
        var started = await _f.AddAsync(1, 1, BookingFixture.Now.AddHours(-1));
        var completed = await _f.AddAsync(2, 2, Tomorrow9, AppointmentStatus.Completed);

        await _f.Service.CancelAsync(started.Id, CancelledBy.Patient, "Too late", None);
        await _f.Service.CancelAsync(completed.Id, CancelledBy.Patient, "Too late", None);
        await _f.Service.CancelAsync(999, CancelledBy.Patient, "No such one", None);

        foreach (var id in new[] { started.Id, completed.Id })
        {
            var stored = await StoredAsync(id);
            Assert.Null(stored!.CancelledBy);
            Assert.Null(stored.CancelReason);
        }
    }

    // Edge case: cancelling twice keeps the first person and reason.
    [Fact]
    public async Task Cancelling_again_does_not_replace_the_first_details()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);
        await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, "First reason", None);

        var second = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Clinic, "Second reason", None);

        Assert.Equal(CancelError.NotScheduled, second.Error);
        var stored = await StoredAsync(appointment.Id);
        Assert.Equal(CancelledBy.Patient, stored!.CancelledBy);
        Assert.Equal("First reason", stored.CancelReason);
        Assert.Equal(1, stored.Version);
    }

    // Negative: someone else changed the appointment after this request read it.
    [Fact]
    public async Task A_change_made_in_the_meantime_is_not_overwritten_by_a_cancel()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);
        await _f.Db.Database.ExecuteSqlAsync($"UPDATE Appointments SET Status = 'Completed', Version = Version + 1 WHERE Id = {appointment.Id}");

        var outcome = await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, "Late change", None);

        Assert.Equal(CancelError.Changed, outcome.Error);
        var stored = await StoredAsync(appointment.Id);
        Assert.Equal(AppointmentStatus.Completed, stored!.Status);
        Assert.Null(stored.CancelledBy);
        Assert.Null(stored.CancelReason);
    }

    // Edge case: moving an appointment to another time does not touch the cancellation details.
    [Fact]
    public async Task Rescheduling_adds_no_cancellation_details()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);

        await _f.Service.RescheduleAsync(appointment.Id, Tomorrow9.AddHours(1), None);

        var stored = await StoredAsync(appointment.Id);
        Assert.Equal(AppointmentStatus.Scheduled, stored!.Status);
        Assert.Null(stored.CancelledBy);
        Assert.Null(stored.CancelReason);
    }

    // Edge case: a cancelled appointment still frees the slot, whoever cancelled it.
    [Fact]
    public async Task A_cancelled_slot_can_be_booked_again()
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);
        await _f.Service.CancelAsync(appointment.Id, CancelledBy.Patient, "Changed plans", None);

        var outcome = await _f.BookAsync(1, 2, Tomorrow9);

        Assert.True(outcome.Succeeded);
    }

    // ---- cancelling a doctor's days ----

    // Positive
    [Fact]
    public async Task Cancelling_a_doctors_days_is_recorded_as_cancelled_by_the_doctor_with_the_reason()
    {
        var first = await _f.AddAsync(1, 1, Tomorrow9);
        var second = await _f.AddAsync(1, 2, Tomorrow9.AddHours(1));

        var outcome = await _f.Service.CancelDoctorDaysAsync(1, [DateOnly.FromDateTime(Tomorrow9)], "  Conference  ", None);

        Assert.Equal(2, outcome.Cancelled);
        foreach (var id in new[] { first.Id, second.Id })
        {
            var stored = await StoredAsync(id);
            Assert.Equal(CancelledBy.Doctor, stored!.CancelledBy);
            Assert.Equal("Conference", stored.CancelReason);
        }
    }

    // Edge case: the reason is optional here too.
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Cancelling_a_doctors_days_without_a_reason_still_records_the_doctor(string? reason)
    {
        var appointment = await _f.AddAsync(1, 1, Tomorrow9);

        await _f.Service.CancelDoctorDaysAsync(1, [DateOnly.FromDateTime(Tomorrow9)], reason, None);

        var stored = await StoredAsync(appointment.Id);
        Assert.Equal(CancelledBy.Doctor, stored!.CancelledBy);
        Assert.Null(stored.CancelReason);
    }

    // Edge case: appointments that are not cancelled get no details.
    [Fact]
    public async Task Cancelling_a_doctors_days_leaves_other_appointments_without_details()
    {
        var otherDoctor = await _f.AddAsync(2, 1, Tomorrow9);
        var otherDay = await _f.AddAsync(1, 1, Tomorrow9.AddDays(1));

        await _f.Service.CancelDoctorDaysAsync(1, [DateOnly.FromDateTime(Tomorrow9)], "Conference", None);

        foreach (var id in new[] { otherDoctor.Id, otherDay.Id })
        {
            var stored = await StoredAsync(id);
            Assert.Equal(AppointmentStatus.Scheduled, stored!.Status);
            Assert.Null(stored.CancelledBy);
            Assert.Null(stored.CancelReason);
        }
    }

    // ---- what the API accepts ----

    // Positive
    [Theory]
    [InlineData(CancelledBy.Patient, "Feeling better")]
    [InlineData(CancelledBy.Clinic, null)]
    [InlineData(CancelledBy.Doctor, "")]
    public void A_cancel_request_with_who_cancelled_is_valid(CancelledBy who, string? reason) =>
        Assert.Empty(Validate(new CancelAppointmentRequest { CancelledBy = who, Reason = reason }));

    // Edge case
    [Fact]
    public void A_cancel_reason_of_the_longest_allowed_length_is_valid() =>
        Assert.Empty(Validate(new CancelAppointmentRequest
        {
            CancelledBy = CancelledBy.Patient, Reason = new string('a', Appointment.CancelReasonMaxLength)
        }));

    // Edge case
    [Fact]
    public void A_cancel_reason_one_character_too_long_is_refused() =>
        Assert.Contains(nameof(CancelAppointmentRequest.Reason), Validate(new CancelAppointmentRequest
        {
            CancelledBy = CancelledBy.Patient, Reason = new string('a', Appointment.CancelReasonMaxLength + 1)
        }));

    // Negative
    [Fact]
    public void A_cancel_request_must_say_who_cancelled()
    {
        var errors = Validate(new CancelAppointmentRequest { Reason = "No one said" });

        Assert.Equal("Please say who cancelled the appointment.", errors[nameof(CancelAppointmentRequest.CancelledBy)]);
    }

    // Negative: a number that is not one of the three people.
    [Fact]
    public void A_cancel_request_with_an_unknown_number_is_refused() =>
        Assert.Contains(nameof(CancelAppointmentRequest.CancelledBy),
            Validate(new CancelAppointmentRequest { CancelledBy = (CancelledBy)99 }));

    // Negative
    [Fact]
    public void A_doctor_days_reason_that_is_too_long_is_refused() =>
        Assert.Contains(nameof(CancelDoctorDaysRequest.Reason), Validate(new CancelDoctorDaysRequest
        {
            DoctorId = 1, Dates = [DateOnly.FromDateTime(Tomorrow9)], Reason = new string('a', Appointment.CancelReasonMaxLength + 1)
        }));

    // Edge case: the reason on a doctor's days is optional.
    [Fact]
    public void A_doctor_days_request_without_a_reason_is_valid() =>
        Assert.Empty(Validate(new CancelDoctorDaysRequest { DoctorId = 1, Dates = [DateOnly.FromDateTime(Tomorrow9)] }));

    // Positive: the API reads the person by name, as the Web app sends it.
    [Fact]
    public void The_api_reads_who_cancelled_by_name()
    {
        var request = JsonSerializer.Deserialize<CancelAppointmentRequest>("""{"cancelledBy":"Clinic","reason":"Power cut"}""", ApiJson);

        Assert.Equal(CancelledBy.Clinic, request!.CancelledBy);
        Assert.Equal("Power cut", request.Reason);
    }

    // Negative: a name that is not one of the three people cannot be read.
    [Fact]
    public void The_api_refuses_a_name_that_is_not_one_of_the_three() =>
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<CancelAppointmentRequest>("""{"cancelledBy":"Receptionist"}""", ApiJson));

    // Negative: nothing was sent for who cancelled.
    [Fact]
    public void A_request_without_who_cancelled_reads_as_missing()
    {
        var request = JsonSerializer.Deserialize<CancelAppointmentRequest>("""{"reason":"Only a reason"}""", ApiJson);

        Assert.Null(request!.CancelledBy);
    }

    // The same JSON options as Program.cs of the API.
    private static readonly JsonSerializerOptions ApiJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>The validation errors by property name, as the API would find them.</summary>
    private static Dictionary<string, string?> Validate(object request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results.SelectMany(r => r.MemberNames.Select(n => (n, r.ErrorMessage))).ToDictionary(x => x.n, x => x.ErrorMessage);
    }
}
