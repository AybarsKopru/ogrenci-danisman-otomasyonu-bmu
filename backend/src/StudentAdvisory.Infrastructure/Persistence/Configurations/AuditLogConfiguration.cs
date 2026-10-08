using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.Property(a => a.Id).UseIdentityAlwaysColumn();
        builder.Property(a => a.Action).HasMaxLength(50).IsRequired();
        builder.Property(a => a.TableName).HasMaxLength(100).IsRequired();
        builder.Property(a => a.RecordId).HasMaxLength(100).IsRequired();
        builder.Property(a => a.OldValues).HasColumnType("jsonb");
        builder.Property(a => a.NewValues).HasColumnType("jsonb");
        builder.Property(a => a.IpAddress).HasMaxLength(45);
        builder.Property(a => a.TraceId).HasMaxLength(64);

        // Kullanıcı hesabı pasifleşse bile loglar kalmalı, bu yüzden Users tablosuna yabancı anahtar yok.
        // Değiştirilemezlik veritabanı tetikleyicisiyle sağlanır (migration: AuditTrail).
        builder.HasIndex(a => a.Timestamp);
        builder.HasIndex(a => a.UserId);
        builder.HasIndex(a => new { a.TableName, a.RecordId });
        builder.HasIndex(a => a.SubjectStudentId);
        builder.HasIndex(a => new { a.Category, a.Action, a.Timestamp });
    }
}
