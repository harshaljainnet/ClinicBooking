namespace ClinicBooking.Doctors.Api.Clients;

public interface IAppointmentsClient
{
    /// <summary>How many upcoming scheduled appointments the doctor has, or null when the Appointments service cannot be reached.</summary>
    Task<int?> CountUpcomingForDoctorAsync(int doctorId, CancellationToken ct);
}

public sealed class AppointmentsClient(HttpClient http) : IAppointmentsClient
{
    private sealed record CountResponse(int Count);

    public async Task<int?> CountUpcomingForDoctorAsync(int doctorId, CancellationToken ct)
    {
        try
        {
            var response = await http.GetFromJsonAsync<CountResponse>($"api/appointments/upcoming-count?doctorId={doctorId}", ct);
            return response?.Count;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException
                                   || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return null;
        }
    }
}
