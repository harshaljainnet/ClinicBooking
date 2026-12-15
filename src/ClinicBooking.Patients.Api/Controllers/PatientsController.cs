using ClinicBooking.Patients.Api.Clients;
using ClinicBooking.Patients.Api.Contracts;
using ClinicBooking.Patients.Domain;
using ClinicBooking.Patients.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Patients.Api.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController(PatientsDbContext db, IAppointmentsClient appointments) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<PatientResponse>>> GetAll([FromQuery] string? search, CancellationToken ct)
    {
        var query = db.Patients.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => (p.FirstName + " " + p.LastName).Contains(search) || (p.Email != null && p.Email.Contains(search)));

        var patients = await query.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ToListAsync(ct);
        return patients.Select(ToResponse).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PatientResponse>> GetById(int id, CancellationToken ct)
    {
        var patient = await db.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        return patient is null ? NotFound() : ToResponse(patient);
    }

    [HttpPost]
    public async Task<ActionResult<PatientResponse>> Create(PatientRequest request, CancellationToken ct)
    {
        if (request.Email is not null && await EmailInUse(request.Email, excludeId: null, ct))
            return EmailConflict();

        var patient = new Patient { FirstName = "", LastName = "", Gender = "" };
        Apply(patient, request);
        db.Patients.Add(patient);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = patient.Id }, ToResponse(patient));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<PatientResponse>> Update(int id, PatientRequest request, CancellationToken ct)
    {
        var patient = await db.Patients.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (patient is null) return NotFound();

        if (request.Email is not null && await EmailInUse(request.Email, excludeId: id, ct))
            return EmailConflict();

        Apply(patient, request);
        await db.SaveChangesAsync(ct);
        return ToResponse(patient);
    }

    /// <summary>Deletes every patient. Only where the AllowDeleteAll setting is on, because there is no sign-in yet.</summary>
    [HttpDelete("all")]
    public async Task<ActionResult<int>> DeleteAll([FromServices] IConfiguration configuration, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("AllowDeleteAll"))
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not allowed",
                detail: "Deleting all data is switched off here.");

        return await db.Patients.ExecuteDeleteAsync(ct);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (!await db.Patients.AnyAsync(p => p.Id == id, ct))
            return NotFound();

        // Appointments live in another service. Refuse to delete when we cannot be sure it is safe.
        var upcoming = await appointments.CountUpcomingForPatientAsync(id, ct);
        if (upcoming is null)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Service unavailable",
                detail: "The Appointments service is unavailable, so we cannot check this patient's appointments. Please try again in a moment.");
        if (upcoming > 0)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Patient has appointments",
                detail: $"This patient has {upcoming} upcoming appointment(s). Cancel them first.");

        await db.Patients.Where(p => p.Id == id).ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private Task<bool> EmailInUse(string email, int? excludeId, CancellationToken ct) =>
        db.Patients.AnyAsync(p => p.Email == email && p.Id != excludeId, ct);

    private ActionResult EmailConflict() =>
        Conflict(new ProblemDetails { Title = "Email already in use", Detail = "Another patient already uses this email address." });

    private static void Apply(Patient patient, PatientRequest r)
    {
        patient.FirstName = r.FirstName.Trim();
        patient.LastName = r.LastName.Trim();
        patient.Email = r.Email;
        patient.Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();
        patient.DateOfBirth = r.DateOfBirth;
        patient.Gender = r.Gender;
        patient.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
    }

    private static PatientResponse ToResponse(Patient p) =>
        new(p.Id, p.FirstName, p.LastName, p.Email, p.Phone, p.DateOfBirth, p.Gender, p.Notes);
}
