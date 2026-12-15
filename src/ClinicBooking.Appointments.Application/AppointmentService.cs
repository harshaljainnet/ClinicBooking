using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Application;

/// <summary>The booking rules and the appointment queries. Controllers stay thin and this class is easy to unit test.</summary>
public class AppointmentService(
    IAppointmentRepository appointments,
    IDoctorsClient doctors,
    IPatientsClient patients,
    TimeProvider clock)
{
    private const string PatientBusyMessage = "The patient already has an appointment at that time.";

    private DateTime Now => clock.GetLocalNow().DateTime;

    private DateOnly LastBookableDay => ClinicSchedule.LastBookableDay(DateOnly.FromDateTime(Now));

    public async Task<List<AppointmentResponse>> ListAsync(AppointmentFilter filter, CancellationToken ct) =>
        (await appointments.ListAsync(filter, ct)).Select(AppointmentResponse.From).ToList();

    public async Task<AppointmentResponse?> GetAsync(int id, CancellationToken ct) =>
        await appointments.GetAsync(id, ct) is { } appointment ? AppointmentResponse.From(appointment) : null;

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

        if (await appointments.IsDoctorBusyAsync(doctorId, startsAt, ct))
            return Fail(BookingError.DoctorBusy, "The doctor is already booked at that time.");
        if (await appointments.IsPatientBusyAsync(patientId, startsAt, ct))
            return Fail(BookingError.PatientBusy, PatientBusyMessage);

        var appointment = new Appointment
        {
            DoctorId = doctor.Id,
            PatientId = patient.Id,
            DoctorName = doctor.FullName,
            PatientName = patient.FullName,
            StartsAt = startsAt,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        };

        try
        {
            await appointments.AddAsync(appointment, ct);
        }
        catch (SlotTakenException ex)
        {
            // Someone booked the same slot between our check and the save. The unique indexes caught it.
            return ex.Clash == SlotClash.Patient
                ? Fail(BookingError.PatientBusy, PatientBusyMessage)
                : Fail(BookingError.DoctorBusy, "That time was just taken. Please choose another time.");
        }

        return new BookingOutcome(appointment);
    }

    public async Task<CancelOutcome> CancelAsync(int id, CancellationToken ct)
    {
        var appointment = await appointments.GetForUpdateAsync(id, ct);
        if (appointment is null)
            return new CancelOutcome(null, CancelError.NotFound);
        if (appointment.Status != AppointmentStatus.Scheduled)
            return new CancelOutcome(appointment, CancelError.NotScheduled, $"Only scheduled appointments can be cancelled. This one is {appointment.Status.ToString().ToLower()}.");
        if (appointment.StartsAt <= Now)
            return new CancelOutcome(appointment, CancelError.AlreadyStarted, "This appointment has already started and can no longer be cancelled.");

        appointment.Status = AppointmentStatus.Cancelled;
        await appointments.SaveChangesAsync(ct);
        return new CancelOutcome(appointment);
    }

    /// <summary>The free slot start times of a doctor on a day. Past slots, booked slots and days too far ahead are left out.</summary>
    public async Task<List<DateTime>> GetFreeSlotsAsync(int doctorId, DateOnly day, CancellationToken ct)
    {
        if (day > LastBookableDay) return [];

        var taken = await appointments.GetBookedTimesAsync(doctorId, day, ct);

        var now = Now;
        return ClinicSchedule.SlotsOf(day).Where(s => s > now && !taken.Contains(s)).ToList();
    }

    /// <summary>Upcoming scheduled appointments of a doctor and/or a patient. Used by the other services before they delete a record.</summary>
    public Task<int> CountUpcomingAsync(int? doctorId, int? patientId, CancellationToken ct) =>
        appointments.CountScheduledAfterAsync(doctorId, patientId, Now, ct);

    private static BookingOutcome Fail(BookingError error, string message) => new(null, error, message);
}
