namespace ClinicBooking.Patients.Api.Clients;

public interface IAppointmentsClient
{
    /// <summary>How many upcoming scheduled appointments the patient has, or null when the Appointments service cannot be reached.</summary>
    Task<int?> CountUpcomingForPatientAsync(int patientId, CancellationToken ct);
}

public sealed class AppointmentsClient(HttpClient http) : IAppointmentsClient
{
    private sealed record CountResponse(int Count);

    public async Task<int?> CountUpcomingForPatientAsync(int patientId, CancellationToken ct)
    {
        try
        {
            var response = await http.GetFromJsonAsync<CountResponse>($"api/appointments/upcoming-count?patientId={patientId}", ct);
            return response?.Count;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException
                                   || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return null;
        }
    }
}
