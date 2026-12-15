namespace ClinicBooking.Doctors.Application;

public interface IAppointmentsClient
{
    /// <summary>How many upcoming scheduled appointments the doctor has, or null when the Appointments service cannot be reached.</summary>
    Task<int?> CountUpcomingForDoctorAsync(int doctorId, CancellationToken ct);
}
