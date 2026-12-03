namespace ClinicBooking.Web.Services;

/// <summary>Outcome of an API call. Failures carry a message that is safe to show to the user.</summary>
public record ApiResult(string? Error = null)
{
    public bool Succeeded => Error is null;
}

public record ApiResult<T>(T? Value, string? Error = null) : ApiResult(Error);
