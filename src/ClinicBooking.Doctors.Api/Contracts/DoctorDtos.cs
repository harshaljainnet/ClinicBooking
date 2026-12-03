using System.ComponentModel.DataAnnotations;

namespace ClinicBooking.Doctors.Api.Contracts;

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
    bool IsActive);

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
