using System.ComponentModel.DataAnnotations;

namespace ClinicBooking.Web.Models;

public static class Genders
{
    public static readonly string[] All = ["Female", "Male", "Other"];
}

public record PatientDto(
    int Id,
    string FirstName,
    string LastName,
    string? Email,
    string? Phone,
    DateOnly DateOfBirth,
    string Gender,
    string? Notes)
{
    public string FullName => $"{FirstName} {LastName}";

    public int Age
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var age = today.Year - DateOfBirth.Year;
            return DateOfBirth.AddYears(age) > today ? age - 1 : age;
        }
    }

    public PatientForm ToForm() => new()
    {
        FirstName = FirstName,
        LastName = LastName,
        Email = Email,
        Phone = Phone,
        DateOfBirth = DateOfBirth,
        Gender = Gender,
        Notes = Notes
    };
}

/// <summary>Add/edit form. The rules mirror the API so most mistakes are caught before a request is sent.</summary>
public class PatientForm : IValidatableObject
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

    [Required(ErrorMessage = "The Date of birth field is required.")]
    public DateOnly? DateOfBirth { get; set; }

    [Required(ErrorMessage = "The Gender field is required.")]
    public string Gender { get; set; } = "";

    [StringLength(1000)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DateOfBirth is { } dob && (dob > DateOnly.FromDateTime(DateTime.Today) || dob < new DateOnly(1900, 1, 1)))
            yield return new ValidationResult("Date of birth must be between 1900 and today.", [nameof(DateOfBirth)]);
    }
}
