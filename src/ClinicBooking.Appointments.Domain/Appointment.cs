namespace ClinicBooking.Appointments.Domain;

public enum AppointmentStatus
{
    Scheduled,
    Completed,
    Cancelled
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

    /// <summary>Goes up on every change, so that two changes made at once cannot overwrite each other.</summary>
    public int Version { get; set; }

    public DateTime EndsAt => StartsAt.AddMinutes(ClinicSchedule.SlotMinutes);
}
