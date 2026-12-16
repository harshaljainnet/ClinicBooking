using System.Net.Http.Json;
using ClinicBooking.Web.Models;

namespace ClinicBooking.Web.Services;

public sealed class DoctorsApiClient(HttpClient http) : ApiClientBase(http, "Doctors API")
{
    /// <summary>One page of doctors. <c>page</c> starts at 1; <c>sortBy</c> is Name, Specialty, Experience or Fee.</summary>
    public Task<ApiResult<PagedResult<DoctorDto>>> GetPageAsync(
        int page, int pageSize, string? search = null, string? specialty = null, bool? isActive = null,
        string? sortBy = null, bool descending = false, CancellationToken cancellationToken = default) =>
        SendAsync<PagedResult<DoctorDto>>(() => Http.GetAsync(
            "api/doctors" + QueryString.Build(
                ("page", page), ("pageSize", pageSize), ("search", search), ("specialty", specialty), ("isActive", isActive),
                ("sortBy", sortBy), ("descending", descending ? true : null)),
            cancellationToken));

    /// <summary>Every doctor, active or not, to fill drop-downs.</summary>
    public Task<ApiResult<List<DoctorLookupDto>>> GetLookupAsync() =>
        SendAsync<List<DoctorLookupDto>>(() => Http.GetAsync("api/doctors/lookup"));

    public Task<ApiResult<DoctorOptionsDto>> GetOptionsAsync() =>
        SendAsync<DoctorOptionsDto>(() => Http.GetAsync("api/doctors/options"));

    public Task<ApiResult<DoctorDto>> CreateAsync(DoctorForm form) =>
        SendAsync<DoctorDto>(() => Http.PostAsJsonAsync("api/doctors", form));

    public Task<ApiResult<DoctorDto>> UpdateAsync(int id, DoctorForm form) =>
        SendAsync<DoctorDto>(() => Http.PutAsJsonAsync($"api/doctors/{id}", form));

    public Task<ApiResult<object>> DeleteAsync(int id) =>
        SendAsync<object>(() => Http.DeleteAsync($"api/doctors/{id}"));

    public Task<ApiResult<DoctorDto>> GetAsync(int id) =>
        SendAsync<DoctorDto>(() => Http.GetAsync($"api/doctors/{id}"));

    /// <summary>The days from today on which the doctor is not available.</summary>
    public Task<ApiResult<List<DateOnly>>> GetLeaveDaysAsync(int id) =>
        SendAsync<List<DateOnly>>(() => Http.GetAsync($"api/doctors/{id}/leaves"));

    public Task<ApiResult<List<DateOnly>>> AddLeaveAsync(int id, DateOnly from, DateOnly to) =>
        SendAsync<List<DateOnly>>(() => Http.PostAsJsonAsync($"api/doctors/{id}/leaves", new { from, to }));

    public Task<ApiResult<object>> RemoveLeaveAsync(int id, DateOnly day) =>
        SendAsync<object>(() => Http.DeleteAsync($"api/doctors/{id}/leaves/{day:yyyy-MM-dd}"));

    public Task<ApiResult<object>> DeleteAllAsync() =>
        SendAsync<object>(() => Http.DeleteAsync("api/doctors/all"));
}
