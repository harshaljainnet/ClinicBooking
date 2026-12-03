using System.ComponentModel.DataAnnotations;
using ClinicBooking.Appointments.Domain;

namespace ClinicBooking.Appointments.Api.Contracts;

public record AppointmentResponse(
    int Id,
    int DoctorId,
    string DoctorName,
    int PatientId,
    string PatientName,
    DateTime StartsAt,
    DateTime EndsAt,
    AppointmentStatus Status,
    string? Reason);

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
