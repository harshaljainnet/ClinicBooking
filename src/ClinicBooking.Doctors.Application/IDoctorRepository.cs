using ClinicBooking.Doctors.Domain;

namespace ClinicBooking.Doctors.Application;

public interface IDoctorRepository
{
    /// <summary>Read-only, ordered by last and first name.</summary>
    Task<List<Doctor>> ListAsync(DoctorFilter filter, CancellationToken ct);

    /// <summary>Read-only. Null when there is no such doctor.</summary>
    Task<Doctor?> GetAsync(int id, CancellationToken ct);

    /// <summary>Like <see cref="GetAsync"/>, but changes to the result are stored by <see cref="SaveChangesAsync"/>.</summary>
    Task<Doctor?> GetForUpdateAsync(int id, CancellationToken ct);

    Task<bool> EmailInUseAsync(string email, int? excludeId, CancellationToken ct);

    /// <exception cref="DuplicateEmailException">Another doctor has this email address.</exception>
    Task AddAsync(Doctor doctor, CancellationToken ct);

    /// <exception cref="DuplicateEmailException">Another doctor has this email address.</exception>
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>Deletes the doctor and their leave days.</summary>
    Task DeleteAsync(int id, CancellationToken ct);

    /// <summary>Deletes all doctors and leave days. Returns how many doctors were deleted.</summary>
    Task<int> DeleteAllAsync(CancellationToken ct);

    /// <summary>The leave days between two days, both included, in date order.</summary>
    Task<List<DateOnly>> GetLeaveDaysAsync(int doctorId, DateOnly from, DateOnly to, CancellationToken ct);

    /// <exception cref="LeaveChangedException">One of the days was added by someone else in the meantime.</exception>
    Task AddLeaveDaysAsync(int doctorId, IReadOnlyCollection<DateOnly> days, CancellationToken ct);

    /// <summary>False when the doctor had no leave on that day.</summary>
    Task<bool> RemoveLeaveDayAsync(int doctorId, DateOnly day, CancellationToken ct);
}

/// <summary>Thrown when the database refuses a second doctor with the same email address.</summary>
public class DuplicateEmailException(Exception? inner = null) : Exception("The email address is already in use.", inner);

/// <summary>Thrown when two requests add the same leave day at once.</summary>
public class LeaveChangedException(Exception? inner = null) : Exception("The leave days changed while saving.", inner);
