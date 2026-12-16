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

    private const string DoctorBusyMessage = "The doctor is already booked at that time.";
    private const string OnLeaveMessage = "The doctor is not available on that day.";
    private const string JustTakenMessage = "That time was just taken. Please choose another time.";
    private const string ChangedMessage = "Someone else just changed this appointment. Please reload and try again.";

    private DateTime Now => clock.GetLocalNow().DateTime;

    private DateOnly LastBookableDay => ClinicSchedule.LastBookableDay(DateOnly.FromDateTime(Now));

    public async Task<PagedResult<AppointmentResponse>> ListAsync(AppointmentListRequest request, CancellationToken ct) =>
        (await appointments.ListAsync(request, ct)).Select(AppointmentResponse.From);

    /// <summary>The counts on the home page, by the clinic's clock.</summary>
    public async Task<AppointmentSummary> GetSummaryAsync(CancellationToken ct)
    {
        var now = Now;
        var today = await appointments.CountScheduledOnAsync(DateOnly.FromDateTime(now), ct);
        // Upcoming is tomorrow and later, so it matches the Appointments page's Upcoming filter. Later today counts as today.
        var upcoming = await appointments.CountScheduledFromAsync(now.Date.AddDays(1), ct);
        return new AppointmentSummary(today, upcoming);
    }

    public async Task<AppointmentResponse?> GetAsync(int id, CancellationToken ct) =>
        await appointments.GetAsync(id, ct) is { } appointment ? AppointmentResponse.From(appointment) : null;

    public async Task<BookingOutcome> BookAsync(int doctorId, int patientId, DateTime startsAt, string? reason, CancellationToken ct)
    {
        // Cheap checks first, before calling other services.
        if (SlotProblem(startsAt) is { } problem)
            return Fail(BookingError.InvalidSlot, problem);

        var doctor = await doctors.GetAsync(doctorId, ct);
        if (doctor is null) return Fail(BookingError.DoctorNotFound, "The selected doctor does not exist.");
        if (!doctor.IsActive) return Fail(BookingError.DoctorInactive, "The selected doctor is not accepting appointments.");

        if (await IsOnLeaveAsync(doctorId, startsAt, ct)) return Fail(BookingError.DoctorOnLeave, OnLeaveMessage);

        var patient = await patients.GetAsync(patientId, ct);
        if (patient is null) return Fail(BookingError.PatientNotFound, "The selected patient does not exist.");

        if (await appointments.IsDoctorBusyAsync(doctorId, startsAt, ct))
            return Fail(BookingError.DoctorBusy, DoctorBusyMessage);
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
                : Fail(BookingError.DoctorBusy, JustTakenMessage);
        }

        return new BookingOutcome(appointment);
    }

    public async Task<CancelOutcome> CancelAsync(int id, CancelledBy cancelledBy, string? reason, CancellationToken ct)
    {
        var appointment = await appointments.GetForUpdateAsync(id, ct);
        if (appointment is null)
            return new CancelOutcome(null, CancelError.NotFound);
        if (appointment.Status != AppointmentStatus.Scheduled)
            return new CancelOutcome(appointment, CancelError.NotScheduled, $"Only scheduled appointments can be cancelled. This one is {StatusText(appointment.Status)}.");
        if (appointment.StartsAt <= Now)
            return new CancelOutcome(appointment, CancelError.AlreadyStarted, "This appointment has already started and can no longer be cancelled.");

        Cancel(appointment, cancelledBy, reason);
        try
        {
            await appointments.SaveChangesAsync(ct);
        }
        catch (ConcurrentChangeException)
        {
            return new CancelOutcome(appointment, CancelError.Changed, ChangedMessage);
        }

        return new CancelOutcome(appointment);
    }

    /// <summary>The patient did not come. Only a scheduled appointment can be marked, and only once its start time has come.</summary>
    public async Task<NoShowOutcome> MarkNoShowAsync(int id, CancellationToken ct)
    {
        var appointment = await appointments.GetForUpdateAsync(id, ct);
        if (appointment is null)
            return new NoShowOutcome(null, NoShowError.NotFound);
        if (appointment.Status != AppointmentStatus.Scheduled)
            return new NoShowOutcome(appointment, NoShowError.NotScheduled, $"Only scheduled appointments can be marked as no-show. This one is {StatusText(appointment.Status)}.");
        if (appointment.StartsAt > Now)
            return new NoShowOutcome(appointment, NoShowError.NotStartedYet, "This appointment has not started yet, so it cannot be marked as no-show.");

        appointment.Status = AppointmentStatus.NoShow;
        appointment.Version++;
        try
        {
            await appointments.SaveChangesAsync(ct);
        }
        catch (ConcurrentChangeException)
        {
            return new NoShowOutcome(appointment, NoShowError.Changed, ChangedMessage);
        }

        return new NoShowOutcome(appointment);
    }

    /// <summary>The visit took place. Only a scheduled appointment can be marked, and only once its start time has come.</summary>
    public async Task<CompleteOutcome> CompleteAsync(int id, CancellationToken ct)
    {
        var appointment = await appointments.GetForUpdateAsync(id, ct);
        if (appointment is null)
            return new CompleteOutcome(null, CompleteError.NotFound);
        if (appointment.Status != AppointmentStatus.Scheduled)
            return new CompleteOutcome(appointment, CompleteError.NotScheduled, $"Only scheduled appointments can be marked as completed. This one is {StatusText(appointment.Status)}.");
        if (appointment.StartsAt > Now)
            return new CompleteOutcome(appointment, CompleteError.NotStartedYet, "This appointment has not started yet, so it cannot be marked as completed.");

        appointment.Status = AppointmentStatus.Completed;
        appointment.Version++;
        try
        {
            await appointments.SaveChangesAsync(ct);
        }
        catch (ConcurrentChangeException)
        {
            return new CompleteOutcome(appointment, CompleteError.Changed, ChangedMessage);
        }

        return new CompleteOutcome(appointment);
    }

    /// <summary>Cancels a doctor's appointments on the given days, as cancelled by the doctor. Appointments that have started are left alone.</summary>
    public async Task<CancelManyOutcome> CancelDoctorDaysAsync(
        int doctorId, IReadOnlyCollection<DateOnly> days, string? reason, CancellationToken ct)
    {
        var scheduled = await appointments.GetScheduledForUpdateAsync(doctorId, days, Now, ct);
        scheduled.ForEach(a => Cancel(a, CancelledBy.Doctor, reason));
        try
        {
            await appointments.SaveChangesAsync(ct);
        }
        catch (ConcurrentChangeException)
        {
            return new CancelManyOutcome(0, "Some appointments were just changed by someone else. Nothing was cancelled, please try again.");
        }

        return new CancelManyOutcome(scheduled.Count);
    }

    /// <summary>Moves an appointment to another time, with the same doctor and patient.</summary>
    public async Task<RescheduleOutcome> RescheduleAsync(int id, DateTime startsAt, CancellationToken ct)
    {
        var appointment = await appointments.GetForUpdateAsync(id, ct);
        if (appointment is null)
            return new RescheduleOutcome(null, RescheduleError.NotFound);
        if (appointment.Status != AppointmentStatus.Scheduled)
            return Refuse(RescheduleError.NotScheduled, $"Only scheduled appointments can be rescheduled. This one is {StatusText(appointment.Status)}.");
        if (appointment.StartsAt <= Now)
            return Refuse(RescheduleError.AlreadyStarted, "This appointment has already started and can no longer be rescheduled.");
        if (appointment.StartsAt == startsAt)
            return Refuse(RescheduleError.InvalidSlot, "The appointment is already at that time.");
        if (SlotProblem(startsAt) is { } problem)
            return Refuse(RescheduleError.InvalidSlot, problem);

        var doctor = await doctors.GetAsync(appointment.DoctorId, ct);
        if (doctor is null || !doctor.IsActive)
            return Refuse(RescheduleError.DoctorUnavailable, "The doctor is not accepting appointments.");
        if (await IsOnLeaveAsync(appointment.DoctorId, startsAt, ct))
            return Refuse(RescheduleError.DoctorUnavailable, OnLeaveMessage);

        if (await appointments.IsDoctorBusyAsync(appointment.DoctorId, startsAt, ct))
            return Refuse(RescheduleError.DoctorBusy, DoctorBusyMessage);
        if (await appointments.IsPatientBusyAsync(appointment.PatientId, startsAt, ct))
            return Refuse(RescheduleError.PatientBusy, PatientBusyMessage);

        appointment.StartsAt = startsAt;
        appointment.Version++;
        try
        {
            await appointments.SaveChangesAsync(ct);
        }
        catch (ConcurrentChangeException)
        {
            return Refuse(RescheduleError.Changed, ChangedMessage);
        }
        catch (SlotTakenException ex)
        {
            return ex.Clash == SlotClash.Patient
                ? Refuse(RescheduleError.PatientBusy, PatientBusyMessage)
                : Refuse(RescheduleError.DoctorBusy, JustTakenMessage);
        }

        return new RescheduleOutcome(appointment);

        static RescheduleOutcome Refuse(RescheduleError error, string message) => new(null, error, message);
    }

    /// <summary>
    /// The free slot start times of a doctor on a day. Past slots, booked slots and days too far ahead are left out.
    /// There are none for a doctor who is unknown, inactive or on leave.
    /// </summary>
    public async Task<List<DateTime>> GetFreeSlotsAsync(int doctorId, DateOnly day, CancellationToken ct)
    {
        if (day > LastBookableDay) return [];

        var doctor = await doctors.GetAsync(doctorId, ct);
        if (doctor is null || !doctor.IsActive) return [];
        if ((await doctors.GetLeaveDaysAsync(doctorId, day, day, ct)).Contains(day)) return [];

        var taken = await appointments.GetBookedTimesAsync(doctorId, day, ct);

        var now = Now;
        return ClinicSchedule.SlotsOf(day).Where(s => s > now && !taken.Contains(s)).ToList();
    }

    /// <summary>Removes every appointment for good, whatever its status.</summary>
    public Task<int> DeleteAllAsync(CancellationToken ct) => appointments.DeleteAllAsync(ct);

    /// <summary>Upcoming scheduled appointments of a doctor and/or a patient. Used by the other services before they delete a record.</summary>
    public Task<int> CountUpcomingAsync(int? doctorId, int? patientId, CancellationToken ct) =>
        appointments.CountScheduledAfterAsync(doctorId, patientId, Now, ct);

    /// <summary>Why nothing can be booked at this time, whoever it is for. Null when the time is acceptable.</summary>
    private string? SlotProblem(DateTime startsAt)
    {
        if (startsAt <= Now)
            return "The appointment must be in the future.";
        if (DateOnly.FromDateTime(startsAt) > LastBookableDay)
            return $"Appointments can be booked up to {ClinicSchedule.MaxDaysAhead} days ahead.";
        if (!ClinicSchedule.IsValidSlot(startsAt))
            return $"Appointments are every {ClinicSchedule.SlotMinutes} minutes, {ClinicSchedule.Opens:HH:mm} to {ClinicSchedule.Closes:HH:mm}, Monday to Friday.";
        return null;
    }

    private async Task<bool> IsOnLeaveAsync(int doctorId, DateTime startsAt, CancellationToken ct)
    {
        var day = DateOnly.FromDateTime(startsAt);
        return (await doctors.GetLeaveDaysAsync(doctorId, day, day, ct)).Contains(day);
    }

    private static void Cancel(Appointment appointment, CancelledBy cancelledBy, string? reason)
    {
        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledBy = cancelledBy;
        appointment.CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        appointment.Version++;
    }

    /// <summary>The status as it reads in a sentence, such as "This one is cancelled."</summary>
    private static string StatusText(AppointmentStatus status) =>
        status == AppointmentStatus.NoShow ? "a no-show" : status.ToString().ToLower();

    private static BookingOutcome Fail(BookingError error, string message) => new(null, error, message);
}
