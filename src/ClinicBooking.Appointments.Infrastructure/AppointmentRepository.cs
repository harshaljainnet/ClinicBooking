using System.Linq.Expressions;
using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Infrastructure;

public sealed class AppointmentRepository(AppointmentsDbContext db) : IAppointmentRepository
{
    public async Task<PagedResult<Appointment>> ListAsync(AppointmentListRequest request, CancellationToken ct)
    {
        var (doctorId, patientId, status) = (request.DoctorId, request.PatientId, request.Status);
        var query = db.Appointments.AsNoTracking();

        if (doctorId is not null) query = query.Where(a => a.DoctorId == doctorId);
        if (patientId is not null) query = query.Where(a => a.PatientId == patientId);
        if (status is not null) query = query.Where(a => a.Status == status);
        if (request.From is { } from)
        {
            var start = from.ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.StartsAt >= start);
        }
        if (request.To is { } to)
        {
            var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.StartsAt < end);
        }

        var total = await query.CountAsync(ct);

        // Nothing to read when the page is past the end, and a huge page number must not overflow Skip.
        List<Appointment> items = request.RowsBefore >= total
            ? []
            : await Order(query, request.SortBy, request.Descending)
                .Skip((int)request.RowsBefore).Take(request.PageSize).ToListAsync(ct);

        return new PagedResult<Appointment>(items, total, request.Page, request.PageSize);
    }

    /// <summary>The asked-for order, then start time, then id, so that the order is always the same.</summary>
    private static IQueryable<Appointment> Order(IQueryable<Appointment> query, AppointmentSort sort, bool descending)
    {
        switch (sort)
        {
            case AppointmentSort.Doctor:
                return (descending ? query.OrderByDescending(a => a.DoctorName) : query.OrderBy(a => a.DoctorName))
                    .ThenBy(a => a.StartsAt).ThenBy(a => a.Id);
            case AppointmentSort.Patient:
                return (descending ? query.OrderByDescending(a => a.PatientName) : query.OrderBy(a => a.PatientName))
                    .ThenBy(a => a.StartsAt).ThenBy(a => a.Id);
            default:
                return (descending ? query.OrderByDescending(a => a.StartsAt) : query.OrderBy(a => a.StartsAt))
                    .ThenBy(a => a.Id);
        }
    }

    public Task<Appointment?> GetAsync(int id, CancellationToken ct) =>
        db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<Appointment?> GetForUpdateAsync(int id, CancellationToken ct) =>
        db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<bool> IsDoctorBusyAsync(int doctorId, DateTime startsAt, CancellationToken ct) =>
        IsBusyAsync(a => a.DoctorId == doctorId, startsAt, ct);

    public Task<bool> IsPatientBusyAsync(int patientId, DateTime startsAt, CancellationToken ct) =>
        IsBusyAsync(a => a.PatientId == patientId, startsAt, ct);

    public Task<List<DateTime>> GetBookedTimesAsync(int doctorId, DateOnly day, CancellationToken ct) =>
        db.Appointments
            .Where(a => a.DoctorId == doctorId && a.Status != AppointmentStatus.Cancelled
                        && a.StartsAt >= day.ToDateTime(TimeOnly.MinValue) && a.StartsAt < day.AddDays(1).ToDateTime(TimeOnly.MinValue))
            .Select(a => a.StartsAt)
            .ToListAsync(ct);

    public Task<int> CountScheduledAfterAsync(int? doctorId, int? patientId, DateTime after, CancellationToken ct)
    {
        var query = db.Appointments.Where(a => a.Status == AppointmentStatus.Scheduled && a.StartsAt > after);
        if (doctorId is not null) query = query.Where(a => a.DoctorId == doctorId);
        if (patientId is not null) query = query.Where(a => a.PatientId == patientId);
        return query.CountAsync(ct);
    }

    public Task<int> CountScheduledFromAsync(DateTime from, CancellationToken ct) =>
        db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Scheduled && a.StartsAt >= from, ct);

    public Task<int> CountScheduledOnAsync(DateOnly day, CancellationToken ct)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        var end = day.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Scheduled && a.StartsAt >= start && a.StartsAt < end, ct);
    }

    public async Task<List<Appointment>> GetScheduledForUpdateAsync(
        int doctorId, IReadOnlyCollection<DateOnly> days, DateTime after, CancellationToken ct)
    {
        var appointments = await db.Appointments
            .Where(a => a.DoctorId == doctorId && a.Status == AppointmentStatus.Scheduled && a.StartsAt > after)
            .OrderBy(a => a.StartsAt)
            .ToListAsync(ct);

        return appointments.Where(a => days.Contains(DateOnly.FromDateTime(a.StartsAt))).ToList();
    }

    public Task<int> DeleteAllAsync(CancellationToken ct) => db.Appointments.ExecuteDeleteAsync(ct);

    public Task AddAsync(Appointment appointment, CancellationToken ct)
    {
        db.Appointments.Add(appointment);
        return SaveChangesAsync(ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrentChangeException(ex);
        }
        // 2601 and 2627 are SQL Server's duplicate key errors.
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql
                                           && SlotClashOf(sql.Message) is { } clash)
        {
            throw new SlotTakenException(clash, ex);
        }
    }

    /// <summary>Which slot index a duplicate key message names. Null when it names neither.</summary>
    public static SlotClash? SlotClashOf(string errorMessage)
    {
        if (errorMessage.Contains(AppointmentsDbContext.DoctorSlotIndex)) return SlotClash.Doctor;
        if (errorMessage.Contains(AppointmentsDbContext.PatientSlotIndex)) return SlotClash.Patient;
        return null;
    }

    private Task<bool> IsBusyAsync(Expression<Func<Appointment, bool>> who, DateTime startsAt, CancellationToken ct) =>
        db.Appointments.Where(who).AnyAsync(a => a.StartsAt == startsAt && a.Status != AppointmentStatus.Cancelled, ct);
}
