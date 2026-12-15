using ClinicBooking.Doctors.Application;
using ClinicBooking.Doctors.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Infrastructure;

public sealed class MasterDataRepository(DoctorsDbContext db) : IMasterDataRepository
{
    public async Task<List<MasterItemResponse>> ListAsync(MasterKind kind, CancellationToken ct)
    {
        var usage = kind == MasterKind.Specialty
            ? await db.Doctors.GroupBy(d => d.Specialty).Select(g => new { Name = g.Key, Count = g.Count() }).ToListAsync(ct)
            : await db.Doctors.GroupBy(d => d.Qualification).Select(g => new { Name = g.Key, Count = g.Count() }).ToListAsync(ct);
        var counts = usage.ToDictionary(u => u.Name, u => u.Count);

        var rows = kind == MasterKind.Specialty
            ? await Read(db.Specialties, activeOnly: false, ct)
            : await Read(db.Qualifications, activeOnly: false, ct);
        return rows.Select(r => new MasterItemResponse(r.Id, r.Name, r.IsActive, counts.GetValueOrDefault(r.Name))).ToList();
    }

    public async Task<List<string>> ActiveNamesAsync(MasterKind kind, CancellationToken ct)
    {
        var rows = kind == MasterKind.Specialty
            ? await Read(db.Specialties, activeOnly: true, ct)
            : await Read(db.Qualifications, activeOnly: true, ct);
        return rows.Select(r => r.Name).ToList();
    }

    public Task<bool> IsActiveNameAsync(MasterKind kind, string name, CancellationToken ct) =>
        kind == MasterKind.Specialty
            ? db.Specialties.AnyAsync(s => s.Name == name && s.IsActive, ct)
            : db.Qualifications.AnyAsync(q => q.Name == name && q.IsActive, ct);

    public Task<bool> NameExistsAsync(MasterKind kind, string name, int? excludeId, CancellationToken ct)
    {
        var lower = name.ToLower();
        return kind == MasterKind.Specialty
            ? db.Specialties.AnyAsync(s => s.Name.ToLower() == lower && s.Id != excludeId, ct)
            : db.Qualifications.AnyAsync(q => q.Name.ToLower() == lower && q.Id != excludeId, ct);
    }

    public async Task<MasterItem?> GetAsync(MasterKind kind, int id, CancellationToken ct) =>
        kind == MasterKind.Specialty
            ? await db.Specialties.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
            : await db.Qualifications.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct);

    public Task<int> CountDoctorsAsync(MasterKind kind, string name, CancellationToken ct) =>
        kind == MasterKind.Specialty
            ? db.Doctors.CountAsync(d => d.Specialty == name, ct)
            : db.Doctors.CountAsync(d => d.Qualification == name, ct);

    public async Task<MasterItem> AddAsync(MasterKind kind, string name, bool isActive, CancellationToken ct)
    {
        MasterItem item = kind == MasterKind.Specialty
            ? new Specialty { Name = name, IsActive = isActive }
            : new Qualification { Name = name, IsActive = isActive };
        db.Add(item);
        await SaveAsync(ct);
        return item;
    }

    public async Task UpdateAsync(MasterKind kind, int id, string name, bool isActive, CancellationToken ct)
    {
        MasterItem? item = kind == MasterKind.Specialty
            ? await db.Specialties.FirstOrDefaultAsync(s => s.Id == id, ct)
            : await db.Qualifications.FirstOrDefaultAsync(q => q.Id == id, ct);
        if (item is null) return;

        item.Name = name;
        item.IsActive = isActive;
        await SaveAsync(ct);
    }

    public Task DeleteAsync(MasterKind kind, int id, CancellationToken ct) =>
        kind == MasterKind.Specialty
            ? db.Specialties.Where(s => s.Id == id).ExecuteDeleteAsync(ct)
            : db.Qualifications.Where(q => q.Id == id).ExecuteDeleteAsync(ct);

    private static async Task<List<MasterItem>> Read<T>(IQueryable<T> set, bool activeOnly, CancellationToken ct) where T : MasterItem
    {
        var query = set.AsNoTracking();
        if (activeOnly) query = query.Where(x => x.IsActive);
        return (await query.OrderBy(x => x.Name).ToListAsync(ct)).Cast<MasterItem>().ToList();
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new DuplicateNameException(ex);
        }
    }
}
