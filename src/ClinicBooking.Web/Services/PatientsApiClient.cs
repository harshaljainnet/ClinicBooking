using System.Net.Http.Json;
using ClinicBooking.Web.Models;

namespace ClinicBooking.Web.Services;

public sealed class PatientsApiClient(HttpClient http) : ApiClientBase(http, "Patients API")
{
    /// <summary>One page of patients. <c>page</c> starts at 1; <c>sortBy</c> is Name or DateOfBirth.</summary>
    public Task<ApiResult<PagedResult<PatientDto>>> GetPageAsync(
        int page, int pageSize, string? search = null, string? gender = null,
        string? sortBy = null, bool descending = false, CancellationToken cancellationToken = default) =>
        SendAsync<PagedResult<PatientDto>>(() => Http.GetAsync(
            "api/patients" + QueryString.Build(
                ("page", page), ("pageSize", pageSize), ("search", search), ("gender", gender),
                ("sortBy", sortBy), ("descending", descending ? true : null)),
            cancellationToken));

    public Task<ApiResult<PatientDto>> CreateAsync(PatientForm form) =>
        SendAsync<PatientDto>(() => Http.PostAsJsonAsync("api/patients", form));

    public Task<ApiResult<PatientDto>> UpdateAsync(int id, PatientForm form) =>
        SendAsync<PatientDto>(() => Http.PutAsJsonAsync($"api/patients/{id}", form));

    public Task<ApiResult<object>> DeleteAsync(int id) =>
        SendAsync<object>(() => Http.DeleteAsync($"api/patients/{id}"));

    public Task<ApiResult<object>> DeleteAllAsync() =>
        SendAsync<object>(() => Http.DeleteAsync("api/patients/all"));
}
