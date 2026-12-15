namespace ClinicBooking.Appointments.Application;

public record DoctorInfo(int Id, string FirstName, string LastName, bool IsActive)
{
    public string FullName => $"{FirstName} {LastName}";
}

public record PatientInfo(int Id, string FirstName, string LastName)
{
    public string FullName => $"{FirstName} {LastName}";
}

/// <summary>Thrown when another service cannot be reached. Mapped to a 503 response.</summary>
public class DependencyUnavailableException(string service, Exception? inner = null)
    : Exception($"The {service} is currently unavailable.", inner);

public interface IDoctorsClient
{
    /// <summary>Returns null when the doctor does not exist.</summary>
    Task<DoctorInfo?> GetAsync(int id, CancellationToken ct);

    /// <summary>The days between two days, both included, on which an existing doctor is not available.</summary>
    Task<List<DateOnly>> GetLeaveDaysAsync(int id, DateOnly from, DateOnly to, CancellationToken ct);
}

public interface IPatientsClient
{
    /// <summary>Returns null when the patient does not exist.</summary>
    Task<PatientInfo?> GetAsync(int id, CancellationToken ct);
}
