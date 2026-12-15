using ClinicBooking.Appointments.Api.Controllers;
using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClinicBooking.Appointments.Tests;

/// <summary>The controller's side of marking an appointment as completed: the address and the status codes.</summary>
public sealed class CompleteEndpointTests : IDisposable
{
    private static readonly DateTime Now = BookingFixture.Now;

    private readonly BookingFixture _f = new();
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();

    public void Dispose()
    {
        _services.Dispose();
        _f.Dispose();
    }

    private AppointmentsController Controller() => new(_f.Service)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = _services } }
    };

    // Positive: the address the Web app posts to.
    [Fact]
    public void Completing_is_a_post_to_the_complete_address()
    {
        var method = typeof(AppointmentsController).GetMethod(nameof(AppointmentsController.Complete))!;

        var route = Assert.IsType<HttpPostAttribute>(Assert.Single(method.GetCustomAttributes(typeof(HttpPostAttribute), inherit: false)));
        Assert.Equal("{id:int}/complete", route.Template);
        Assert.Equal("api/appointments", typeof(AppointmentsController).GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>().Single().Template);
    }

    // Positive
    [Fact]
    public async Task A_started_appointment_is_completed_and_returned()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));

        var result = await Controller().Complete(appointment.Id, CancellationToken.None);

        Assert.Null(result.Result);
        Assert.Equal(appointment.Id, result.Value!.Id);
        Assert.Equal(AppointmentStatus.Completed, result.Value.Status);
    }

    // Negative: 404, with no body, as for the other appointment actions.
    [Fact]
    public async Task An_unknown_appointment_gives_not_found()
    {
        var result = await Controller().Complete(999, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // Negative: 409 with a message the Web app shows as it is.
    [Fact]
    public async Task An_appointment_that_has_not_started_gives_a_conflict_with_the_reason()
    {
        var appointment = await _f.AddAsync(1, 1, BookingFixture.Tomorrow9);

        var result = await Controller().Complete(appointment.Id, CancellationToken.None);

        AssertConflict(result, "This appointment has not started yet, so it cannot be marked as completed.");
    }

    // Negative
    [Theory]
    [InlineData(AppointmentStatus.Cancelled, "This one is cancelled.")]
    [InlineData(AppointmentStatus.Completed, "This one is completed.")]
    [InlineData(AppointmentStatus.NoShow, "This one is a no-show.")]
    public async Task An_appointment_that_is_not_scheduled_gives_a_conflict_with_the_reason(AppointmentStatus status, string ending)
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1), status);

        var result = await Controller().Complete(appointment.Id, CancellationToken.None);

        AssertConflict(result, $"Only scheduled appointments can be marked as completed. {ending}");
    }

    // Negative
    [Fact]
    public async Task A_change_made_in_the_meantime_gives_a_conflict()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        await _f.Db.Database.ExecuteSqlAsync($"UPDATE Appointments SET Status = 'NoShow', Version = Version + 1 WHERE Id = {appointment.Id}");

        var result = await Controller().Complete(appointment.Id, CancellationToken.None);

        AssertConflict(result, "Someone else just changed this appointment. Please reload and try again.");
    }

    // Edge case: asking twice gives a conflict the second time, not a second success.
    [Fact]
    public async Task Completing_twice_gives_a_conflict_the_second_time()
    {
        var appointment = await _f.AddAsync(1, 1, Now.AddHours(-1));
        var controller = Controller();

        var first = await controller.Complete(appointment.Id, CancellationToken.None);
        var second = await controller.Complete(appointment.Id, CancellationToken.None);

        Assert.Equal(AppointmentStatus.Completed, first.Value!.Status);
        AssertConflict(second, "Only scheduled appointments can be marked as completed. This one is completed.");
    }

    private static void AssertConflict(ActionResult<AppointmentResponse> result, string detail)
    {
        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(objectResult.Value);
        Assert.Equal(StatusCodes.Status409Conflict, objectResult.StatusCode);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
        Assert.Equal("Appointment could not be marked as completed", problem.Title);
        Assert.Equal(detail, problem.Detail);
    }
}
