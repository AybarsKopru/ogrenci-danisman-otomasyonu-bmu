using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class AdvisorConfiguration : IEntityTypeConfiguration<Advisor>
{
    public void Configure(EntityTypeBuilder<Advisor> builder)
    {
        builder.Property(a => a.Title).HasMaxLength(100).IsRequired();
        builder.Property(a => a.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(a => a.LastName).HasMaxLength(100).IsRequired();

        builder.HasOne(a => a.Department).WithMany().HasForeignKey(a => a.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithOne().HasForeignKey<Advisor>(a => a.UserId).OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(a => a.FullName);
    }
}
