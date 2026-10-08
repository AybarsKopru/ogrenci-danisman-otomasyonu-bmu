using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Infrastructure.Email;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class OutboxEmailConfiguration : IEntityTypeConfiguration<OutboxEmail>
{
    public void Configure(EntityTypeBuilder<OutboxEmail> builder)
    {
        builder.ToTable("OutboxEmails");
        builder.Property(e => e.To).HasMaxLength(256).IsRequired();
        builder.Property(e => e.Subject).HasMaxLength(300).IsRequired();
        builder.Property(e => e.HtmlBody).IsRequired(); // şifreli saklanır (AppDbContext)
        builder.Property(e => e.TextBody).IsRequired();
        builder.Property(e => e.LastError).HasMaxLength(1000);

        // Gönderilmeyi bekleyenleri hızlı bulmak için
        builder.HasIndex(e => e.NextAttemptAt).HasFilter("\"SentAt\" IS NULL");
    }
}
