namespace ClinicBooking.Patients.Application;

public interface IAppointmentsClient
{
    /// <summary>How many upcoming scheduled appointments the patient has, or null when the Appointments service cannot be reached.</summary>
    Task<int?> CountUpcomingForPatientAsync(int patientId, CancellationToken ct);
}
