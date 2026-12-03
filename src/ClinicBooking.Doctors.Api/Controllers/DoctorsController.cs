using ClinicBooking.Doctors.Api.Clients;
using ClinicBooking.Doctors.Api.Contracts;
using ClinicBooking.Doctors.Domain;
using ClinicBooking.Doctors.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Api.Controllers;

[ApiController]
[Route("api/doctors")]
public class DoctorsController(DoctorsDbContext db, IAppointmentsClient appointments) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DoctorResponse>>> GetAll(
        [FromQuery] string? search, [FromQuery] string? specialty, [FromQuery] bool? isActive, CancellationToken ct)
    {
        var query = db.Doctors.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(d => (d.FirstName + " " + d.LastName).Contains(search));
        if (!string.IsNullOrWhiteSpace(specialty))
            query = query.Where(d => d.Specialty == specialty);
        if (isActive is not null)
            query = query.Where(d => d.IsActive == isActive);

        var doctors = await query.OrderBy(d => d.LastName).ThenBy(d => d.FirstName).ToListAsync(ct);
        return doctors.Select(ToResponse).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DoctorResponse>> GetById(int id, CancellationToken ct)
    {
        var doctor = await db.Doctors.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, ct);
        return doctor is null ? NotFound() : ToResponse(doctor);
    }

    [HttpPost]
    public async Task<ActionResult<DoctorResponse>> Create(DoctorRequest request, CancellationToken ct)
    {
        if (await EmailInUse(request.Email, excludeId: null, ct))
            return EmailConflict();

        var doctor = new Doctor { FirstName = "", LastName = "", Specialty = "", Qualification = "", Email = "" };
        Apply(doctor, request);
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = doctor.Id }, ToResponse(doctor));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<DoctorResponse>> Update(int id, DoctorRequest request, CancellationToken ct)
    {
        var doctor = await db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (doctor is null) return NotFound();

        if (await EmailInUse(request.Email, excludeId: id, ct))
            return EmailConflict();

        Apply(doctor, request);
        await db.SaveChangesAsync(ct);
        return ToResponse(doctor);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (!await db.Doctors.AnyAsync(d => d.Id == id, ct))
            return NotFound();

        // Appointments live in another service. Refuse to delete when we cannot be sure it is safe.
        var upcoming = await appointments.CountUpcomingForDoctorAsync(id, ct);
        if (upcoming is null)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Service unavailable",
                detail: "The Appointments service is unavailable, so we cannot check this doctor's appointments. Please try again in a moment.");
        if (upcoming > 0)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Doctor has appointments",
                detail: $"This doctor has {upcoming} upcoming appointment(s). Cancel them first, or mark the doctor as inactive instead.");

        await db.Doctors.Where(d => d.Id == id).ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private Task<bool> EmailInUse(string email, int? excludeId, CancellationToken ct) =>
        db.Doctors.AnyAsync(d => d.Email == email && d.Id != excludeId, ct);

    private ActionResult EmailConflict() =>
        Conflict(new ProblemDetails { Title = "Email already in use", Detail = "Another doctor already uses this email address." });

    private static void Apply(Doctor doctor, DoctorRequest r)
    {
        doctor.FirstName = r.FirstName.Trim();
        doctor.LastName = r.LastName.Trim();
        doctor.Specialty = r.Specialty.Trim();
        doctor.Qualification = r.Qualification.Trim();
        doctor.Email = r.Email.Trim();
        doctor.Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();
        doctor.YearsOfExperience = r.YearsOfExperience;
        doctor.ConsultationFee = r.ConsultationFee;
        doctor.IsActive = r.IsActive;
    }

    private static DoctorResponse ToResponse(Doctor d) =>
        new(d.Id, d.FirstName, d.LastName, d.Specialty, d.Qualification, d.Email, d.Phone, d.YearsOfExperience, d.ConsultationFee, d.IsActive);
}
