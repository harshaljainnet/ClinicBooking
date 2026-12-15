using System.Net.Http.Json;
using ClinicBooking.Web.Models;

namespace ClinicBooking.Web.Services;

public sealed class DoctorsApiClient(HttpClient http) : ApiClientBase(http, "Doctors API")
{
    public Task<ApiResult<List<DoctorDto>>> GetAllAsync() =>
        SendAsync<List<DoctorDto>>(() => Http.GetAsync("api/doctors"));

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
