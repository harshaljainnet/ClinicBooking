using System.Text.Json.Serialization;

namespace ClinicBooking.Web.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppointmentStatus
{
    Scheduled,
    Completed,
    Cancelled
}

public record AppointmentDto(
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
    public bool CanCancel => Status == AppointmentStatus.Scheduled && StartsAt > DateTime.Now;

    public bool CanReschedule => CanCancel;
}

public record CountResult(int Count);

public record BookAppointmentRequest(int DoctorId, int PatientId, DateTime StartsAt, string? Reason);
