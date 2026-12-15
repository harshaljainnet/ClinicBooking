using System.Net.Http.Json;
using System.Text.Json;
using ClinicBooking.Patients.Application;

namespace ClinicBooking.Patients.Infrastructure;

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
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                   || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return null;
        }
    }
}
