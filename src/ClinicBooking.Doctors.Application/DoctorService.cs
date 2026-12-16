using ClinicBooking.Doctors.Domain;

namespace ClinicBooking.Doctors.Application;

/// <summary>The rules for doctors and their leave days.</summary>
public class DoctorService(IDoctorRepository doctors, IMasterDataRepository masterData, IAppointmentsClient appointments, TimeProvider clock)
{
    /// <summary>Leave can be entered as far ahead as appointments can be booked.</summary>
    public const int MaxLeaveDaysAhead = 90;

    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    public async Task<PagedResult<DoctorResponse>> ListAsync(DoctorListRequest request, CancellationToken ct) =>
        (await doctors.ListAsync(request, ct)).Select(DoctorResponse.From);

    public Task<List<DoctorLookupResponse>> LookupAsync(CancellationToken ct) => doctors.LookupAsync(ct);

    public async Task<DoctorResponse?> GetAsync(int id, CancellationToken ct) =>
        await doctors.GetAsync(id, ct) is { } doctor ? DoctorResponse.From(doctor) : null;

    /// <summary>The turned-on specialties and qualifications.</summary>
    public async Task<DoctorOptionsResponse> GetOptionsAsync(CancellationToken ct) =>
        new(await masterData.ActiveNamesAsync(MasterKind.Specialty, ct), await masterData.ActiveNamesAsync(MasterKind.Qualification, ct));

    public async Task<DoctorOutcome<DoctorResponse>> CreateAsync(DoctorRequest request, CancellationToken ct)
    {
        if (await OptionProblemAsync(request, current: null, ct) is { } problem)
            return InvalidOption(problem);

        if (request.Email is not null && await doctors.EmailInUseAsync(request.Email, excludeId: null, ct))
            return EmailInUse();

        var doctor = new Doctor { FirstName = "", LastName = "", Specialty = "", Qualification = "" };
        Apply(doctor, request);
        try
        {
            await doctors.AddAsync(doctor, ct);
        }
        catch (DuplicateEmailException)
        {
            return EmailInUse();
        }

        return new(DoctorResponse.From(doctor));
    }

    public async Task<DoctorOutcome<DoctorResponse>> UpdateAsync(int id, DoctorRequest request, CancellationToken ct)
    {
        var doctor = await doctors.GetForUpdateAsync(id, ct);
        if (doctor is null) return NotFound<DoctorResponse>();

        if (await OptionProblemAsync(request, doctor, ct) is { } problem)
            return InvalidOption(problem);

        if (request.Email is not null && await doctors.EmailInUseAsync(request.Email, excludeId: id, ct))
            return EmailInUse();

        Apply(doctor, request);
        try
        {
            await doctors.SaveChangesAsync(ct);
        }
        catch (DuplicateEmailException)
        {
            return EmailInUse();
        }

        return new(DoctorResponse.From(doctor));
    }

    public async Task<DoctorOutcome<bool>> DeleteAsync(int id, CancellationToken ct)
    {
        if (await doctors.GetAsync(id, ct) is null) return NotFound<bool>();

        // Appointments live in another service. Refuse to delete when we cannot be sure it is safe.
        var upcoming = await appointments.CountUpcomingForDoctorAsync(id, ct);
        if (upcoming is null)
            return new(false, DoctorError.AppointmentsUnavailable,
                "The Appointments service is unavailable, so we cannot check this doctor's appointments. Please try again in a moment.");
        if (upcoming > 0)
            return new(false, DoctorError.HasAppointments,
                $"This doctor has {upcoming} upcoming appointment(s). Cancel them first, or mark the doctor as inactive instead.");

        await doctors.DeleteAsync(id, ct);
        return new(true);
    }

    /// <summary>
    /// Removes every doctor and their leave days. Appointments are not checked:
    /// the caller deletes those first, as part of clearing all data.
    /// </summary>
    public Task<int> DeleteAllAsync(CancellationToken ct) => doctors.DeleteAllAsync(ct);

    /// <summary>Leave days from today onwards, unless other days are asked for.</summary>
    public async Task<DoctorOutcome<List<DateOnly>>> GetLeaveDaysAsync(int doctorId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (await doctors.GetAsync(doctorId, ct) is null) return NotFound<List<DateOnly>>();

        return new(await doctors.GetLeaveDaysAsync(doctorId, from ?? Today, to ?? DateOnly.MaxValue, ct));
    }

    /// <summary>
    /// Marks the doctor as not available. Appointments already booked on those days are not touched:
    /// staff reschedule or cancel them afterwards. Days that are already leave days stay as they are.
    /// </summary>
    public async Task<DoctorOutcome<List<DateOnly>>> AddLeaveAsync(int doctorId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (await doctors.GetAsync(doctorId, ct) is null) return NotFound<List<DateOnly>>();

        if (from < Today)
            return InvalidDates("Leave cannot start in the past.");
        if (to < from)
            return InvalidDates("The last day cannot be before the first day.");
        if (to > Today.AddDays(MaxLeaveDaysAhead))
            return InvalidDates($"Leave can be entered up to {MaxLeaveDaysAhead} days ahead.");

        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).ToList();
        var existing = await doctors.GetLeaveDaysAsync(doctorId, from, to, ct);
        try
        {
            await doctors.AddLeaveDaysAsync(doctorId, days.Except(existing).ToList(), ct);
        }
        catch (LeaveChangedException)
        {
            return new(null, DoctorError.Conflict, "The leave days were just changed by someone else. Please try again.");
        }

        return new(days);
    }

    public async Task<DoctorOutcome<bool>> RemoveLeaveAsync(int doctorId, DateOnly day, CancellationToken ct)
    {
        if (day < Today)
            return new(false, DoctorError.InvalidDates, "Past leave days cannot be removed.");

        return await doctors.RemoveLeaveDayAsync(doctorId, day, ct)
            ? new(true)
            : new(false, DoctorError.NotFound, "The doctor has no leave on that day.");
    }

    private static DoctorOutcome<T> NotFound<T>() => new(default, DoctorError.NotFound, "The selected doctor does not exist.");

    private static DoctorOutcome<DoctorResponse> EmailInUse() =>
        new(null, DoctorError.EmailInUse, "Another doctor already uses this email address.");

    // A value the doctor already has stays valid, so an older record can still be edited.
    private async Task<string?> OptionProblemAsync(DoctorRequest request, Doctor? current, CancellationToken ct)
    {
        var specialty = request.Specialty.Trim();
        if (specialty != current?.Specialty && !await masterData.IsActiveNameAsync(MasterKind.Specialty, specialty, ct))
            return "Please choose a specialty from the list.";

        var qualification = request.Qualification.Trim();
        if (qualification != current?.Qualification && !await masterData.IsActiveNameAsync(MasterKind.Qualification, qualification, ct))
            return "Please choose a qualification from the list.";

        return null;
    }

    private static DoctorOutcome<DoctorResponse> InvalidOption(string message) => new(null, DoctorError.InvalidOption, message);

    private static DoctorOutcome<List<DateOnly>> InvalidDates(string message) => new(null, DoctorError.InvalidDates, message);

    private static void Apply(Doctor doctor, DoctorRequest r)
    {
        doctor.FirstName = r.FirstName.Trim();
        doctor.LastName = r.LastName.Trim();
        doctor.Specialty = r.Specialty.Trim();
        doctor.Qualification = r.Qualification.Trim();
        doctor.Email = r.Email;
        doctor.Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();
        doctor.YearsOfExperience = r.YearsOfExperience;
        doctor.ConsultationFee = r.ConsultationFee;
        doctor.IsActive = r.IsActive;
    }
}
