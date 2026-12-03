using ClinicBooking.Appointments.Api.Booking;
using ClinicBooking.Appointments.Api.Contracts;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Api.Controllers;

[ApiController]
[Route("api/appointments")]
public class AppointmentsController(AppointmentsDbContext db, BookingService booking) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AppointmentResponse>>> GetAll(
        [FromQuery] int? doctorId, [FromQuery] int? patientId, [FromQuery] AppointmentStatus? status,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var query = db.Appointments.AsNoTracking();

        if (doctorId is not null) query = query.Where(a => a.DoctorId == doctorId);
        if (patientId is not null) query = query.Where(a => a.PatientId == patientId);
        if (status is not null) query = query.Where(a => a.Status == status);
        if (from is not null) query = query.Where(a => a.StartsAt >= from.Value.ToDateTime(TimeOnly.MinValue));
        if (to is not null) query = query.Where(a => a.StartsAt < to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var appointments = await query.OrderBy(a => a.StartsAt).ToListAsync(ct);
        return appointments.Select(ToResponse).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AppointmentResponse>> GetById(int id, CancellationToken ct)
    {
        var appointment = await db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        return appointment is null ? NotFound() : ToResponse(appointment);
    }

    /// <summary>Free slot start times for a doctor on one day.</summary>
    [HttpGet("availability")]
    public async Task<ActionResult<List<DateTime>>> GetAvailability(
        [FromQuery] int doctorId, [FromQuery] DateOnly date, CancellationToken ct) =>
        await booking.GetFreeSlotsAsync(doctorId, date, ct);

    /// <summary>Number of upcoming scheduled appointments for a doctor and/or a patient.</summary>
    [HttpGet("upcoming-count")]
    public async Task<ActionResult<CountResponse>> GetUpcomingCount(
        [FromQuery] int? doctorId, [FromQuery] int? patientId, CancellationToken ct)
    {
        if (doctorId is null && patientId is null)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Missing filter", detail: "Pass a doctorId or a patientId.");

        return new CountResponse(await booking.CountUpcomingAsync(doctorId, patientId, ct));
    }

    [HttpPost]
    public async Task<ActionResult<AppointmentResponse>> Book(BookAppointmentRequest request, CancellationToken ct)
    {
        var outcome = await booking.BookAsync(request.DoctorId, request.PatientId, request.StartsAt, request.Reason, ct);

        if (outcome.Succeeded)
            return CreatedAtAction(nameof(GetById), new { id = outcome.Appointment!.Id }, ToResponse(outcome.Appointment));

        // Busy slots are conflicts; everything else is a request that cannot be processed as sent.
        var status = outcome.Error is BookingError.DoctorBusy or BookingError.PatientBusy
            ? StatusCodes.Status409Conflict
            : StatusCodes.Status422UnprocessableEntity;
        return Problem(statusCode: status, title: "Appointment could not be booked", detail: outcome.Message);
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<AppointmentResponse>> Cancel(int id, CancellationToken ct)
    {
        var outcome = await booking.CancelAsync(id, ct);

        return outcome.Error switch
        {
            null => ToResponse(outcome.Appointment!),
            CancelError.NotFound => NotFound(),
            _ => Problem(statusCode: StatusCodes.Status409Conflict, title: "Appointment could not be cancelled", detail: outcome.Message)
        };
    }

    private static AppointmentResponse ToResponse(Appointment a) =>
        new(a.Id, a.DoctorId, a.DoctorName, a.PatientId, a.PatientName, a.StartsAt, a.EndsAt, a.Status, a.Reason);
}
