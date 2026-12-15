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

    public Task<ApiResult<AppointmentDto>> CancelAsync(int id, CancelledBy cancelledBy, string? reason) =>
        SendAsync<AppointmentDto>(() => Http.PostAsJsonAsync($"api/appointments/{id}/cancel", new { cancelledBy, reason }));

    public Task<ApiResult<AppointmentDto>> CompleteAsync(int id) =>
        SendAsync<AppointmentDto>(() => Http.PostAsync($"api/appointments/{id}/complete", content: null));

    public Task<ApiResult<AppointmentDto>> MarkNoShowAsync(int id) =>
        SendAsync<AppointmentDto>(() => Http.PostAsync($"api/appointments/{id}/no-show", content: null));

    public Task<ApiResult<List<AppointmentDto>>> GetScheduledAsync(int doctorId) =>
        SendAsync<List<AppointmentDto>>(() => Http.GetAsync($"api/appointments?doctorId={doctorId}&status={AppointmentStatus.Scheduled}"));

    public Task<ApiResult<AppointmentDto>> RescheduleAsync(int id, DateTime startsAt) =>
        SendAsync<AppointmentDto>(() => Http.PostAsJsonAsync($"api/appointments/{id}/reschedule", new { startsAt }));

    public Task<ApiResult<CountResult>> CancelDoctorDaysAsync(int doctorId, IReadOnlyCollection<DateOnly> dates, string? reason) =>
        SendAsync<CountResult>(() => Http.PostAsJsonAsync("api/appointments/cancel-doctor-days", new { doctorId, dates, reason }));

    public Task<ApiResult<object>> DeleteAllAsync() =>
        SendAsync<object>(() => Http.DeleteAsync("api/appointments/all"));
}
