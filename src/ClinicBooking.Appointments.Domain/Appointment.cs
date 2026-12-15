namespace ClinicBooking.Appointments.Domain;

public enum AppointmentStatus
{
    Scheduled,
    Completed,
    Cancelled,
    /// <summary>The patient did not come. The slot stays used, since the time has already passed.</summary>
    NoShow
}

/// <summary>Who cancelled an appointment. Told by whoever does the cancelling, since there is no sign-in yet.</summary>
public enum CancelledBy
{
    Patient,
    Clinic,
    Doctor
}

public class Appointment
{
    public int Id { get; set; }

    // Doctors and patients live in other services, so only their ids are stored here,
    // plus a copy of their names so the appointment list does not need extra calls.
    public int DoctorId { get; set; }
    public int PatientId { get; set; }
    public required string DoctorName { get; set; }
    public required string PatientName { get; set; }

    /// <summary>Local clinic time.</summary>
    public DateTime StartsAt { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;
    public string? Reason { get; set; }

    public const int CancelReasonMaxLength = 200;

    /// <summary>Only set when the appointment is cancelled. Appointments cancelled before this was added have none.</summary>
    public CancelledBy? CancelledBy { get; set; }

    /// <summary>Why it was cancelled. Optional, and only set when the appointment is cancelled.</summary>
    public string? CancelReason { get; set; }

    /// <summary>Goes up on every change, so that two changes made at once cannot overwrite each other.</summary>
    public int Version { get; set; }

    public DateTime EndsAt => StartsAt.AddMinutes(ClinicSchedule.SlotMinutes);
}
