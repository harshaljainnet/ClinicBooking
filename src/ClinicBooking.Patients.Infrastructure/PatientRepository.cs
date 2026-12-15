using ClinicBooking.Patients.Application;
using ClinicBooking.Patients.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Patients.Infrastructure;

public sealed class PatientRepository(PatientsDbContext db) : IPatientRepository
{
    public Task<List<Patient>> ListAsync(PatientFilter filter, CancellationToken ct)
    {
        var search = filter.Search;
        var query = db.Patients.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => (p.FirstName + " " + p.LastName).Contains(search) || (p.Email != null && p.Email.Contains(search)));

        return query.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ToListAsync(ct);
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
