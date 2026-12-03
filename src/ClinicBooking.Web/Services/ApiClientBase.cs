using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ClinicBooking.Web.Services;

public abstract class ApiClientBase(HttpClient http, string serviceName)
{
    protected HttpClient Http { get; } = http;

    public async Task<bool> IsOnlineAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await Http.GetAsync("health", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>Runs an API call and turns every failure into an <see cref="ApiResult{T}"/>, so pages never crash.</summary>
    protected async Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> call)
    {
        try
        {
            using var response = await call();
            if (!response.IsSuccessStatusCode)
                return new ApiResult<T>(default, await ReadErrorAsync(response));

            var value = response.StatusCode == HttpStatusCode.NoContent
                ? default
                : await response.Content.ReadFromJsonAsync<T>();
            return new ApiResult<T>(value);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return new ApiResult<T>(default, $"The {serviceName} is not reachable. Please try again.");
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = json.RootElement;

            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                var messages = errors.EnumerateObject()
                    .SelectMany(p => p.Value.EnumerateArray().Select(m => m.GetString()))
                    .Where(m => !string.IsNullOrEmpty(m));
                return string.Join(" ", messages);
            }

            if (root.TryGetProperty("detail", out var detail) && detail.GetString() is { Length: > 0 } text)
                return text;
        }
        catch (JsonException)
        {
            // Not a problem-details body; fall through to the generic message.
        }

        return response.StatusCode == HttpStatusCode.NotFound
            ? "That record no longer exists."
            : "Something went wrong. Please try again.";
    }
}
