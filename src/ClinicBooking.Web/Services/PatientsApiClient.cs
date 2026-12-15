using System.Net.Http.Json;
using ClinicBooking.Web.Models;

namespace ClinicBooking.Web.Services;

public sealed class PatientsApiClient(HttpClient http) : ApiClientBase(http, "Patients API")
{
    public Task<ApiResult<List<PatientDto>>> GetAllAsync() =>
        SendAsync<List<PatientDto>>(() => Http.GetAsync("api/patients"));

    public Task<ApiResult<PatientDto>> CreateAsync(PatientForm form) =>
        SendAsync<PatientDto>(() => Http.PostAsJsonAsync("api/patients", form));

    public Task<ApiResult<PatientDto>> UpdateAsync(int id, PatientForm form) =>
        SendAsync<PatientDto>(() => Http.PutAsJsonAsync($"api/patients/{id}", form));

    public Task<ApiResult<object>> DeleteAsync(int id) =>
        SendAsync<object>(() => Http.DeleteAsync($"api/patients/{id}"));

    public Task<ApiResult<object>> DeleteAllAsync() =>
        SendAsync<object>(() => Http.DeleteAsync("api/patients/all"));
}
