using ClinicBooking.Doctors.Domain;

namespace ClinicBooking.Doctors.Application;

public interface IMasterDataRepository
{
    /// <summary>Read-only, ordered by name. Each item comes with the number of doctors that have it.</summary>
    Task<List<MasterItemResponse>> ListAsync(MasterKind kind, CancellationToken ct);

    /// <summary>Names of the values that can be given to a doctor, in order.</summary>
    Task<List<string>> ActiveNamesAsync(MasterKind kind, CancellationToken ct);

    Task<bool> IsActiveNameAsync(MasterKind kind, string name, CancellationToken ct);

    /// <summary>Ignores upper and lower case.</summary>
    Task<bool> NameExistsAsync(MasterKind kind, string name, int? excludeId, CancellationToken ct);

    /// <summary>Read-only. Null when there is no such value.</summary>
    Task<MasterItem?> GetAsync(MasterKind kind, int id, CancellationToken ct);

    Task<int> CountDoctorsAsync(MasterKind kind, string name, CancellationToken ct);

    /// <exception cref="DuplicateNameException">The name is already taken.</exception>
    Task<MasterItem> AddAsync(MasterKind kind, string name, bool isActive, CancellationToken ct);

    /// <exception cref="DuplicateNameException">The name is already taken.</exception>
    Task UpdateAsync(MasterKind kind, int id, string name, bool isActive, CancellationToken ct);

    Task DeleteAsync(MasterKind kind, int id, CancellationToken ct);
}

/// <summary>Thrown when the database refuses a second master value with the same name.</summary>
public class DuplicateNameException(Exception? inner = null) : Exception("The name is already in use.", inner);
