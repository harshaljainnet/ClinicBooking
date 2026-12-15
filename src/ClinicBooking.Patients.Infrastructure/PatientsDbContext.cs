using ClinicBooking.Patients.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Patients.Infrastructure;

public class PatientsDbContext(DbContextOptions<PatientsDbContext> options) : DbContext(options)
{
    public const string Schema = "patients";

    public DbSet<Patient> Patients => Set<Patient>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The schema comes from the migrations: after changing this mapping, add a migration.
        modelBuilder.Entity<Patient>(e =>
        {
            e.ToTable("Patients", Schema);
            e.Property(p => p.FirstName).HasMaxLength(100);
            e.Property(p => p.LastName).HasMaxLength(100);
            e.Property(p => p.Email).HasMaxLength(200);
            e.Property(p => p.Phone).HasMaxLength(30);
            e.Property(p => p.Gender).HasMaxLength(20);
            e.Property(p => p.Notes).HasMaxLength(1000);
            // Many patients may have no email; the ones that have one must differ.
            e.HasIndex(p => p.Email, "UQ_Patients_Email").IsUnique().HasFilter("[Email] IS NOT NULL");
        });
    }
}
