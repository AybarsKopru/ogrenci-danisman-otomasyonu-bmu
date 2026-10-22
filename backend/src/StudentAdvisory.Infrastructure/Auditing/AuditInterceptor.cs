using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Common;
using StudentAdvisory.Domain.Entities;
using StudentAdvisory.Infrastructure.Persistence;

namespace StudentAdvisory.Infrastructure.Auditing;

/// <summary>
/// Her SaveChanges'ta değişen kayıtları otomatik olarak AuditLogs tablosuna yazar: kim, ne zaman, hangi kayıt,
/// eski/yeni değerler, IP. Log, değişiklikle aynı veritabanı işleminde kaydedilir: değişiklik olur da log
/// yazılmaz (veya tersi) durumu oluşamaz. Uygulamanın hiçbir yerinde log yazmayı "unutmak" mümkün değildir.
/// </summary>
public sealed class AuditInterceptor(TimeProvider timeProvider) : SaveChangesInterceptor
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        AddAuditEntries(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        AddAuditEntries(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void AddAuditEntries(DbContext? context)
    {
        if (context is not AppDbContext db)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var logs = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && AuditPolicy.IsAudited(e.Metadata.ClrType))
            .Select(e => Build(e, db, db.AuditContext, now))
            .OfType<AuditLog>()
            .ToList();

        db.AuditLogs.AddRange(logs);
    }

    private static AuditLog? Build(EntityEntry entry, AppDbContext db, IAuditContext audit, DateTimeOffset now)
    {
        var entityType = entry.Metadata.ClrType;
        var oldValues = new Dictionary<string, object?>(StringComparer.Ordinal);
        var newValues = new Dictionary<string, object?>(StringComparer.Ordinal);

        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (property.Metadata.IsShadowProperty() || AuditPolicy.IsIgnored(name))
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    newValues[name] = AuditPolicy.Redact(entityType, name, property.CurrentValue);
                    break;
                case EntityState.Deleted:
                    oldValues[name] = AuditPolicy.Redact(entityType, name, property.OriginalValue);
                    break;
                case EntityState.Modified when property.IsModified && !Equals(property.OriginalValue, property.CurrentValue):
                    oldValues[name] = AuditPolicy.Redact(entityType, name, property.OriginalValue);
                    newValues[name] = AuditPolicy.Redact(entityType, name, property.CurrentValue);
                    break;
            }
        }

        // Yalnızca loglanmayan alanlar değiştiyse (ör. son giriş zamanı) kayıt oluşturulmaz
        if (entry.State == EntityState.Modified && newValues.Count == 0)
        {
            return null;
        }

        // Rol atamalarında rol kimliği yerine okunabilir rol adı da yazılır
        if (entry.Entity is IdentityUserRole<Guid> userRole)
        {
            var roleName = db.Set<IdentityRole<Guid>>().Local.FirstOrDefault(r => r.Id == userRole.RoleId)?.Name;
            (entry.State == EntityState.Deleted ? oldValues : newValues)["Role"] = roleName;
        }

        var action = entry.State switch
        {
            EntityState.Added => AuditActions.Created,
            EntityState.Deleted => AuditActions.Deleted,
            _ => TrashAction(entry) ?? AuditActions.Updated,
        };

        return new AuditLog(
            AuditCategory.DataChange,
            action,
            entry.Metadata.GetTableName() ?? entityType.Name,
            string.Join(':', entry.Metadata.FindPrimaryKey()!.Properties.Select(p => entry.Property(p.Name).CurrentValue)),
            audit.UserId,
            SubjectStudentId(entry),
            oldValues.Count == 0 ? null : JsonSerializer.Serialize(oldValues, Json),
            newValues.Count == 0 ? null : JsonSerializer.Serialize(newValues, Json),
            audit.IpAddress,
            audit.TraceId,
            now);
    }

    /// <summary>Kayıt çöp kutusuna taşındıysa veya oradan geri alındıysa bu işlem adı yazılır.</summary>
    private static string? TrashAction(EntityEntry entry)
    {
        if (entry.Entity is not TrashableEntity)
        {
            return null;
        }

        var deletedAt = entry.Property(nameof(TrashableEntity.DeletedAt));
        if (!deletedAt.IsModified)
        {
            return null;
        }

        return (deletedAt.OriginalValue, deletedAt.CurrentValue) switch
        {
            (null, not null) => AuditActions.MovedToTrash,
            (not null, null) => AuditActions.RestoredFromTrash,
            _ => null,
        };
    }

    /// <summary>Değişikliğin ilgili olduğu öğrenci (öğrencinin kendisi veya velisi, ataması, notu).</summary>
    private static Guid? SubjectStudentId(EntityEntry entry) => entry.Entity switch
    {
        Student student => student.Id,
        StudentGuardian guardian => guardian.StudentId,
        AdvisorAssignment assignment => assignment.StudentId,
        AdvisorNote note => note.StudentId,
        _ => null,
    };
}
