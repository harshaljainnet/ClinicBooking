using System.Linq.Expressions;
using ClinicBooking.Doctors.Application;
using ClinicBooking.Doctors.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Infrastructure;

public sealed class DoctorRepository(DoctorsDbContext db) : IDoctorRepository
{
    public async Task<PagedResult<Doctor>> ListAsync(DoctorListRequest request, CancellationToken ct)
    {
        var query = db.Doctors.AsNoTracking();

        if (request.Search?.Trim() is { Length: > 0 } search)
            query = query.Where(d => (d.FirstName + " " + d.LastName).Contains(search) || (d.Email != null && d.Email.Contains(search)));
        if (!string.IsNullOrWhiteSpace(request.Specialty))
            query = query.Where(d => d.Specialty == request.Specialty);
        if (request.IsActive is not null)
            query = query.Where(d => d.IsActive == request.IsActive);

        var total = await query.CountAsync(ct);

        // Nothing to read when the page is past the end, and a huge page number must not overflow Skip.
        List<Doctor> items = request.RowsBefore >= total
            ? []
            : await Order(query, request.SortBy, request.Descending)
                .Skip((int)request.RowsBefore).Take(request.PageSize).ToListAsync(ct);

        return new PagedResult<Doctor>(items, total, request.Page, request.PageSize);
    }

    public Task<List<DoctorLookupResponse>> LookupAsync(CancellationToken ct) =>
        db.Doctors.AsNoTracking()
            .OrderBy(d => d.LastName).ThenBy(d => d.FirstName).ThenBy(d => d.Id)
            .Select(d => new DoctorLookupResponse(d.Id, d.FirstName, d.LastName, d.Specialty, d.IsActive))
            .ToListAsync(ct);

    /// <summary>The asked-for order, then name, then id, so that the order is always the same.</summary>
    private static IQueryable<Doctor> Order(IQueryable<Doctor> query, DoctorSort sort, bool descending)
    {
        var ordered = sort switch
        {
            DoctorSort.Specialty => By(query, d => d.Specialty, descending),
            DoctorSort.Experience => By(query, d => d.YearsOfExperience, descending),
            // A double, because SQLite (used by the tests) cannot order by a decimal. A fee in rupees fits easily.
            DoctorSort.Fee => By(query, d => (double)d.ConsultationFee, descending),
            _ => Then(By(query, d => d.LastName, descending), d => d.FirstName, descending)
        };

        return sort == DoctorSort.Name
            ? ordered.ThenBy(d => d.Id)
            : ordered.ThenBy(d => d.LastName).ThenBy(d => d.FirstName).ThenBy(d => d.Id);
    }

    private static IOrderedQueryable<Doctor> By<TKey>(IQueryable<Doctor> query, Expression<Func<Doctor, TKey>> key, bool descending) =>
        descending ? query.OrderByDescending(key) : query.OrderBy(key);

    private static IOrderedQueryable<Doctor> Then<TKey>(IOrderedQueryable<Doctor> query, Expression<Func<Doctor, TKey>> key, bool descending) =>
        descending ? query.ThenByDescending(key) : query.ThenBy(key);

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
