namespace ClinicBooking.Patients.Application;

public enum PatientError { NotFound, EmailInUse, HasAppointments, AppointmentsUnavailable }

public record PatientOutcome<T>(T? Value, PatientError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}
