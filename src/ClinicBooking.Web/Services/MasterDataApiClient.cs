using System.Net.Http.Json;
using ClinicBooking.Web.Models;

namespace ClinicBooking.Web.Services;

/// <summary>The specialty and qualification lists. <c>path</c> is "specialties" or "qualifications".</summary>
public sealed class MasterDataApiClient(HttpClient http) : ApiClientBase(http, "Doctors API")
{
    public Task<ApiResult<List<MasterItemDto>>> GetAllAsync(string path) =>
        SendAsync<List<MasterItemDto>>(() => Http.GetAsync($"api/{path}"));

    public Task<ApiResult<MasterItemDto>> CreateAsync(string path, MasterItemForm form) =>
        SendAsync<MasterItemDto>(() => Http.PostAsJsonAsync($"api/{path}", form));

    public Task<ApiResult<MasterItemDto>> UpdateAsync(string path, int id, MasterItemForm form) =>
        SendAsync<MasterItemDto>(() => Http.PutAsJsonAsync($"api/{path}/{id}", form));

    public Task<ApiResult<object>> DeleteAsync(string path, int id) =>
        SendAsync<object>(() => Http.DeleteAsync($"api/{path}/{id}"));
}
