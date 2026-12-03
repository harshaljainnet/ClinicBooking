using System.Net.Http.Json;
using ClinicBooking.Web.Models;

namespace ClinicBooking.Web.Services;

public sealed class DoctorsApiClient(HttpClient http) : ApiClientBase(http, "Doctors API")
{
    public Task<ApiResult<List<DoctorDto>>> GetAllAsync() =>
        SendAsync<List<DoctorDto>>(() => Http.GetAsync("api/doctors"));

    public Task<ApiResult<DoctorDto>> CreateAsync(DoctorForm form) =>
        SendAsync<DoctorDto>(() => Http.PostAsJsonAsync("api/doctors", form));

    public Task<ApiResult<DoctorDto>> UpdateAsync(int id, DoctorForm form) =>
        SendAsync<DoctorDto>(() => Http.PutAsJsonAsync($"api/doctors/{id}", form));

    public Task<ApiResult<object>> DeleteAsync(int id) =>
        SendAsync<object>(() => Http.DeleteAsync($"api/doctors/{id}"));
}
