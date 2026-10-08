using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class StudentImportConfiguration : IEntityTypeConfiguration<StudentImport>
{
    public void Configure(EntityTypeBuilder<StudentImport> builder)
    {
        builder.Property(i => i.Source).HasMaxLength(50).IsRequired();
        builder.Property(i => i.FailureReason).HasMaxLength(1000);
        builder.Property(i => i.Version).IsRowVersion();

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(i => i.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(i => i.CommitRequestedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => new { i.Status, i.RequestedAt });
    }
}

public sealed class StudentImportRowConfiguration : IEntityTypeConfiguration<StudentImportRow>
{
    public void Configure(EntityTypeBuilder<StudentImportRow> builder)
    {
        builder.Property(r => r.StudentNumber).HasMaxLength(50).IsRequired();
        builder.Property(r => r.FullName).HasMaxLength(250).IsRequired();
        builder.Property<string>("_messages").HasColumnName("Messages").HasColumnType("jsonb").IsRequired();
        builder.Ignore(r => r.Messages);

        // Payload (okuldan gelen ham veri, TC içerir) şifreli saklanır (AppDbContext)
        builder.Property(r => r.Payload);

        builder.HasOne<StudentImport>().WithMany().HasForeignKey(r => r.ImportId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.ImportId, r.RowNumber }).IsUnique();
        builder.HasIndex(r => new { r.ImportId, r.Outcome });
    }
}
