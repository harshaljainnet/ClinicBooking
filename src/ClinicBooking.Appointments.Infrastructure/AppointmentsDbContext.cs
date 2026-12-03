using ClinicBooking.Appointments.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Appointments.Infrastructure;

public class AppointmentsDbContext(DbContextOptions<AppointmentsDbContext> options) : DbContext(options)
{
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The tables are created by the scripts in /database, so this mapping must match them.
        modelBuilder.Entity<Appointment>(e =>
        {
            e.ToTable("Appointments", "appointments");
            e.Property(a => a.DoctorName).HasMaxLength(200);
            e.Property(a => a.PatientName).HasMaxLength(200);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(a => a.Reason).HasMaxLength(500);
            e.Ignore(a => a.EndsAt);
        });
    }
}
