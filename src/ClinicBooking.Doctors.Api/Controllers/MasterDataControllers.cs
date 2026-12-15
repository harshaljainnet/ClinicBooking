using ClinicBooking.Doctors.Application;
using ClinicBooking.Doctors.Domain;
using Microsoft.AspNetCore.Mvc;

namespace ClinicBooking.Doctors.Api.Controllers;

[ApiController]
public abstract class MasterDataController(MasterDataService service, MasterKind kind) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<MasterItemResponse>>> GetAll(CancellationToken ct) =>
        await service.ListAsync(kind, ct);

    [HttpPost]
    public async Task<ActionResult<MasterItemResponse>> Create(MasterItemRequest request, CancellationToken ct)
    {
        var outcome = await service.CreateAsync(kind, request, ct);
        return outcome.Succeeded
            ? Created($"{Request.Path.Value!.TrimEnd('/')}/{outcome.Value!.Id}", outcome.Value)
            : Failure(outcome);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<MasterItemResponse>> Update(int id, MasterItemRequest request, CancellationToken ct)
    {
        var outcome = await service.UpdateAsync(kind, id, request, ct);
        return outcome.Succeeded ? outcome.Value! : Failure(outcome);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var outcome = await service.DeleteAsync(kind, id, ct);
        return outcome.Succeeded ? NoContent() : Failure(outcome);
    }

    private ObjectResult Failure<T>(MasterOutcome<T> outcome)
    {
        var (status, title) = outcome.Error switch
        {
            MasterError.NotFound => (StatusCodes.Status404NotFound, "Not found"),
            MasterError.Invalid => (StatusCodes.Status422UnprocessableEntity, "Value not accepted"),
            MasterError.Duplicate => (StatusCodes.Status409Conflict, "Already exists"),
            _ => (StatusCodes.Status409Conflict, "In use by doctors")
        };
        return Problem(statusCode: status, title: title, detail: outcome.Message);
    }
}

[Route("api/specialties")]
public class SpecialtiesController(MasterDataService service) : MasterDataController(service, MasterKind.Specialty);

[Route("api/qualifications")]
public class QualificationsController(MasterDataService service) : MasterDataController(service, MasterKind.Qualification);
