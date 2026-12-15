using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClinicBooking.Appointments.Application;

namespace ClinicBooking.Appointments.Infrastructure;

public sealed class DoctorsClient(HttpClient http) : IDoctorsClient
{
    public Task<DoctorInfo?> GetAsync(int id, CancellationToken ct) =>
        RemoteLookup.GetAsync<DoctorInfo>(http, $"api/doctors/{id}", "Doctors service", ct);

    // Not knowing the leave days must never count as "no leave", so a missing answer is an error.
    public async Task<List<DateOnly>> GetLeaveDaysAsync(int id, DateOnly from, DateOnly to, CancellationToken ct) =>
        await RemoteLookup.GetAsync<List<DateOnly>>(http, $"api/doctors/{id}/leaves?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}", "Doctors service", ct)
        ?? throw new DependencyUnavailableException("Doctors service");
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
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;
            if (!response.IsSuccessStatusCode)
                throw new DependencyUnavailableException(service);

            return await response.Content.ReadFromJsonAsync<T>(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                   || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new DependencyUnavailableException(service, ex);
        }
    }
}
