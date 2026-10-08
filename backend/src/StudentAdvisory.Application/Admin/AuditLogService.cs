using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Admin;

/// <summary>Log kayıtlarını okuma (yalnızca Admin). Kayıtlar değiştirilemez ve silinemez.</summary>
public sealed class AuditLogService(IAppDbContext db, IIdentityService identity)
{
    public async Task<PagedResult<AuditLogDto>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var logs = db.AuditLogs.AsNoTracking();
        if (query.From is { } from)
        {
            logs = logs.Where(l => l.Timestamp >= from);
        }

        if (query.To is { } to)
        {
            logs = logs.Where(l => l.Timestamp <= to);
        }

        if (query.Category is { } category)
        {
            logs = logs.Where(l => l.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            logs = logs.Where(l => l.Action == query.Action);
        }

        if (!string.IsNullOrWhiteSpace(query.TableName))
        {
            logs = logs.Where(l => l.TableName == query.TableName);
        }

        if (!string.IsNullOrWhiteSpace(query.RecordId))
        {
            logs = logs.Where(l => l.RecordId == query.RecordId);
        }

        if (query.UserId is { } userId)
        {
            logs = logs.Where(l => l.UserId == userId);
        }

        if (query.SubjectStudentId is { } studentId)
        {
            logs = logs.Where(l => l.SubjectStudentId == studentId);
        }

        var page = await logs.OrderByDescending(l => l.Id).ToPagedResultAsync(query, cancellationToken);
        return await MapAsync(page, cancellationToken);
    }

    public async Task<Result<AuditLogDto>> GetAsync(long id, CancellationToken cancellationToken)
    {
        var log = await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (log is null)
        {
            return AdminErrors.AuditLogNotFound;
        }

        var page = await MapAsync(new PagedResult<AuditLog>([log], 1, 1, 1), cancellationToken);
        return page.Items[0];
    }

    private async Task<PagedResult<AuditLogDto>> MapAsync(PagedResult<AuditLog> page, CancellationToken cancellationToken)
    {
        var userIds = page.Items.Where(l => l.UserId is not null).Select(l => l.UserId!.Value).Distinct().ToList();
        var users = await identity.FindManyAsync(userIds, cancellationToken);

        return page.Map(l =>
        {
            var user = l.UserId is { } id && users.TryGetValue(id, out var found) ? found : null;
            return new AuditLogDto(
                l.Id,
                l.Timestamp,
                l.Category,
                l.Action,
                l.TableName,
                l.RecordId,
                l.UserId,
                user?.FullName,
                user?.Email,
                l.SubjectStudentId,
                l.IpAddress,
                l.TraceId,
                Parse(l.OldValues),
                Parse(l.NewValues));
        });
    }

    private static JsonElement? Parse(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
