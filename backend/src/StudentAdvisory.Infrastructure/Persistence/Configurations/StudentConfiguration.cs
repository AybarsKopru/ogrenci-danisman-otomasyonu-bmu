using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        // Kimlik
        builder.Property(s => s.Email).HasMaxLength(256).IsRequired();
        builder.Property(s => s.FirstName).HasMaxLength(100).IsRequired().UseCollation(AppDbContext.TurkishCollation);
        builder.Property(s => s.LastName).HasMaxLength(100).IsRequired().UseCollation(AppDbContext.TurkishCollation);
        builder.Property(s => s.NationalId).IsRequired(); // şifreli saklanır (AppDbContext), uzunluk sınırı yok
        builder.Property(s => s.NationalIdHash).HasMaxLength(64).IsRequired();
        builder.Property(s => s.BirthPlace).HasMaxLength(100);
        builder.Property(s => s.Nationality).HasMaxLength(2).IsFixedLength().IsRequired();

        // İletişim
        builder.Property(s => s.Phone).HasMaxLength(20); // okul sisteminden gelen kayıtlarda boş olabilir
        builder.Property(s => s.City).HasMaxLength(100);
        builder.Property(s => s.District).HasMaxLength(100);
        builder.Property(s => s.AddressLine).HasMaxLength(500);
        builder.Property(s => s.PostalCode).HasMaxLength(10);

        // Okul
        builder.Property(s => s.StudentNumber).HasMaxLength(20).IsRequired();

        // Kayıt süreci ve KVKK
        builder.Property(s => s.RejectionReason).HasMaxLength(500);
        builder.Property(s => s.KvkkConsentVersion).HasMaxLength(20);

        builder.Property(s => s.SearchText).HasMaxLength(600).IsRequired();

        // Eşzamanlı güncelleme kontrolü: PostgreSQL'in her satırda tuttuğu xmin sütunu kullanılır
        builder.Property(s => s.Version).IsRowVersion();

        builder.HasOne(s => s.Department).WithMany().HasForeignKey(s => s.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithOne().HasForeignKey<Student>(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(s => s.Guardians).WithOne().HasForeignKey(g => g.StudentId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Guardians).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(s => s.Email).IsUnique();
        builder.HasIndex(s => s.StudentNumber).IsUnique();
        builder.HasIndex(s => s.NationalIdHash).IsUnique();
        builder.HasIndex(s => s.RegistrationStatus);
        builder.HasIndex(s => new { s.LastName, s.FirstName });
        builder.HasIndex(s => s.SearchText).HasMethod("gin").HasOperators("gin_trgm_ops");

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Students_ClassYear", $"\"ClassYear\" BETWEEN 0 AND {Student.MaxClassYear}");
            t.HasCheckConstraint("CK_Students_RejectionReason", "\"RegistrationStatus\" <> 'Rejected' OR \"RejectionReason\" IS NOT NULL");
        });

        builder.Ignore(s => s.FullName);
        builder.Ignore(s => s.IsApproved);

        // Çöp kutusundaki öğrenciler hiçbir ekranda, listede, dışa aktarmada veya istatistikte görünmez.
        // Yalnızca çöp kutusu ekranı ve tekrar kayıt kontrolleri IgnoreQueryFilters ile görür.
        builder.ConfigureTrash("Students");
        builder.HasQueryFilter(s => s.DeletedAt == null);
    }
}

public sealed class StudentGuardianConfiguration : IEntityTypeConfiguration<StudentGuardian>
{
    public void Configure(EntityTypeBuilder<StudentGuardian> builder)
    {
        builder.Property(g => g.FullName).HasMaxLength(200).IsRequired();
        builder.Property(g => g.Phone).HasMaxLength(20).IsRequired();
        builder.Property(g => g.Email).HasMaxLength(256);
    }
}
