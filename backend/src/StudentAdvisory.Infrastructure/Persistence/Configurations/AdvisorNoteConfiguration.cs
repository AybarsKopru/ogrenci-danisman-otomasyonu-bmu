using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class AdvisorNoteConfiguration : IEntityTypeConfiguration<AdvisorNote>
{
    public void Configure(EntityTypeBuilder<AdvisorNote> builder)
    {
        // Konu ve içerik şifreli saklanır (AppDbContext), bu yüzden veritabanında uzunluk sınırı konmaz
        builder.Property(n => n.Subject).IsRequired();
        builder.Property(n => n.Content).IsRequired();
        builder.Property(n => n.Version).IsRowVersion();

        builder.HasOne(n => n.Student).WithMany().HasForeignKey(n => n.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.AuthorAdvisor).WithMany().HasForeignKey(n => n.AuthorAdvisorId).OnDelete(DeleteBehavior.Restrict);

        // Öğrencinin silinmemiş notları sık listelenir
        builder.HasIndex(n => new { n.StudentId, n.MeetingDate }).HasFilter("\"IsDeleted\" = false");
    }
}
