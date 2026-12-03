using System.Net.Http.Json;
using ClinicBooking.Web.Models;

namespace ClinicBooking.Web.Services;

public sealed class AppointmentsApiClient(HttpClient http) : ApiClientBase(http, "Appointments API")
{
    public Task<ApiResult<List<AppointmentDto>>> GetAllAsync() =>
        SendAsync<List<AppointmentDto>>(() => Http.GetAsync("api/appointments"));

    public Task<ApiResult<List<DateTime>>> GetFreeSlotsAsync(int doctorId, DateOnly date) =>
        SendAsync<List<DateTime>>(() => Http.GetAsync($"api/appointments/availability?doctorId={doctorId}&date={date:yyyy-MM-dd}"));

    public Task<ApiResult<AppointmentDto>> BookAsync(BookAppointmentRequest request) =>
        SendAsync<AppointmentDto>(() => Http.PostAsJsonAsync("api/appointments", request));

    public Task<ApiResult<AppointmentDto>> CancelAsync(int id) =>
        SendAsync<AppointmentDto>(() => Http.PostAsync($"api/appointments/{id}/cancel", content: null));
}
