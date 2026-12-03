namespace ClinicBooking.Appointments.Api.Clients;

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
}

public interface IPatientsClient
{
    /// <summary>Returns null when the patient does not exist.</summary>
    Task<PatientInfo?> GetAsync(int id, CancellationToken ct);
}

public sealed class DoctorsClient(HttpClient http) : IDoctorsClient
{
    public Task<DoctorInfo?> GetAsync(int id, CancellationToken ct) =>
        RemoteLookup.GetAsync<DoctorInfo>(http, $"api/doctors/{id}", "Doctors service", ct);
}

public sealed class PatientsClient(HttpClient http) : IPatientsClient
{
    public Task<PatientInfo?> GetAsync(int id, CancellationToken ct) =>
        RemoteLookup.GetAsync<PatientInfo>(http, $"api/patients/{id}", "Patients service", ct);
}

internal static class RemoteLookup
{
    public static async Task<T?> GetAsync<T>(HttpClient http, string url, string service, CancellationToken ct) where T : class
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return null;
            if (!response.IsSuccessStatusCode)
                throw new DependencyUnavailableException(service);

            return await response.Content.ReadFromJsonAsync<T>(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException
                                   || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new DependencyUnavailableException(service, ex);
        }
    }
}
