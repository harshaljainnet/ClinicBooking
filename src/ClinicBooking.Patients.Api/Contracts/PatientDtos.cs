using System.ComponentModel.DataAnnotations;

namespace ClinicBooking.Patients.Api.Contracts;

public record PatientResponse(
    int Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    DateOnly DateOfBirth,
    string Gender,
    string? Notes);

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
