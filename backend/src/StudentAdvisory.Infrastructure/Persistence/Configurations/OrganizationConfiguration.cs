using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class FacultyConfiguration : IEntityTypeConfiguration<Faculty>
{
    public void Configure(EntityTypeBuilder<Faculty> builder)
    {
        builder.Property(f => f.Name).HasMaxLength(200).IsRequired().UseCollation(AppDbContext.TurkishCollation);
        builder.HasIndex(f => f.Name).IsUnique();
    }
}

public sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.Property(d => d.Name).HasMaxLength(200).IsRequired().UseCollation(AppDbContext.TurkishCollation);
        builder.Property(d => d.Code).HasMaxLength(10).IsRequired();

        builder.HasOne(d => d.Faculty).WithMany().HasForeignKey(d => d.FacultyId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.Code).IsUnique();
        builder.HasIndex(d => new { d.FacultyId, d.Name }).IsUnique();
    }
}
