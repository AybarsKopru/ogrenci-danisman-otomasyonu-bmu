using System.Text.Json;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Auditing;

/// <summary>Otomatik yakalanmayan olayları (güvenlik, veri erişimi) log'a yazar.</summary>
public sealed class AuditLogWriter(AppDbContext db, IAuditContext auditContext, TimeProvider timeProvider) : IAuditLog
{
    public void Record(AuditEvent auditEvent) => db.AuditLogs.Add(Create(auditEvent));

    public async Task WriteAsync(AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        Record(auditEvent);
        await db.SaveChangesAsync(cancellationToken);
    }

    private AuditLog Create(AuditEvent auditEvent)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);
        return new AuditLog(
            auditEvent.Category,
            auditEvent.Action,
            auditEvent.TableName,
            auditEvent.RecordId,
            auditEvent.UserId ?? auditContext.UserId,
            auditEvent.SubjectStudentId,
            oldValues: null,
            auditEvent.Details is null ? null : JsonSerializer.Serialize(auditEvent.Details, AuditInterceptor.Json),
            auditContext.IpAddress,
            auditContext.TraceId,
            timeProvider.GetUtcNow());
    }
}

/// <summary>HTTP isteği olmayan ortamlar (migration aracı) için boş bağlam.</summary>
internal sealed class NoAuditContext : IAuditContext
{
    public Guid? UserId { get; private set; }

    public string? IpAddress => null;

    public string? TraceId => null;

    public void ActAs(Guid userId) => UserId = userId;
}
