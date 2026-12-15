using System.ComponentModel.DataAnnotations;

using ClinicBooking.Doctors.Domain;

namespace ClinicBooking.Doctors.Application;

public record DoctorResponse(
    int Id,
    string FirstName,
    string LastName,
    string Specialty,
    string Qualification,
    string Email,
    string? Phone,
    int YearsOfExperience,
    decimal ConsultationFee,
    bool IsActive)
{
    public static DoctorResponse From(Doctor d) =>
        new(d.Id, d.FirstName, d.LastName, d.Specialty, d.Qualification, d.Email, d.Phone, d.YearsOfExperience, d.ConsultationFee, d.IsActive);
}

public class DoctorRequest
{
    [Required, StringLength(100)]
    public string FirstName { get; set; } = "";

    [Required, StringLength(100)]
    public string LastName { get; set; } = "";

    [Required, StringLength(100)]
    public string Specialty { get; set; } = "";

    [Required, StringLength(200)]
    public string Qualification { get; set; } = "";

    [Required, EmailAddress, StringLength(200)]
    public string Email { get; set; } = "";

    [Phone, StringLength(30)]
    public string? Phone { get; set; }

    [Range(0, 70)]
    public int YearsOfExperience { get; set; }

    /// <summary>Consultation fee in Indian rupees (INR).</summary>
    [Range(0, 100000)]
    public decimal ConsultationFee { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Days on which a doctor is not available, both ends included.</summary>
public class AddLeaveRequest
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
}

/// <summary>Filters for listing doctors. A null value does not filter.</summary>
public record DoctorFilter(string? Search, string? Specialty, bool? IsActive);
