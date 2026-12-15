using ClinicBooking.Doctors.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Doctors.Infrastructure;

public class DoctorsDbContext(DbContextOptions<DoctorsDbContext> options) : DbContext(options)
{
    public const string Schema = "doctors";

    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<DoctorLeave> Leaves => Set<DoctorLeave>();
    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<Qualification> Qualifications => Set<Qualification>();

    private static readonly string[] StartingSpecialties =
    [
        "Cardiology", "Dentistry", "Dermatology", "ENT", "General Practice", "Gynecology",
        "Neurology", "Ophthalmology", "Orthopedics", "Pediatrics", "Physiotherapy", "Psychiatry"
    ];

    private static readonly string[] StartingQualifications =
    [
        "MBBS", "MBBS, MD (Dermatology)", "MBBS, MD (Family Medicine)", "MBBS, MD (General Medicine)",
        "MBBS, MD (Pediatrics)", "MBBS, MD (Psychiatry)", "MBBS, MD, DM (Cardiology)", "MBBS, MD, DM (Neurology)",
        "MBBS, MD, DM (Paediatrics)", "MBBS, MS (ENT)", "MBBS, MS (Obstetrics and Gynaecology)",
        "MBBS, MS (Ophthalmology)", "MBBS, MS (Orthopedics)", "BDS", "BDS, MDS", "BPT", "BPT, MPT"
    ];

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
            // Many doctors may have no email; the ones that have one must differ.
            e.HasIndex(d => d.Email, "UQ_Doctors_Email").IsUnique().HasFilter("[Email] IS NOT NULL");
        });

        // Starting lists. "Delete all data" leaves them alone; they are not patient or doctor records.
        modelBuilder.Entity<Specialty>(e =>
        {
            e.ToTable("Specialties", Schema);
            e.Property(s => s.Name).HasMaxLength(Specialty.MaxNameLength);
            e.HasIndex(s => s.Name, "UQ_Specialties_Name").IsUnique();
            e.HasData(StartingSpecialties.Select((name, i) => new Specialty { Id = i + 1, Name = name }));
        });

        modelBuilder.Entity<Qualification>(e =>
        {
            e.ToTable("Qualifications", Schema);
            e.Property(q => q.Name).HasMaxLength(Qualification.MaxNameLength);
            e.HasIndex(q => q.Name, "UQ_Qualifications_Name").IsUnique();
            e.HasData(StartingQualifications.Select((name, i) => new Qualification { Id = i + 1, Name = name }));
        });

        modelBuilder.Entity<DoctorLeave>(e =>
        {
            e.ToTable("DoctorLeaves", Schema);
            e.HasIndex(l => new { l.DoctorId, l.Date }, "UQ_DoctorLeaves_Doctor_Date").IsUnique();
            e.HasOne<Doctor>().WithMany().HasForeignKey(l => l.DoctorId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
