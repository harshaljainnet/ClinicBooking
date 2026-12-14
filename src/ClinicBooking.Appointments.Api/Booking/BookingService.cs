using ClinicBooking.Appointments.Api.Clients;
using ClinicBooking.Appointments.Domain;
using ClinicBooking.Appointments.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Api.Booking;

public enum BookingError { DoctorNotFound, DoctorInactive, PatientNotFound, InvalidSlot, DoctorBusy, PatientBusy }

public record BookingOutcome(Appointment? Appointment, BookingError? Error = null, string? Message = null)
{
    public bool Succeeded => Appointment is not null;
}

public enum CancelError { NotFound, NotScheduled, AlreadyStarted }

public record CancelOutcome(Appointment? Appointment, CancelError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}

/// <summary>The booking rules. Controllers stay thin and this class is easy to unit test.</summary>
public class BookingService(
    AppointmentsDbContext db,
    IDoctorsClient doctors,
    IPatientsClient patients,
    TimeProvider clock)
{
    private DateTime Now => clock.GetLocalNow().DateTime;

    private DateOnly LastBookableDay => ClinicSchedule.LastBookableDay(DateOnly.FromDateTime(Now));

    public async Task<BookingOutcome> BookAsync(int doctorId, int patientId, DateTime startsAt, string? reason, CancellationToken ct)
    {
        // Cheap checks first, before calling other services.
        if (startsAt <= Now)
            return Fail(BookingError.InvalidSlot, "The appointment must be in the future.");
        if (DateOnly.FromDateTime(startsAt) > LastBookableDay)
            return Fail(BookingError.InvalidSlot,
                $"Appointments can be booked up to {ClinicSchedule.MaxDaysAhead} days ahead.");
        if (!ClinicSchedule.IsValidSlot(startsAt))
            return Fail(BookingError.InvalidSlot,
                $"Appointments are every {ClinicSchedule.SlotMinutes} minutes, {ClinicSchedule.Opens:HH:mm} to {ClinicSchedule.Closes:HH:mm}, Monday to Friday.");

        var doctor = await doctors.GetAsync(doctorId, ct);
        if (doctor is null) return Fail(BookingError.DoctorNotFound, "The selected doctor does not exist.");
        if (!doctor.IsActive) return Fail(BookingError.DoctorInactive, "The selected doctor is not accepting appointments.");

        var patient = await patients.GetAsync(patientId, ct);
        if (patient is null) return Fail(BookingError.PatientNotFound, "The selected patient does not exist.");

        if (await IsBusy(a => a.DoctorId == doctorId, startsAt, ct))
            return Fail(BookingError.DoctorBusy, "The doctor is already booked at that time.");
        if (await IsBusy(a => a.PatientId == patientId, startsAt, ct))
            return Fail(BookingError.PatientBusy, "The patient already has an appointment at that time.");

        var appointment = new Appointment
        {
            DoctorId = doctor.Id,
            PatientId = patient.Id,
            DoctorName = doctor.FullName,
            PatientName = patient.FullName,
            StartsAt = startsAt,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        };

        db.Appointments.Add(appointment);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Someone booked the same slot between our check and the save. The unique indexes caught it.
            return Fail(BookingError.DoctorBusy, "That time was just taken. Please choose another time.");
        }

        return new BookingOutcome(appointment);
    }

    public async Task<CancelOutcome> CancelAsync(int id, CancellationToken ct)
    {
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (appointment is null)
            return new CancelOutcome(null, CancelError.NotFound);
        if (appointment.Status != AppointmentStatus.Scheduled)
            return new CancelOutcome(appointment, CancelError.NotScheduled, $"Only scheduled appointments can be cancelled. This one is {appointment.Status.ToString().ToLower()}.");
        if (appointment.StartsAt <= Now)
            return new CancelOutcome(appointment, CancelError.AlreadyStarted, "This appointment has already started and can no longer be cancelled.");

        appointment.Status = AppointmentStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        return new CancelOutcome(appointment);
    }

    /// <summary>The free slot start times of a doctor on a day. Past slots, booked slots and days too far ahead are left out.</summary>
    public async Task<List<DateTime>> GetFreeSlotsAsync(int doctorId, DateOnly day, CancellationToken ct)
    {
        if (day > LastBookableDay) return [];

        var taken = await db.Appointments
            .Where(a => a.DoctorId == doctorId && a.Status != AppointmentStatus.Cancelled
                        && a.StartsAt >= day.ToDateTime(TimeOnly.MinValue) && a.StartsAt < day.AddDays(1).ToDateTime(TimeOnly.MinValue))
            .Select(a => a.StartsAt)
            .ToListAsync(ct);

        var now = Now;
        return ClinicSchedule.SlotsOf(day).Where(s => s > now && !taken.Contains(s)).ToList();
    }

    /// <summary>Upcoming scheduled appointments of a doctor and/or a patient. Used by the other services before they delete a record.</summary>
    public Task<int> CountUpcomingAsync(int? doctorId, int? patientId, CancellationToken ct)
    {
        var now = Now;
        var query = db.Appointments.Where(a => a.Status == AppointmentStatus.Scheduled && a.StartsAt > now);
        if (doctorId is not null) query = query.Where(a => a.DoctorId == doctorId);
        if (patientId is not null) query = query.Where(a => a.PatientId == patientId);
        return query.CountAsync(ct);
    }

    private Task<bool> IsBusy(System.Linq.Expressions.Expression<Func<Appointment, bool>> who, DateTime startsAt, CancellationToken ct) =>
        db.Appointments.Where(who).AnyAsync(a => a.StartsAt == startsAt && a.Status != AppointmentStatus.Cancelled, ct);

    private static BookingOutcome Fail(BookingError error, string message) => new(null, error, message);
}
