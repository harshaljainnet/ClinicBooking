namespace ClinicBooking.Doctors.Application;

public enum DoctorError { NotFound, EmailInUse, HasAppointments, AppointmentsUnavailable, InvalidDates, InvalidOption, Conflict }

public record DoctorOutcome<T>(T? Value, DoctorError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}
