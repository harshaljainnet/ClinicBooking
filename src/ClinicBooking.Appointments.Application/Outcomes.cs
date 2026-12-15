using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Application;

public enum BookingError { DoctorNotFound, DoctorInactive, PatientNotFound, InvalidSlot, DoctorBusy, PatientBusy }

public record BookingOutcome(Appointment? Appointment, BookingError? Error = null, string? Message = null)
{
    public bool Succeeded => Appointment is not null;
}

public enum CancelError { NotFound, NotScheduled, AlreadyStarted }

public record CancelOutcome(Appointment? Appointment, CancelError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}
