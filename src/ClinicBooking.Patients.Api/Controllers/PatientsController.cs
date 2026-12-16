using ClinicBooking.Patients.Application;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBooking.Patients.Api.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController(PatientService patients) : ControllerBase
{
    /// <summary>One page of patients: search, gender, sortBy (Name, DateOfBirth), descending, page and pageSize.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<PatientResponse>>> GetAll([FromQuery] PatientListRequest request, CancellationToken ct) =>
        await patients.ListAsync(request, ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PatientResponse>> GetById(int id, CancellationToken ct)
    {
        var patient = await patients.GetAsync(id, ct);
        return patient is null ? NotFound() : patient;
    }

    [HttpPost]
    public async Task<ActionResult<PatientResponse>> Create(PatientRequest request, CancellationToken ct)
    {
        var outcome = await patients.CreateAsync(request, ct);
        return outcome.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = outcome.Value!.Id }, outcome.Value)
            : Failure(outcome.Error, outcome.Message);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<PatientResponse>> Update(int id, PatientRequest request, CancellationToken ct)
    {
        var outcome = await patients.UpdateAsync(id, request, ct);
        return outcome.Succeeded ? outcome.Value! : Failure(outcome.Error, outcome.Message);
    }

    /// <summary>Deletes every patient. Only where the AllowDeleteAll setting is on, because there is no sign-in yet.</summary>
    [HttpDelete("all")]
    public async Task<ActionResult<int>> DeleteAll([FromServices] IConfiguration configuration, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("AllowDeleteAll"))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not allowed",
                detail: "Deleting all data is switched off here.");

        return await patients.DeleteAllAsync(ct);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var outcome = await patients.DeleteAsync(id, ct);
        return outcome.Succeeded ? NoContent() : Failure(outcome.Error, outcome.Message);
    }

    private ObjectResult Failure(PatientError? error, string? message)
    {
        var (status, title) = error switch
        {
            PatientError.NotFound => (StatusCodes.Status404NotFound, "Not found"),
            PatientError.EmailInUse => (StatusCodes.Status409Conflict, "Email already in use"),
            PatientError.HasAppointments => (StatusCodes.Status409Conflict, "Patient has appointments"),
            PatientError.AppointmentsUnavailable => (StatusCodes.Status503ServiceUnavailable, "Service unavailable"),
            _ => (StatusCodes.Status409Conflict, "Could not be saved")
        };
        return Problem(statusCode: status, title: title, detail: message);
    }
}
