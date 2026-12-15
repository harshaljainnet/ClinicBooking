using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Application;

/// <summary>Stored appointments. "Busy" and "booked" never include cancelled appointments.</summary>
public interface IAppointmentRepository
{
    /// <summary>Read-only, ordered by start time.</summary>
    Task<List<Appointment>> ListAsync(AppointmentFilter filter, CancellationToken ct);

    /// <summary>Read-only. Null when there is no such appointment.</summary>
    Task<Appointment?> GetAsync(int id, CancellationToken ct);

    /// <summary>Like <see cref="GetAsync"/>, but changes to the result are stored by <see cref="SaveChangesAsync"/>.</summary>
    Task<Appointment?> GetForUpdateAsync(int id, CancellationToken ct);

    Task<bool> IsDoctorBusyAsync(int doctorId, DateTime startsAt, CancellationToken ct);

    Task<bool> IsPatientBusyAsync(int patientId, DateTime startsAt, CancellationToken ct);

    Task<List<DateTime>> GetBookedTimesAsync(int doctorId, DateOnly day, CancellationToken ct);

    /// <summary>Scheduled appointments of a doctor and/or a patient that start after the given time.</summary>
    Task<int> CountScheduledAfterAsync(int? doctorId, int? patientId, DateTime after, CancellationToken ct);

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
