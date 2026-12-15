using System.Linq.Expressions;
using ClinicBooking.Appointments.Application;
using ClinicBooking.Appointments.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Infrastructure;

public sealed class AppointmentRepository(AppointmentsDbContext db) : IAppointmentRepository
{
    public Task<List<Appointment>> ListAsync(AppointmentFilter filter, CancellationToken ct)
    {
        var (doctorId, patientId, status, from, to) = filter;
        var query = db.Appointments.AsNoTracking();

        if (doctorId is not null) query = query.Where(a => a.DoctorId == doctorId);
        if (patientId is not null) query = query.Where(a => a.PatientId == patientId);
        if (status is not null) query = query.Where(a => a.Status == status);
        if (from is not null) query = query.Where(a => a.StartsAt >= from.Value.ToDateTime(TimeOnly.MinValue));
        if (to is not null) query = query.Where(a => a.StartsAt < to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));

        return query.OrderBy(a => a.StartsAt).ToListAsync(ct);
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
