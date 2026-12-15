namespace ClinicBooking.Doctors.Domain;

/// <summary>A value a doctor's specialty or qualification is picked from.</summary>
public abstract class MasterItem
{
    public int Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Turned-off values are not offered for new doctors, but doctors who have them keep them.</summary>
    public bool IsActive { get; set; } = true;
}

public class Specialty : MasterItem
{
    public const int MaxNameLength = 100;
}

public class Qualification : MasterItem
{
    public const int MaxNameLength = 200;
}

public enum MasterKind { Specialty, Qualification }
