using ClinicBooking.Doctors.Application;
using ClinicBooking.Doctors.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Infrastructure;

public sealed class DoctorRepository(DoctorsDbContext db) : IDoctorRepository
{
    public Task<List<Doctor>> ListAsync(DoctorFilter filter, CancellationToken ct)
    {
        var (search, specialty, isActive) = filter;
        var query = db.Doctors.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(d => (d.FirstName + " " + d.LastName).Contains(search));
        if (!string.IsNullOrWhiteSpace(specialty))
            query = query.Where(d => d.Specialty == specialty);
        if (isActive is not null)
            query = query.Where(d => d.IsActive == isActive);

        return query.OrderBy(d => d.LastName).ThenBy(d => d.FirstName).ToListAsync(ct);
    }

    public Task<Doctor?> GetAsync(int id, CancellationToken ct) =>
        db.Doctors.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<Doctor?> GetForUpdateAsync(int id, CancellationToken ct) =>
        db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<bool> EmailInUseAsync(string email, int? excludeId, CancellationToken ct) =>
        db.Doctors.AnyAsync(d => d.Email == email && d.Id != excludeId, ct);

    public Task AddAsync(Doctor doctor, CancellationToken ct)
    {
        db.Doctors.Add(doctor);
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
        db.Doctors.Where(d => d.Id == id).ExecuteDeleteAsync(ct);

    // The database removes the leave days with their doctor.
    public Task<int> DeleteAllAsync(CancellationToken ct) => db.Doctors.ExecuteDeleteAsync(ct);

    public Task<List<DateOnly>> GetLeaveDaysAsync(int doctorId, DateOnly from, DateOnly to, CancellationToken ct) =>
        db.Leaves.AsNoTracking()
            .Where(l => l.DoctorId == doctorId && l.Date >= from && l.Date <= to)
            .OrderBy(l => l.Date)
            .Select(l => l.Date)
            .ToListAsync(ct);

    public async Task AddLeaveDaysAsync(int doctorId, IReadOnlyCollection<DateOnly> days, CancellationToken ct)
    {
        db.Leaves.AddRange(days.Select(day => new DoctorLeave { DoctorId = doctorId, Date = day }));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            throw new LeaveChangedException(ex);
        }
    }

    public async Task<bool> RemoveLeaveDayAsync(int doctorId, DateOnly day, CancellationToken ct) =>
        await db.Leaves.Where(l => l.DoctorId == doctorId && l.Date == day).ExecuteDeleteAsync(ct) > 0;

    // 2601 and 2627 are SQL Server's duplicate key errors.
    private static bool IsDuplicateKey(DbUpdateException ex) => ex.InnerException is SqlException { Number: 2601 or 2627 };
}
