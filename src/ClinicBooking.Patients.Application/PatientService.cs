using ClinicBooking.Patients.Domain;

namespace ClinicBooking.Patients.Application;

/// <summary>The rules for patients.</summary>
public class PatientService(IPatientRepository patients, IAppointmentsClient appointments)
{
    public async Task<PagedResult<PatientResponse>> ListAsync(PatientListRequest request, CancellationToken ct) =>
        (await patients.ListAsync(request, ct)).Select(PatientResponse.From);

    public async Task<PatientResponse?> GetAsync(int id, CancellationToken ct) =>
        await patients.GetAsync(id, ct) is { } patient ? PatientResponse.From(patient) : null;

    public async Task<PatientOutcome<PatientResponse>> CreateAsync(PatientRequest request, CancellationToken ct)
    {
        if (request.Email is not null && await patients.EmailInUseAsync(request.Email, excludeId: null, ct))
            return EmailInUse();

        var patient = new Patient { FirstName = "", LastName = "", Gender = "" };
        Apply(patient, request);
        try
        {
            await patients.AddAsync(patient, ct);
        }
        catch (DuplicateEmailException)
        {
            return EmailInUse();
        }

        return new(PatientResponse.From(patient));
    }

    public async Task<PatientOutcome<PatientResponse>> UpdateAsync(int id, PatientRequest request, CancellationToken ct)
    {
        var patient = await patients.GetForUpdateAsync(id, ct);
        if (patient is null) return NotFound<PatientResponse>();

        if (request.Email is not null && await patients.EmailInUseAsync(request.Email, excludeId: id, ct))
            return EmailInUse();

        Apply(patient, request);
        try
        {
            await patients.SaveChangesAsync(ct);
        }
        catch (DuplicateEmailException)
        {
            return EmailInUse();
        }

        return new(PatientResponse.From(patient));
    }

    public async Task<PatientOutcome<bool>> DeleteAsync(int id, CancellationToken ct)
    {
        if (await patients.GetAsync(id, ct) is null) return NotFound<bool>();

        // Appointments live in another service. Refuse to delete when we cannot be sure it is safe.
        var upcoming = await appointments.CountUpcomingForPatientAsync(id, ct);
        if (upcoming is null)
            return new(false, PatientError.AppointmentsUnavailable,
                "The Appointments service is unavailable, so we cannot check this patient's appointments. Please try again in a moment.");
        if (upcoming > 0)
            return new(false, PatientError.HasAppointments,
                $"This patient has {upcoming} upcoming appointment(s). Cancel them first.");

        await patients.DeleteAsync(id, ct);
        return new(true);
    }

    /// <summary>Removes every patient. Appointments are not checked: the caller deletes those first, as part of clearing all data.</summary>
    public Task<int> DeleteAllAsync(CancellationToken ct) => patients.DeleteAllAsync(ct);

    private static PatientOutcome<T> NotFound<T>() => new(default, PatientError.NotFound, "The selected patient does not exist.");

    private static PatientOutcome<PatientResponse> EmailInUse() =>
        new(null, PatientError.EmailInUse, "Another patient already uses this email address.");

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
}
