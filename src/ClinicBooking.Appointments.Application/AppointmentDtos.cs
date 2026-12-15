using System.ComponentModel.DataAnnotations;
using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Application;

public record AppointmentResponse(
    int Id,
    int DoctorId,
    string DoctorName,
    int PatientId,
    string PatientName,
    DateTime StartsAt,
    DateTime EndsAt,
    AppointmentStatus Status,
    string? Reason)
{
    public static AppointmentResponse From(Appointment a) =>
        new(a.Id, a.DoctorId, a.DoctorName, a.PatientId, a.PatientName, a.StartsAt, a.EndsAt, a.Status, a.Reason);
}

public record CountResponse(int Count);

public class BookAppointmentRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Please select a doctor.")]
    public int DoctorId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please select a patient.")]
    public int PatientId { get; set; }

    public DateTime StartsAt { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }
}

public class RescheduleRequest
{
    public DateTime StartsAt { get; set; }
}

public class CancelDoctorDaysRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Please select a doctor.")]
    public int DoctorId { get; set; }

    [Required, MinLength(1, ErrorMessage = "Please select at least one day."), MaxLength(100)]
    public List<DateOnly> Dates { get; set; } = [];
}

/// <summary>Filters for listing appointments. A null value does not filter; From and To are whole days, both included.</summary>
public record AppointmentFilter(int? DoctorId, int? PatientId, AppointmentStatus? Status, DateOnly? From, DateOnly? To);
