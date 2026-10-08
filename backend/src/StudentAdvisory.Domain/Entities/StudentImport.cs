using System.Text.Json;
using StudentAdvisory.Domain.Common;

namespace StudentAdvisory.Domain.Entities;

public enum ImportStatus
{
    /// <summary>İstendi; okul sisteminden veriler çekilip önizleme hazırlanacak.</summary>
    Pending,

    /// <summary>Önizleme hazır; Öğrenci İşleri inceleyip onaylayabilir.</summary>
    Ready,

    /// <summary>Onaylandı; satırlar arka planda uygulanıyor.</summary>
    Committing,

    Completed,
    Failed,
    Cancelled,

    /// <summary>Önizleme süresi içinde onaylanmadı (veriler eskimiş olabilir).</summary>
    Expired,
}

/// <summary>Önizlemede bir satır için belirlenen işlem.</summary>
public enum ImportRowAction
{
    /// <summary>Sistemde yok: hesap ve öğrenci kaydı açılacak.</summary>
    Create,

    /// <summary>Sistemde var, okuldaki bilgiler farklı: kimlik/okul bilgileri güncellenecek.</summary>
    Update,

    /// <summary>Sistemde var ve bilgiler aynı.</summary>
    Unchanged,

    /// <summary>Öğrencinin onay bekleyen kendi kaydı var: Öğrenci İşleri karşılaştırıp onaylamalı.</summary>
    PendingRegistration,

    /// <summary>Başka bir kayıtla çakışıyor (ör. numara aynı, TC farklı): uygulanmaz.</summary>
    Conflict,

    /// <summary>Okuldan gelen veri hatalı (ör. geçersiz TC, bilinmeyen bölüm kodu): uygulanmaz.</summary>
    Invalid,

    /// <summary>Sisteme alınmaz (ör. sistemde olmayan mezun/ayrılmış öğrenci).</summary>
    Ignored,
}

public enum ImportRowOutcome
{
    NotApplied,
    Applied,
    Skipped,
    Failed,
}

/// <summary>
/// Okulun öğrenci bilgi sisteminden bir aktarım işlemi. Akış: istek → arka planda önizleme → Öğrenci İşleri
/// inceler ve onaylar → arka planda uygulanır. Kim, ne zaman istedi/onayladı kayıt altındadır.
/// </summary>
public sealed class StudentImport : Entity, IHasTimestamps
{
    private StudentImport()
    {
    }

    public StudentImport(string source, Guid requestedByUserId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        Source = source;
        RequestedByUserId = requestedByUserId;
        RequestedAt = now;
        Status = ImportStatus.Pending;
    }

    /// <summary>Verinin geldiği sistem (ör. "SchoolRegistry").</summary>
    public string Source { get; private set; } = null!;

    public ImportStatus Status { get; private set; }

    public Guid RequestedByUserId { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset? ReadyAt { get; private set; }

    /// <summary>Bu zamandan sonra önizleme onaylanamaz; okul verisi yeniden çekilmelidir.</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    public Guid? CommitRequestedByUserId { get; private set; }
    public DateTimeOffset? CommitRequestedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? FailureReason { get; private set; }

    public int TotalRows { get; private set; }

    /// <summary>Uygulama sırasında işlenen satır sayısı (ilerleme göstergesi için).</summary>
    public int ProcessedRows { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public uint Version { get; private set; }

    public bool IsExpired(DateTimeOffset now) => Status == ImportStatus.Ready && ExpiresAt <= now;

    public void MarkReady(int totalRows, DateTimeOffset now, TimeSpan reviewWindow)
    {
        EnsureStatus(ImportStatus.Pending);
        TotalRows = totalRows;
        ReadyAt = now;
        ExpiresAt = now + reviewWindow;
        Status = ImportStatus.Ready;
    }

    public void MarkFailed(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        FailureReason = reason.Length > 1000 ? reason[..1000] : reason;
        CompletedAt = now;
        Status = ImportStatus.Failed;
    }

    public void RequestCommit(Guid userId, DateTimeOffset now)
    {
        EnsureStatus(ImportStatus.Ready);
        if (IsExpired(now))
        {
            throw new DomainRuleException("import.expired", "Önizlemenin süresi doldu. Lütfen okul sisteminden verileri yeniden çekin.");
        }

        CommitRequestedByUserId = userId;
        CommitRequestedAt = now;
        Status = ImportStatus.Committing;
    }

    public void RecordProcessedRow() => ProcessedRows++;

    public void MarkCompleted(DateTimeOffset now)
    {
        EnsureStatus(ImportStatus.Committing);
        CompletedAt = now;
        Status = ImportStatus.Completed;
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status is not (ImportStatus.Pending or ImportStatus.Ready))
        {
            throw new DomainRuleException("import.not_cancellable", "Yalnızca bekleyen veya önizlemesi hazır aktarımlar iptal edilebilir.");
        }

        CompletedAt = now;
        Status = ImportStatus.Cancelled;
    }

    public void Expire(DateTimeOffset now)
    {
        EnsureStatus(ImportStatus.Ready);
        CompletedAt = now;
        Status = ImportStatus.Expired;
    }

    private void EnsureStatus(ImportStatus expected)
    {
        if (Status != expected)
        {
            throw new DomainRuleException("import.invalid_state", $"Aktarım bu işlem için uygun durumda değil ({Status}).");
        }
    }
}

/// <summary>
/// Aktarımdaki tek öğrenci. Okuldan gelen ham veri (TC içerir) şifreli saklanır ve aktarım bitince silinir;
/// yalnızca numara, ad ve sonuç kalır.
/// </summary>
public sealed class StudentImportRow : Entity
{
    private string _messages = "[]";

    private StudentImportRow()
    {
    }

    public StudentImportRow(
        Guid importId,
        int rowNumber,
        string studentNumber,
        string fullName,
        ImportRowAction action,
        IEnumerable<string> messages,
        string payload,
        Guid? studentId)
    {
        ImportId = importId;
        RowNumber = rowNumber;
        StudentNumber = studentNumber;
        FullName = fullName;
        Payload = payload;
        Classify(action, messages, studentId);
    }

    public Guid ImportId { get; private set; }
    public int RowNumber { get; private set; }
    public string StudentNumber { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public ImportRowAction Action { get; private set; }
    public ImportRowOutcome Outcome { get; private set; } = ImportRowOutcome.NotApplied;

    /// <summary>Kullanıcıya gösterilecek açıklamalar (hata nedenleri, değişen alanlar).</summary>
    public IReadOnlyList<string> Messages => JsonSerializer.Deserialize<List<string>>(_messages) ?? [];

    /// <summary>Okuldan gelen kaydın JSON hâli (şifreli). Aktarım bitince silinir.</summary>
    public string? Payload { get; private set; }

    /// <summary>Eşleşen veya oluşturulan öğrenci.</summary>
    public Guid? StudentId { get; private set; }

    /// <summary>Uygulama anında durum yeniden kontrol edilir; önizlemeden sonra değiştiyse sınıflandırma güncellenir.</summary>
    public void Classify(ImportRowAction action, IEnumerable<string> messages, Guid? studentId)
    {
        ArgumentNullException.ThrowIfNull(messages);
        Action = action;
        _messages = JsonSerializer.Serialize(messages.ToList());
        StudentId = studentId;
    }

    public void MarkApplied(Guid studentId)
    {
        StudentId = studentId;
        Outcome = ImportRowOutcome.Applied;
    }

    public void MarkSkipped() => Outcome = ImportRowOutcome.Skipped;

    public void MarkFailed(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Outcome = ImportRowOutcome.Failed;
        _messages = JsonSerializer.Serialize(Messages.Append(message).ToList());
    }

    /// <summary>KVKK: aktarım bittikten sonra ham kişisel veri saklanmaz.</summary>
    public void ClearPayload() => Payload = null;
}
