using System.ComponentModel.DataAnnotations;
using ClinicBooking.Patients.Domain;

namespace ClinicBooking.Patients.Application;

public record PatientResponse(
    int Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    DateOnly DateOfBirth,
    string Gender,
    string? Notes)
{
    public static PatientResponse From(Patient p) =>
        new(p.Id, p.FirstName, p.LastName, p.Email, p.Phone, p.DateOfBirth, p.Gender, p.Notes);
}

public class PatientRequest : IValidatableObject
{
    [Required, StringLength(100)]
    public string FirstName { get; set; } = "";

    [Required, StringLength(100)]
    public string LastName { get; set; } = "";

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

    public DateOnly DateOfBirth { get; set; }

    [Required, AllowedValues("Female", "Male", "Other")]
    public string Gender { get; set; } = "";

    [StringLength(1000)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (DateOfBirth > today || DateOfBirth < new DateOnly(1900, 1, 1))
            yield return new ValidationResult("Date of birth must be between 1900 and today.", [nameof(DateOfBirth)]);
    }
}

public enum PatientSort { Name, DateOfBirth }

/// <summary>Filters, order and page for listing patients. A null filter does not filter.</summary>
public class PatientListRequest : PageRequest
{
    /// <summary>Part of the name or of the email.</summary>
    public string? Search { get; set; }

    [AllowedValues("Female", "Male", "Other", null, ErrorMessage = "Gender must be Female, Male or Other.")]
    public string? Gender { get; set; }

    [EnumDataType(typeof(PatientSort), ErrorMessage = "Sort by Name or DateOfBirth.")]
    public PatientSort SortBy { get; set; } = PatientSort.Name;
}
