using System.Net.Http.Json;
using ClinicBooking.Web.Models;

namespace ClinicBooking.Web.Services;

public sealed class AppointmentsApiClient(HttpClient http) : ApiClientBase(http, "Appointments API")
{
    /// <summary>One page of appointments. <c>page</c> starts at 1; <c>sortBy</c> is When, Doctor or Patient.</summary>
    public Task<ApiResult<PagedResult<AppointmentDto>>> GetPageAsync(
        int page, int pageSize, int? doctorId = null, int? patientId = null, AppointmentStatus? status = null,
        DateOnly? from = null, DateOnly? to = null, string? sortBy = null, bool descending = false,
        CancellationToken cancellationToken = default) =>
        SendAsync<PagedResult<AppointmentDto>>(() => Http.GetAsync(
            "api/appointments" + QueryString.Build(
                ("page", page), ("pageSize", pageSize), ("doctorId", doctorId), ("patientId", patientId), ("status", status),
                ("from", from), ("to", to), ("sortBy", sortBy), ("descending", descending ? true : null)),
            cancellationToken));

    /// <summary>The counts on the home page.</summary>
    public Task<ApiResult<AppointmentSummaryDto>> GetSummaryAsync() =>
        SendAsync<AppointmentSummaryDto>(() => Http.GetAsync("api/appointments/summary"));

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

    /// <summary>
    /// All the doctor's scheduled appointments from today on. A doctor can be booked 90 days ahead, so this is a
    /// few hundred rows at most; they are read a page at a time, and the first failure ends the read.
    /// </summary>
    public async Task<ApiResult<List<AppointmentDto>>> GetScheduledAsync(int doctorId)
    {
        const int pageSize = 100;
        var all = new List<AppointmentDto>();

        for (var page = 1; ; page++)
        {
            var result = await GetPageAsync(page, pageSize, doctorId: doctorId, status: AppointmentStatus.Scheduled,
                from: DateOnly.FromDateTime(DateTime.Today));
            if (!result.Succeeded)
                return new ApiResult<List<AppointmentDto>>(default, result.Error);

            var items = result.Value?.Items ?? [];
            all.AddRange(items);
            if (items.Count == 0 || all.Count >= result.Value!.Total)
                return new ApiResult<List<AppointmentDto>>(all);
        }
    }

    public Task<ApiResult<AppointmentDto>> RescheduleAsync(int id, DateTime startsAt) =>
        SendAsync<AppointmentDto>(() => Http.PostAsJsonAsync($"api/appointments/{id}/reschedule", new { startsAt }));

    public Task<ApiResult<CountResult>> CancelDoctorDaysAsync(int doctorId, IReadOnlyCollection<DateOnly> dates, string? reason) =>
        SendAsync<CountResult>(() => Http.PostAsJsonAsync("api/appointments/cancel-doctor-days", new { doctorId, dates, reason }));

    public Task<ApiResult<object>> DeleteAllAsync() =>
        SendAsync<object>(() => Http.DeleteAsync("api/appointments/all"));
}
