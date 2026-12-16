using System.ComponentModel.DataAnnotations;

using ClinicBooking.Doctors.Domain;

namespace ClinicBooking.Doctors.Application;

public record DoctorResponse(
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

/// <summary>The choices for the specialty and qualification drop-downs.</summary>
public record DoctorOptionsResponse(IReadOnlyList<string> Specialties, IReadOnlyList<string> Qualifications);

/// <summary>The little a drop-down needs to show and pick a doctor.</summary>
public record DoctorLookupResponse(int Id, string FirstName, string LastName, string Specialty, bool IsActive);

public enum DoctorSort { Name, Specialty, Experience, Fee }

/// <summary>Filters, order and page for listing doctors. A null filter does not filter.</summary>
public class DoctorListRequest : PageRequest
{
    /// <summary>Part of the name or of the email.</summary>
    public string? Search { get; set; }

    public string? Specialty { get; set; }

    public bool? IsActive { get; set; }

    [EnumDataType(typeof(DoctorSort), ErrorMessage = "Sort by Name, Specialty, Experience or Fee.")]
    public DoctorSort SortBy { get; set; } = DoctorSort.Name;
}
