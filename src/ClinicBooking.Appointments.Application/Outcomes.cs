using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Application;

public enum BookingError { DoctorNotFound, DoctorInactive, PatientNotFound, InvalidSlot, DoctorBusy, PatientBusy, DoctorOnLeave }

public record BookingOutcome(Appointment? Appointment, BookingError? Error = null, string? Message = null)
{
    public bool Succeeded => Appointment is not null;
}

public enum CancelError { NotFound, NotScheduled, AlreadyStarted, Changed }

public record CancelOutcome(Appointment? Appointment, CancelError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}

public enum NoShowError { NotFound, NotScheduled, NotStartedYet, Changed }

public record NoShowOutcome(Appointment? Appointment, NoShowError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}

public enum CompleteError { NotFound, NotScheduled, NotStartedYet, Changed }

public record CompleteOutcome(Appointment? Appointment, CompleteError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}

public enum RescheduleError { NotFound, NotScheduled, AlreadyStarted, InvalidSlot, DoctorUnavailable, DoctorBusy, PatientBusy, Changed }

public record RescheduleOutcome(Appointment? Appointment, RescheduleError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}

/// <summary>The result of cancelling several appointments at once. Nothing is cancelled when there is an error.</summary>
public record CancelManyOutcome(int Cancelled, string? Error = null)
{
    public bool Succeeded => Error is null;
}
