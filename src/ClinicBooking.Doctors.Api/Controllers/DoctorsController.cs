using ClinicBooking.Doctors.Application;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBooking.Doctors.Api.Controllers;

[ApiController]
[Route("api/doctors")]
public class DoctorsController(DoctorService doctors) : ControllerBase
{
    /// <summary>One page of doctors: filters, sortBy (Name, Specialty, Experience, Fee), descending, page and pageSize.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<DoctorResponse>>> GetAll([FromQuery] DoctorListRequest request, CancellationToken ct) =>
        await doctors.ListAsync(request, ct);

    /// <summary>Every doctor, active or not, with just enough to fill a drop-down.</summary>
    [HttpGet("lookup")]
    public async Task<ActionResult<List<DoctorLookupResponse>>> GetLookup(CancellationToken ct) => await doctors.LookupAsync(ct);

    /// <summary>The turned-on specialties and qualifications a doctor can be given.</summary>
    [HttpGet("options")]
    public async Task<ActionResult<DoctorOptionsResponse>> GetOptions(CancellationToken ct) => await doctors.GetOptionsAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DoctorResponse>> GetById(int id, CancellationToken ct)
    {
        var doctor = await doctors.GetAsync(id, ct);
        return doctor is null ? NotFound() : doctor;
    }

    [HttpPost]
    public async Task<ActionResult<DoctorResponse>> Create(DoctorRequest request, CancellationToken ct)
    {
        var outcome = await doctors.CreateAsync(request, ct);
        return outcome.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = outcome.Value!.Id }, outcome.Value)
            : Failure(outcome.Error, outcome.Message);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<DoctorResponse>> Update(int id, DoctorRequest request, CancellationToken ct)
    {
        var outcome = await doctors.UpdateAsync(id, request, ct);
        return outcome.Succeeded ? outcome.Value! : Failure(outcome.Error, outcome.Message);
    }

    /// <summary>Deletes every doctor and leave day. Only where the AllowDeleteAll setting is on, because there is no sign-in yet.</summary>
    [HttpDelete("all")]
    public async Task<ActionResult<int>> DeleteAll([FromServices] IConfiguration configuration, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("AllowDeleteAll"))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not allowed",
                detail: "Deleting all data is switched off here.");

        return await doctors.DeleteAllAsync(ct);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var outcome = await doctors.DeleteAsync(id, ct);
        return outcome.Succeeded ? NoContent() : Failure(outcome.Error, outcome.Message);
    }

    /// <summary>Days on which the doctor is not available, from today unless other days are asked for.</summary>
    [HttpGet("{id:int}/leaves")]
    public async Task<ActionResult<List<DateOnly>>> GetLeaveDays(
        int id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var outcome = await doctors.GetLeaveDaysAsync(id, from, to, ct);
        return outcome.Succeeded ? outcome.Value! : Failure(outcome.Error, outcome.Message);
    }

    [HttpPost("{id:int}/leaves")]
    public async Task<ActionResult<List<DateOnly>>> AddLeave(int id, AddLeaveRequest request, CancellationToken ct)
    {
        var outcome = await doctors.AddLeaveAsync(id, request.From, request.To, ct);
        return outcome.Succeeded ? outcome.Value! : Failure(outcome.Error, outcome.Message);
    }

    [HttpDelete("{id:int}/leaves/{day}")]
    public async Task<IActionResult> RemoveLeave(int id, DateOnly day, CancellationToken ct)
    {
        var outcome = await doctors.RemoveLeaveAsync(id, day, ct);
        return outcome.Succeeded ? NoContent() : Failure(outcome.Error, outcome.Message);
    }

    private ObjectResult Failure(DoctorError? error, string? message)
    {
        var (status, title) = error switch
        {
            DoctorError.NotFound => (StatusCodes.Status404NotFound, "Not found"),
            DoctorError.EmailInUse => (StatusCodes.Status409Conflict, "Email already in use"),
            DoctorError.HasAppointments => (StatusCodes.Status409Conflict, "Doctor has appointments"),
            DoctorError.AppointmentsUnavailable => (StatusCodes.Status503ServiceUnavailable, "Service unavailable"),
            DoctorError.InvalidDates => (StatusCodes.Status422UnprocessableEntity, "Dates not accepted"),
            DoctorError.InvalidOption => (StatusCodes.Status422UnprocessableEntity, "Value not accepted"),
            _ => (StatusCodes.Status409Conflict, "Could not be saved")
        };
        return Problem(statusCode: status, title: title, detail: message);
    }
}
