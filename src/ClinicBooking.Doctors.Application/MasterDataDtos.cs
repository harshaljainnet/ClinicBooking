using System.ComponentModel.DataAnnotations;

namespace ClinicBooking.Doctors.Application;

/// <summary>One master value and how many doctors have it.</summary>
public record MasterItemResponse(int Id, string Name, bool IsActive, int DoctorCount);

public class MasterItemRequest
{
    [Required, StringLength(200)]
    public string Name { get; set; } = "";

    public bool IsActive { get; set; } = true;
}
