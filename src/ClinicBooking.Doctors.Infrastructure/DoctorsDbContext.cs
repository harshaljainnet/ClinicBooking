using ClinicBooking.Doctors.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Infrastructure;

public class DoctorsDbContext(DbContextOptions<DoctorsDbContext> options) : DbContext(options)
{
    public DbSet<Doctor> Doctors => Set<Doctor>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The tables are created by the scripts in /database, so this mapping must match them.
        modelBuilder.Entity<Doctor>(e =>
        {
            e.ToTable("Doctors", "doctors");
            e.Property(d => d.FirstName).HasMaxLength(100);
            e.Property(d => d.LastName).HasMaxLength(100);
            e.Property(d => d.Specialty).HasMaxLength(100);
            e.Property(d => d.Qualification).HasMaxLength(200);
            e.Property(d => d.Email).HasMaxLength(200);
            e.Property(d => d.Phone).HasMaxLength(30);
            e.Property(d => d.ConsultationFee).HasPrecision(10, 2);
        });
    }
}
