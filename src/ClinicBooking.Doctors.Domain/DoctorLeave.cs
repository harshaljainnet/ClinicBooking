namespace ClinicBooking.Doctors.Domain;

/// <summary>One day on which a doctor is not available.</summary>
public class DoctorLeave
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public DateOnly Date { get; set; }
}
