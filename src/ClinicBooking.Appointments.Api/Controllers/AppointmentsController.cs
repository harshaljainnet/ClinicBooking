using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBooking.Appointments.Api.Controllers;

[ApiController]
[Route("api/appointments")]
public class AppointmentsController(AppointmentService appointments) : ControllerBase
{
    /// <summary>One page of appointments: filters, sortBy (When, Doctor, Patient), descending, page and pageSize.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AppointmentResponse>>> GetAll([FromQuery] AppointmentListRequest request, CancellationToken ct) =>
        await appointments.ListAsync(request, ct);

    /// <summary>The counts on the home page: scheduled today, and still to come.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<AppointmentSummary>> GetSummary(CancellationToken ct) =>
        await appointments.GetSummaryAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AppointmentResponse>> GetById(int id, CancellationToken ct)
    {
        var appointment = await appointments.GetAsync(id, ct);
        return appointment is null ? NotFound() : appointment;
    }

    /// <summary>Free slot start times for a doctor on one day.</summary>
    [HttpGet("availability")]
    public async Task<ActionResult<List<DateTime>>> GetAvailability(
        [FromQuery] int doctorId, [FromQuery] DateOnly date, CancellationToken ct) =>
        await appointments.GetFreeSlotsAsync(doctorId, date, ct);

    /// <summary>Number of upcoming scheduled appointments for a doctor and/or a patient.</summary>
    [HttpGet("upcoming-count")]
    public async Task<ActionResult<CountResponse>> GetUpcomingCount(
        [FromQuery] int? doctorId, [FromQuery] int? patientId, CancellationToken ct)
    {
        if (doctorId is null && patientId is null)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Missing filter", detail: "Pass a doctorId or a patientId.");

        return new CountResponse(await appointments.CountUpcomingAsync(doctorId, patientId, ct));
    }

    [HttpPost]
    public async Task<ActionResult<AppointmentResponse>> Book(BookAppointmentRequest request, CancellationToken ct)
    {
        var outcome = await appointments.BookAsync(request.DoctorId, request.PatientId, request.StartsAt, request.Reason, ct);

        if (outcome.Succeeded)
            return CreatedAtAction(nameof(GetById), new { id = outcome.Appointment!.Id }, AppointmentResponse.From(outcome.Appointment));

        // Busy slots are conflicts; everything else is a request that cannot be processed as sent.
        var status = outcome.Error is BookingError.DoctorBusy or BookingError.PatientBusy
            ? StatusCodes.Status409Conflict
            : StatusCodes.Status422UnprocessableEntity;
        return Problem(statusCode: status, title: "Appointment could not be booked", detail: outcome.Message);
    }

    /// <summary>Deletes every appointment. Only where the AllowDeleteAll setting is on, because there is no sign-in yet.</summary>
    [HttpDelete("all")]
    public async Task<ActionResult<CountResponse>> DeleteAll([FromServices] IConfiguration configuration, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("AllowDeleteAll"))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not allowed",
                detail: "Deleting all data is switched off here.");

        return new CountResponse(await appointments.DeleteAllAsync(ct));
    }

    [HttpPost("{id:int}/reschedule")]
    public async Task<ActionResult<AppointmentResponse>> Reschedule(int id, RescheduleRequest request, CancellationToken ct)
    {
        var outcome = await appointments.RescheduleAsync(id, request.StartsAt, ct);

        if (outcome.Succeeded)
            return AppointmentResponse.From(outcome.Appointment!);
        if (outcome.Error is RescheduleError.NotFound)
            return NotFound();

        var status = outcome.Error is RescheduleError.InvalidSlot or RescheduleError.DoctorUnavailable
            ? StatusCodes.Status422UnprocessableEntity
            : StatusCodes.Status409Conflict;
        return Problem(statusCode: status, title: "Appointment could not be rescheduled", detail: outcome.Message);
    }

    /// <summary>Cancels all of a doctor's upcoming appointments on the given days.</summary>
    [HttpPost("cancel-doctor-days")]
    public async Task<ActionResult<CountResponse>> CancelDoctorDays(CancelDoctorDaysRequest request, CancellationToken ct)
    {
        var outcome = await appointments.CancelDoctorDaysAsync(request.DoctorId, request.Dates, request.Reason, ct);
        return outcome.Succeeded
            ? new CountResponse(outcome.Cancelled)
            : Problem(statusCode: StatusCodes.Status409Conflict, title: "Appointments could not be cancelled", detail: outcome.Error);
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<AppointmentResponse>> Cancel(int id, CancelAppointmentRequest request, CancellationToken ct)
    {
        var outcome = await appointments.CancelAsync(id, request.CancelledBy!.Value, request.Reason, ct);

        return outcome.Error switch
        {
            null => AppointmentResponse.From(outcome.Appointment!),
            CancelError.NotFound => NotFound(),
            _ => Problem(statusCode: StatusCodes.Status409Conflict, title: "Appointment could not be cancelled", detail: outcome.Message)
        };
    }

    /// <summary>The visit took place: a scheduled appointment whose time has come is marked as completed.</summary>
    [HttpPost("{id:int}/complete")]
    public async Task<ActionResult<AppointmentResponse>> Complete(int id, CancellationToken ct)
    {
        var outcome = await appointments.CompleteAsync(id, ct);

        return outcome.Error switch
        {
            null => AppointmentResponse.From(outcome.Appointment!),
            CompleteError.NotFound => NotFound(),
            _ => Problem(statusCode: StatusCodes.Status409Conflict, title: "Appointment could not be marked as completed", detail: outcome.Message)
        };
    }

    /// <summary>The patient did not come to a scheduled appointment whose time has come.</summary>
    [HttpPost("{id:int}/no-show")]
    public async Task<ActionResult<AppointmentResponse>> MarkNoShow(int id, CancellationToken ct)
    {
        var outcome = await appointments.MarkNoShowAsync(id, ct);

        return outcome.Error switch
        {
            null => AppointmentResponse.From(outcome.Appointment!),
            NoShowError.NotFound => NotFound(),
            _ => Problem(statusCode: StatusCodes.Status409Conflict, title: "Appointment could not be marked as no-show", detail: outcome.Message)
        };
    }
}
