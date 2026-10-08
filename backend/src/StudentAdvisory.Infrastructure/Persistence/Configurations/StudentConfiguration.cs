using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.Property(s => s.StudentNumber).HasMaxLength(20).IsRequired();
        builder.HasIndex(s => s.StudentNumber).IsUnique();

        builder.Property(s => s.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(s => s.LastName).HasMaxLength(100).IsRequired();
        builder.Property(s => s.Phone).HasMaxLength(20);
        builder.Property(s => s.Address).HasMaxLength(500);
        builder.Property(s => s.ContactEmail).HasMaxLength(256);
        builder.Property(s => s.GuardianName).HasMaxLength(200);
        builder.Property(s => s.GuardianPhone).HasMaxLength(20);

        // NationalId şifreli saklanır (AppDbContext), bu yüzden uzunluk sınırı konmaz
        builder.Property(s => s.NationalId);

        builder.HasOne(s => s.Department).WithMany().HasForeignKey(s => s.DepartmentId).OnDelete(DeleteBehavior.Restrict);

        // Her öğrenci kaydı tek bir giriş hesabına bağlıdır
        builder.HasOne<ApplicationUser>().WithOne().HasForeignKey<Student>(s => s.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(s => s.FullName);
    }
}
