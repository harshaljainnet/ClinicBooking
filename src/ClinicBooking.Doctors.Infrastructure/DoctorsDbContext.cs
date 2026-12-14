using ClinicBooking.Doctors.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Infrastructure;

public class DoctorsDbContext(DbContextOptions<DoctorsDbContext> options) : DbContext(options)
{
    public const string Schema = "doctors";

    public DbSet<Doctor> Doctors => Set<Doctor>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The schema comes from the migrations: after changing this mapping, add a migration.
        modelBuilder.Entity<Doctor>(e =>
        {
            e.ToTable("Doctors", Schema);
            e.Property(d => d.FirstName).HasMaxLength(100);
            e.Property(d => d.LastName).HasMaxLength(100);
            e.Property(d => d.Specialty).HasMaxLength(100);
            e.Property(d => d.Qualification).HasMaxLength(200);
            e.Property(d => d.Email).HasMaxLength(200);
            e.Property(d => d.Phone).HasMaxLength(30);
            e.Property(d => d.ConsultationFee).HasPrecision(10, 2);
            e.Property(d => d.IsActive).HasDefaultValue(true);
            e.HasIndex(d => d.Email, "UQ_Doctors_Email").IsUnique();
        });
    }
}
