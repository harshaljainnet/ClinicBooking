using System.Text.Json.Serialization;

namespace ClinicBooking.Web.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppointmentStatus
{
    Scheduled,
    Completed,
    Cancelled,
    NoShow
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CancelledBy
{
    Patient,
    Clinic,
    Doctor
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
    string? Reason,
    CancelledBy? CancelledBy,
    string? CancelReason)
{
    public bool CanCancel => Status == AppointmentStatus.Scheduled && StartsAt > DateTime.Now;

    public bool CanReschedule => CanCancel;

    /// <summary>The patient can be marked as not having come once the appointment has started.</summary>
    public bool CanMarkNoShow => Status == AppointmentStatus.Scheduled && StartsAt <= DateTime.Now;

    /// <summary>The visit can be marked as done once the appointment has started.</summary>
    public bool CanMarkCompleted => Status == AppointmentStatus.Scheduled && StartsAt <= DateTime.Now;

    public string StatusText => Status == AppointmentStatus.NoShow ? "No-show" : Status.ToString();
}

public record CountResult(int Count);

/// <summary>Scheduled appointments today, and still to come.</summary>
public record AppointmentSummaryDto(int Today, int Upcoming);

public record BookAppointmentRequest(int DoctorId, int PatientId, DateTime StartsAt, string? Reason);
