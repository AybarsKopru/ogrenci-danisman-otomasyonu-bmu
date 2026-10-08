using StudentAdvisory.Domain.Entities;

namespace StudentAdvisory.Application.Common;

/// <summary>Log kayıtlarına yazılacak bağlam: işlemi yapan kullanıcı, IP adresi ve istek takip numarası.</summary>
public interface IAuditContext
{
    Guid? UserId { get; }

    string? IpAddress { get; }

    string? TraceId { get; }

    /// <summary>
    /// Arka plan işlerinde (ör. okul sisteminden aktarım) veya giriş öncesi işlemlerde (ör. şifre sıfırlama)
    /// değişikliklerin hangi kullanıcı adına kaydedileceğini belirtir.
    /// </summary>
    void ActAs(Guid userId);
}

/// <summary>Otomatik kaydedilmeyen olaylar: güvenlik olayları ve kişisel verinin görüntülenmesi/dışa aktarılması.</summary>
/// <param name="UserId">Boşsa isteği yapan kullanıcı yazılır (giriş denemelerinde denenen hesap verilir).</param>
public sealed record AuditEvent(
    AuditCategory Category,
    string Action,
    string TableName,
    string RecordId,
    Guid? SubjectStudentId = null,
    object? Details = null,
    Guid? UserId = null);

/// <summary>Veritabanı değişiklikleri otomatik loglanır; bu arayüz yalnızca diğer olaylar içindir.</summary>
public interface IAuditLog
{
    /// <summary>Olayı ekler; çağıranın SaveChanges çağrısıyla aynı işlemde kaydedilir.</summary>
    void Record(AuditEvent auditEvent);

    /// <summary>Olayı hemen kaydeder (okuma işlemleri ve başarısız denemeler için).</summary>
    Task WriteAsync(AuditEvent auditEvent, CancellationToken cancellationToken);
}
