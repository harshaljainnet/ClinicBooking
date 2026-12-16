using System.ComponentModel.DataAnnotations;

namespace ClinicBooking.Web.Models;

public record DoctorDto(
    int Id,
    string FirstName,
    string LastName,
    string Specialty,
    string Qualification,
    string? Email,
    string? Phone,
    int YearsOfExperience,
    decimal ConsultationFee,
    bool IsActive)
{
    public string FullName => $"Dr. {FirstName} {LastName}";

    public DoctorForm ToForm() => new()
    {
        FirstName = FirstName,
        LastName = LastName,
        Specialty = Specialty,
        Qualification = Qualification,
        Email = Email,
        Phone = Phone,
        YearsOfExperience = YearsOfExperience,
        ConsultationFee = ConsultationFee,
        IsActive = IsActive
    };
}

/// <summary>The little a drop-down needs to show and pick a doctor.</summary>
public record DoctorLookupDto(int Id, string FirstName, string LastName, string Specialty, bool IsActive)
{
    public string FullName => $"Dr. {FirstName} {LastName}";
}

/// <summary>The choices for the specialty and qualification drop-downs.</summary>
public record DoctorOptionsDto(List<string> Specialties, List<string> Qualifications);

/// <summary>Add/edit form. The rules mirror the API so most mistakes are caught before a request is sent.</summary>
public class DoctorForm
{
    [Required, StringLength(100)]
    public string FirstName { get; set; } = "";

    [Required, StringLength(100)]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "The Specialty field is required."), StringLength(100)]
    public string Specialty { get; set; } = "";

    [Required, StringLength(200)]
    public string Qualification { get; set; } = "";

    private string? _email;

    /// <summary>Optional. A blank value counts as no email.</summary>
    [EmailAddress, StringLength(200)]
    public string? Email
    {
        get => _email;
        set => _email = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    [Phone, StringLength(30)]
    public string? Phone { get; set; }

    [Range(0, 70, ErrorMessage = "Experience must be between 0 and 70 years.")]
    public int YearsOfExperience { get; set; }

    [Range(0, 100000, ErrorMessage = "The fee must be between ₹0 and ₹1,00,000.")]
    public decimal ConsultationFee { get; set; }

    public bool IsActive { get; set; } = true;
}
