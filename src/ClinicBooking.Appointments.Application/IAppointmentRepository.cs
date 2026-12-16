using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Application;

/// <summary>Stored appointments. "Busy" and "booked" never include cancelled appointments.</summary>
public interface IAppointmentRepository
{
    /// <summary>
    /// Read-only. One page of the appointments that match, in the order asked for. Equal values are ordered by id,
    /// so a row never shows on two pages. A page past the end has no rows, but the right total.
    /// </summary>
    Task<PagedResult<Appointment>> ListAsync(AppointmentListRequest request, CancellationToken ct);

    /// <summary>Read-only. Null when there is no such appointment.</summary>
    Task<Appointment?> GetAsync(int id, CancellationToken ct);

    /// <summary>Like <see cref="GetAsync"/>, but changes to the result are stored by <see cref="SaveChangesAsync"/>.</summary>
    Task<Appointment?> GetForUpdateAsync(int id, CancellationToken ct);

    Task<bool> IsDoctorBusyAsync(int doctorId, DateTime startsAt, CancellationToken ct);

    Task<bool> IsPatientBusyAsync(int patientId, DateTime startsAt, CancellationToken ct);

    Task<List<DateTime>> GetBookedTimesAsync(int doctorId, DateOnly day, CancellationToken ct);

    /// <summary>Scheduled appointments of a doctor and/or a patient that start after the given time. Without either, of everyone.</summary>
    /// <summary>Scheduled appointments that start at or after the given moment.</summary>
    Task<int> CountScheduledFromAsync(DateTime from, CancellationToken ct);
    Task<int> CountScheduledAfterAsync(int? doctorId, int? patientId, DateTime after, CancellationToken ct);

    /// <summary>Scheduled appointments that start on the given day, whether or not the time has passed.</summary>
    Task<int> CountScheduledOnAsync(DateOnly day, CancellationToken ct);

    /// <summary>Scheduled appointments of a doctor on the given days that start after the given time, for changing.</summary>
    Task<List<Appointment>> GetScheduledForUpdateAsync(int doctorId, IReadOnlyCollection<DateOnly> days, DateTime after, CancellationToken ct);

    /// <summary>Returns how many were deleted.</summary>
    Task<int> DeleteAllAsync(CancellationToken ct);

    /// <summary>Stores a new appointment.</summary>
    /// <exception cref="SlotTakenException">The doctor or the patient already has an appointment at that time.</exception>
    Task AddAsync(Appointment appointment, CancellationToken ct);

    /// <exception cref="SlotTakenException">The doctor or the patient already has an appointment at the new time.</exception>
    /// <exception cref="ConcurrentChangeException">An appointment was changed by someone else since it was read.</exception>
    Task SaveChangesAsync(CancellationToken ct);
}

/// <summary>Thrown when two changes to one appointment arrive together.</summary>
public class ConcurrentChangeException(Exception? inner = null)
    : Exception("The appointment was changed by someone else.", inner);

public enum SlotClash { Doctor, Patient }

/// <summary>Thrown when the database refuses a second appointment in the same slot.</summary>
public class SlotTakenException(SlotClash clash, Exception? inner = null)
    : Exception($"The {clash.ToString().ToLower()} already has an appointment at that time.", inner)
{
    public SlotClash Clash { get; } = clash;
}
