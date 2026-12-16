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
    string? Reason,
    CancelledBy? CancelledBy,
    string? CancelReason)
{
    public static AppointmentResponse From(Appointment a) =>
        new(a.Id, a.DoctorId, a.DoctorName, a.PatientId, a.PatientName, a.StartsAt, a.EndsAt, a.Status, a.Reason,
            a.CancelledBy, a.CancelReason);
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

public class CancelAppointmentRequest
{
    [Required(ErrorMessage = "Please say who cancelled the appointment.")]
    [EnumDataType(typeof(CancelledBy), ErrorMessage = "Please say who cancelled the appointment.")]
    public CancelledBy? CancelledBy { get; set; }

    [StringLength(Appointment.CancelReasonMaxLength)]
    public string? Reason { get; set; }
}

public class CancelDoctorDaysRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Please select a doctor.")]
    public int DoctorId { get; set; }

    [Required, MinLength(1, ErrorMessage = "Please select at least one day."), MaxLength(100)]
    public List<DateOnly> Dates { get; set; } = [];

    /// <summary>Optional. These are always cancelled by the doctor.</summary>
    [StringLength(Appointment.CancelReasonMaxLength)]
    public string? Reason { get; set; }
}

/// <summary>How many scheduled appointments there are today and still to come, for the home page.</summary>
public record AppointmentSummary(int Today, int Upcoming);

public enum AppointmentSort { When, Doctor, Patient }

/// <summary>
/// Filters, order and page for listing appointments. A null filter does not filter;
/// From and To are whole days, both included.
/// </summary>
public class AppointmentListRequest : PageRequest
{
    public int? DoctorId { get; set; }
    public int? PatientId { get; set; }
    public AppointmentStatus? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    [EnumDataType(typeof(AppointmentSort), ErrorMessage = "Sort by When, Doctor or Patient.")]
    public AppointmentSort SortBy { get; set; } = AppointmentSort.When;
}
