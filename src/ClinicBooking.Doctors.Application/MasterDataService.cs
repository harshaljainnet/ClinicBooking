using ClinicBooking.Doctors.Domain;

namespace ClinicBooking.Doctors.Application;

public enum MasterError { NotFound, Duplicate, InUse, Invalid }

public record MasterOutcome<T>(T? Value, MasterError? Error = null, string? Message = null)
{
    public bool Succeeded => Error is null;
}

/// <summary>The rules for the specialty and qualification lists.</summary>
public class MasterDataService(IMasterDataRepository items)
{
    public Task<List<MasterItemResponse>> ListAsync(MasterKind kind, CancellationToken ct) => items.ListAsync(kind, ct);

    public async Task<MasterOutcome<MasterItemResponse>> CreateAsync(MasterKind kind, MasterItemRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (Problem(kind, name) is { } invalid) return invalid;
        if (await items.NameExistsAsync(kind, name, excludeId: null, ct)) return Duplicate(kind);

        try
        {
            var item = await items.AddAsync(kind, name, request.IsActive, ct);
            return new(new MasterItemResponse(item.Id, item.Name, item.IsActive, 0));
        }
        catch (DuplicateNameException)
        {
            return Duplicate(kind);
        }
    }

    public async Task<MasterOutcome<MasterItemResponse>> UpdateAsync(MasterKind kind, int id, MasterItemRequest request, CancellationToken ct)
    {
        var item = await items.GetAsync(kind, id, ct);
        if (item is null) return NotFound<MasterItemResponse>(kind);

        var name = request.Name.Trim();
        if (Problem(kind, name) is { } invalid) return invalid;

        var doctors = await items.CountDoctorsAsync(kind, item.Name, ct);
        if (name != item.Name)
        {
            // Doctors store the text, so renaming a value they use would leave them with the old one.
            if (doctors > 0)
                return new(null, MasterError.InUse,
                    $"{doctors} doctor(s) have this {Label(kind)}, so it cannot be renamed. Turn it off and add a new one instead.");
            if (await items.NameExistsAsync(kind, name, excludeId: id, ct)) return Duplicate(kind);
        }

        try
        {
            await items.UpdateAsync(kind, id, name, request.IsActive, ct);
        }
        catch (DuplicateNameException)
        {
            return Duplicate(kind);
        }

        return new(new MasterItemResponse(id, name, request.IsActive, doctors));
    }

    public async Task<MasterOutcome<bool>> DeleteAsync(MasterKind kind, int id, CancellationToken ct)
    {
        var item = await items.GetAsync(kind, id, ct);
        if (item is null) return NotFound<bool>(kind);

        var doctors = await items.CountDoctorsAsync(kind, item.Name, ct);
        if (doctors > 0)
            return new(false, MasterError.InUse,
                $"{doctors} doctor(s) have this {Label(kind)}, so it cannot be deleted. Turn it off instead.");

        await items.DeleteAsync(kind, id, ct);
        return new(true);
    }

    private static MasterOutcome<MasterItemResponse>? Problem(MasterKind kind, string name)
    {
        if (name.Length == 0)
            return new(null, MasterError.Invalid, $"Please enter the {Label(kind)} name.");

        var max = kind == MasterKind.Specialty ? Specialty.MaxNameLength : Qualification.MaxNameLength;
        return name.Length > max
            ? new(null, MasterError.Invalid, $"The {Label(kind)} name can be at most {max} characters.")
            : null;
    }

    private static string Label(MasterKind kind) => kind == MasterKind.Specialty ? "specialty" : "qualification";

    private static MasterOutcome<MasterItemResponse> Duplicate(MasterKind kind) =>
        new(null, MasterError.Duplicate, $"This {Label(kind)} already exists.");

    private static MasterOutcome<T> NotFound<T>(MasterKind kind) =>
        new(default, MasterError.NotFound, $"The selected {Label(kind)} does not exist.");
}
