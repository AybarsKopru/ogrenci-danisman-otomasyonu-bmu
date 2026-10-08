namespace StudentAdvisory.Infrastructure.Email;

/// <summary>
/// Gönderilmeyi bekleyen e-posta (transactional outbox). İş işlemiyle aynı veritabanı işleminde kaydedilir,
/// arka plan servisi tarafından gönderilir; hata olursa artan aralıklarla yeniden denenir.
/// İçerik (bağlantı ve token içerebilir) şifreli saklanır ve gönderildikten sonra silinir.
/// </summary>
public sealed class OutboxEmail
{
    public const int MaxAttempts = 8;

    private OutboxEmail()
    {
    }

    public OutboxEmail(string to, string subject, string htmlBody, string textBody, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        Id = Guid.CreateVersion7();
        To = to;
        Subject = subject;
        HtmlBody = htmlBody;
        TextBody = textBody;
        CreatedAt = now;
        NextAttemptAt = now;
    }

    public Guid Id { get; private set; }
    public string To { get; private set; } = null!;
    public string Subject { get; private set; } = null!;
    public string HtmlBody { get; private set; } = null!;
    public string TextBody { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset NextAttemptAt { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public string? LastError { get; private set; }

    public void MarkSent(DateTimeOffset now)
    {
        SentAt = now;
        LastError = null;
        HtmlBody = string.Empty;
        TextBody = string.Empty;
    }

    /// <summary>Başarısız denemeyi kaydeder; sonraki deneme 1, 2, 4, 8... dakika sonra yapılır.</summary>
    public void MarkFailed(DateTimeOffset now, string error)
    {
        ArgumentNullException.ThrowIfNull(error);
        Attempts++;
        LastError = error.Length > 1000 ? error[..1000] : error;
        NextAttemptAt = now.AddMinutes(Math.Pow(2, Attempts - 1));
    }
}
