namespace StudentAdvisory.Domain.Entities;

/// <summary>Sistemdeki bir değişikliğin kaydı. Yalnızca eklenir; güncellenmez ve silinmez.</summary>
public sealed class AuditLog
{
    private AuditLog()
    {
    }

    public AuditLog(
        Guid? userId,
        string action,
        string tableName,
        string recordId,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        DateTimeOffset timestamp)
    {
        UserId = userId;
        Action = action;
        TableName = tableName;
        RecordId = recordId;
        OldValues = oldValues;
        NewValues = newValues;
        IpAddress = ipAddress;
        Timestamp = timestamp;
    }

    public long Id { get; private set; }

    /// <summary>İşlemi yapan kullanıcı (sistem işlemlerinde boş).</summary>
    public Guid? UserId { get; private set; }

    public string Action { get; private set; } = null!;
    public string TableName { get; private set; } = null!;
    public string RecordId { get; private set; } = null!;

    /// <summary>Eski değerler (JSON).</summary>
    public string? OldValues { get; private set; }

    /// <summary>Yeni değerler (JSON).</summary>
    public string? NewValues { get; private set; }

    public string? IpAddress { get; private set; }
    public DateTimeOffset Timestamp { get; private set; }
}
