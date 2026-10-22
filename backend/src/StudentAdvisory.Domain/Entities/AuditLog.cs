namespace StudentAdvisory.Domain.Entities;

public enum AuditCategory
{
    /// <summary>Bir kaydın oluşturulması, değiştirilmesi veya silinmesi (otomatik).</summary>
    DataChange,

    /// <summary>Giriş, başarısız giriş, kilitlenme, şifre işlemleri.</summary>
    Security,

    /// <summary>Kişisel verinin görüntülenmesi veya dışa aktarılması.</summary>
    DataAccess,
}

/// <summary>Log kayıtlarındaki işlem adları (filtrelemede kullanılır; arayüzde Türkçe karşılıkları gösterilir).</summary>
public static class AuditActions
{
    public const string Created = "Created";
    public const string Updated = "Updated";
    public const string Deleted = "Deleted";
    public const string MovedToTrash = "MovedToTrash";
    public const string RestoredFromTrash = "RestoredFromTrash";

    public const string LoginSucceeded = "LoginSucceeded";
    public const string LoginFailed = "LoginFailed";
    public const string LockedOut = "LockedOut";
    public const string Logout = "Logout";
    public const string PasswordChanged = "PasswordChanged";
    public const string PasswordChangeFailed = "PasswordChangeFailed";
    public const string PasswordResetRequested = "PasswordResetRequested";
    public const string PasswordReset = "PasswordReset";
    public const string EmailConfirmed = "EmailConfirmed";
    public const string InvitationAccepted = "InvitationAccepted";
    public const string SessionTheftSuspected = "SessionTheftSuspected";
    public const string UnconfirmedRegistrationDeleted = "UnconfirmedRegistrationDeleted";

    public const string StudentViewed = "StudentViewed";
    public const string NotesViewed = "NotesViewed";
    public const string StudentsExported = "StudentsExported";
    public const string RegistryRecordViewed = "RegistryRecordViewed";
    public const string TrashViewed = "TrashViewed";
    public const string AuditLogsExported = "AuditLogsExported";

    /// <summary>Tüm işlem adları (arayüzdeki filtre listesi ve Türkçe karşılıkların eksiksizliği testi için).</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Created, Updated, Deleted, MovedToTrash, RestoredFromTrash,
        LoginSucceeded, LoginFailed, LockedOut, Logout, PasswordChanged, PasswordChangeFailed, PasswordResetRequested, PasswordReset,
        EmailConfirmed, InvitationAccepted, SessionTheftSuspected, UnconfirmedRegistrationDeleted,
        StudentViewed, NotesViewed, StudentsExported, RegistryRecordViewed, TrashViewed, AuditLogsExported,
    ];
}

/// <summary>
/// Sistemdeki bir olayın değiştirilemez kaydı: kim, ne zaman, hangi kayıtta, ne yaptı, eski/yeni değerler, IP.
/// Veritabanı seviyesinde güncellenmesi ve silinmesi engellenmiştir.
/// </summary>
public sealed class AuditLog
{
    private AuditLog()
    {
    }

    public AuditLog(
        AuditCategory category,
        string action,
        string tableName,
        string recordId,
        Guid? userId,
        Guid? subjectStudentId,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        string? traceId,
        DateTimeOffset timestamp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        Category = category;
        Action = action;
        TableName = tableName;
        RecordId = recordId ?? string.Empty;
        UserId = userId;
        SubjectStudentId = subjectStudentId;
        OldValues = oldValues;
        NewValues = newValues;
        IpAddress = ipAddress;
        TraceId = traceId;
        Timestamp = timestamp;
    }

    public long Id { get; private set; }

    public AuditCategory Category { get; private set; }

    public string Action { get; private set; } = null!;

    /// <summary>İlgili tablo (ör. "Students") veya olay alanı (ör. "Auth").</summary>
    public string TableName { get; private set; } = null!;

    public string RecordId { get; private set; } = null!;

    /// <summary>İşlemi yapan kullanıcı (sistem işlemlerinde ve tanınmayan giriş denemelerinde boş).</summary>
    public Guid? UserId { get; private set; }

    /// <summary>
    /// Olayın ilgili olduğu öğrenci. KVKK kapsamında "verilerime kim erişti / kim değiştirdi" sorusu bu alanla yanıtlanır.
    /// </summary>
    public Guid? SubjectStudentId { get; private set; }

    /// <summary>Eski değerler (JSON). Şifreli alanlar maskelenir veya hiç yazılmaz.</summary>
    public string? OldValues { get; private set; }

    /// <summary>Yeni değerler / olay ayrıntıları (JSON).</summary>
    public string? NewValues { get; private set; }

    public string? IpAddress { get; private set; }

    /// <summary>İsteğin takip numarası; uygulama loglarındaki ve hata yanıtlarındaki traceId ile aynıdır.</summary>
    public string? TraceId { get; private set; }

    public DateTimeOffset Timestamp { get; private set; }
}
