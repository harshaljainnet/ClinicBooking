using ClinicBooking.Patients.Domain;

namespace ClinicBooking.Patients.Application;

public interface IPatientRepository
{
    /// <summary>Read-only, ordered by last and first name.</summary>
    Task<List<Patient>> ListAsync(PatientFilter filter, CancellationToken ct);

    /// <summary>Read-only. Null when there is no such patient.</summary>
    Task<Patient?> GetAsync(int id, CancellationToken ct);

    /// <summary>Like <see cref="GetAsync"/>, but changes to the result are stored by <see cref="SaveChangesAsync"/>.</summary>
    Task<Patient?> GetForUpdateAsync(int id, CancellationToken ct);

    Task<bool> EmailInUseAsync(string email, int? excludeId, CancellationToken ct);

    /// <exception cref="DuplicateEmailException">Another patient has this email address.</exception>
    Task AddAsync(Patient patient, CancellationToken ct);

    /// <exception cref="DuplicateEmailException">Another patient has this email address.</exception>
    Task SaveChangesAsync(CancellationToken ct);

    Task DeleteAsync(int id, CancellationToken ct);

    /// <summary>Deletes all patients. Returns how many were deleted.</summary>
    Task<int> DeleteAllAsync(CancellationToken ct);
}

/// <summary>Thrown when the database refuses a second patient with the same email address.</summary>
public class DuplicateEmailException(Exception? inner = null) : Exception("The email address is already in use.", inner);
