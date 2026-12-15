using System.ComponentModel.DataAnnotations;

namespace ClinicBooking.Web.Models;

/// <summary>A specialty or qualification, with the number of doctors that have it.</summary>
public record MasterItemDto(int Id, string Name, bool IsActive, int DoctorCount)
{
    public MasterItemForm ToForm() => new() { Name = Name, IsActive = IsActive };
}

public class MasterItemForm
{
    [Required, StringLength(200)]
    public string Name { get; set; } = "";

    public bool IsActive { get; set; } = true;
}
