using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Identity;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class AdvisorAssignmentConfiguration : IEntityTypeConfiguration<AdvisorAssignment>
{
    public void Configure(EntityTypeBuilder<AdvisorAssignment> builder)
    {
        builder.Property(a => a.Reason).HasMaxLength(500);
        builder.Ignore(a => a.IsActive);

        builder.HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Advisor).WithMany().HasForeignKey(a => a.AdvisorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);

        // Bir öğrencinin aynı anda yalnızca BİR aktif ataması olabilir (veritabanı seviyesinde garanti)
        builder.HasIndex(a => a.StudentId, "IX_AdvisorAssignments_StudentId_Active")
            .IsUnique()
            .HasFilter("\"EndedAt\" IS NULL");

        // Atama geçmişini ve "danışmanın aktif öğrencileri" sorgusunu hızlandırır
        builder.HasIndex(a => a.StudentId, "IX_AdvisorAssignments_StudentId");
        builder.HasIndex(a => a.AdvisorId, "IX_AdvisorAssignments_AdvisorId_Active").HasFilter("\"EndedAt\" IS NULL");

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_AdvisorAssignments_EndedAfterStarted",
            "\"EndedAt\" IS NULL OR \"EndedAt\" >= \"StartedAt\""));
    }
}
