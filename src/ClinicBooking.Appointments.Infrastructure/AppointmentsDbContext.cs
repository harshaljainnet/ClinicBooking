using ClinicBooking.Appointments.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Infrastructure;

public class AppointmentsDbContext(DbContextOptions<AppointmentsDbContext> options) : DbContext(options)
{
    public const string Schema = "appointments";

    public const string DoctorSlotIndex = "UX_Appointments_Doctor_Slot";
    public const string PatientSlotIndex = "UX_Appointments_Patient_Slot";

    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The schema comes from the migrations: after changing this mapping, add a migration.
        modelBuilder.Entity<Appointment>(e =>
        {
            // The SQL below is kept plain so that SQL Server and SQLite (used by the tests) both accept it.
            e.ToTable("Appointments", Schema, t => t.HasCheckConstraint(
                "CK_Appointments_Status", "[Status] IN ('Scheduled', 'Completed', 'Cancelled')"));
            e.Property(a => a.DoctorName).HasMaxLength(200);
            e.Property(a => a.PatientName).HasMaxLength(200);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(a => a.Reason).HasMaxLength(500);
            e.Property(a => a.StartsAt).HasPrecision(0);
            e.Property(a => a.Version).HasDefaultValue(0).IsConcurrencyToken();
            e.Ignore(a => a.EndsAt);

            // A doctor or a patient can have only one active appointment per time slot,
            // even when two bookings arrive together.
            e.HasIndex(a => new { a.DoctorId, a.StartsAt }, DoctorSlotIndex)
                .IsUnique().HasFilter("[Status] <> 'Cancelled'");
            e.HasIndex(a => new { a.PatientId, a.StartsAt }, PatientSlotIndex)
                .IsUnique().HasFilter("[Status] <> 'Cancelled'");
        });
    }
}
