using ClinicBooking.Patients.Application;
using ClinicBooking.Patients.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Patients.Infrastructure;

public sealed class PatientRepository(PatientsDbContext db) : IPatientRepository
{
    public async Task<PagedResult<Patient>> ListAsync(PatientListRequest request, CancellationToken ct)
    {
        var query = db.Patients.AsNoTracking();

        if (request.Search?.Trim() is { Length: > 0 } search)
            query = query.Where(p => (p.FirstName + " " + p.LastName).Contains(search) || (p.Email != null && p.Email.Contains(search)));
        if (!string.IsNullOrWhiteSpace(request.Gender))
            query = query.Where(p => p.Gender == request.Gender);

        var total = await query.CountAsync(ct);

        // Nothing to read when the page is past the end, and a huge page number must not overflow Skip.
        List<Patient> items = request.RowsBefore >= total
            ? []
            : await Order(query, request.SortBy, request.Descending)
                .Skip((int)request.RowsBefore).Take(request.PageSize).ToListAsync(ct);

        return new PagedResult<Patient>(items, total, request.Page, request.PageSize);
    }

    /// <summary>The asked-for order, then name, then id, so that the order is always the same.</summary>
    private static IQueryable<Patient> Order(IQueryable<Patient> query, PatientSort sort, bool descending)
    {
        if (sort == PatientSort.DateOfBirth)
        {
            return (descending ? query.OrderByDescending(p => p.DateOfBirth) : query.OrderBy(p => p.DateOfBirth))
                .ThenBy(p => p.LastName).ThenBy(p => p.FirstName).ThenBy(p => p.Id);
        }

        return (descending
                ? query.OrderByDescending(p => p.LastName).ThenByDescending(p => p.FirstName)
                : query.OrderBy(p => p.LastName).ThenBy(p => p.FirstName))
            .ThenBy(p => p.Id);
    }

    public Task<Patient?> GetAsync(int id, CancellationToken ct) =>
        db.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Patient?> GetForUpdateAsync(int id, CancellationToken ct) =>
        db.Patients.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<bool> EmailInUseAsync(string email, int? excludeId, CancellationToken ct) =>
        db.Patients.AnyAsync(p => p.Email == email && p.Id != excludeId, ct);

    public Task AddAsync(Patient patient, CancellationToken ct)
    {
        db.Patients.Add(patient);
        return SaveChangesAsync(ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            throw new DuplicateEmailException(ex);
        }
    }

    public Task DeleteAsync(int id, CancellationToken ct) =>
        db.Patients.Where(p => p.Id == id).ExecuteDeleteAsync(ct);

    public Task<int> DeleteAllAsync(CancellationToken ct) => db.Patients.ExecuteDeleteAsync(ct);

    // 2601 and 2627 are SQL Server's duplicate key errors.
    private static bool IsDuplicateKey(DbUpdateException ex) => ex.InnerException is SqlException { Number: 2601 or 2627 };
}
