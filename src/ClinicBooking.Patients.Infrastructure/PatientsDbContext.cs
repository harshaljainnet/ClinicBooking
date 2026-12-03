using ClinicBooking.Patients.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Patients.Infrastructure;

public class PatientsDbContext(DbContextOptions<PatientsDbContext> options) : DbContext(options)
{
    public DbSet<Patient> Patients => Set<Patient>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The tables are created by the scripts in /database, so this mapping must match them.
        modelBuilder.Entity<Patient>(e =>
        {
            e.ToTable("Patients", "patients");
            e.Property(p => p.FirstName).HasMaxLength(100);
            e.Property(p => p.LastName).HasMaxLength(100);
            e.Property(p => p.Email).HasMaxLength(200);
            e.Property(p => p.Phone).HasMaxLength(30);
            e.Property(p => p.Gender).HasMaxLength(20);
            e.Property(p => p.Notes).HasMaxLength(1000);
        });
    }
}
