using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class AdvisorNoteConfiguration : IEntityTypeConfiguration<AdvisorNote>
{
    public void Configure(EntityTypeBuilder<AdvisorNote> builder)
    {
        builder.Property(n => n.Type).HasConversion<string>().HasMaxLength(20);

        // Content şifreli saklanır (AppDbContext), bu yüzden uzunluk sınırı konmaz
        builder.Property(n => n.Content).IsRequired();

        builder.HasOne(n => n.Student).WithMany().HasForeignKey(n => n.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.AuthorAdvisor).WithMany().HasForeignKey(n => n.AuthorAdvisorId).OnDelete(DeleteBehavior.Restrict);
    }
}
