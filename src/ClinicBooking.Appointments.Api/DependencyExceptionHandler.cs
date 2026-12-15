using ClinicBooking.Appointments.Application;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBooking.Appointments.Api;

/// <summary>Turns "another service is down" into a clear 503 instead of a 500.</summary>
public sealed class DependencyExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not DependencyUnavailableException)
            return false;

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Service unavailable",
            Detail = exception.Message + " Please try again in a moment."
        }, ct);
        return true;
    }
}
